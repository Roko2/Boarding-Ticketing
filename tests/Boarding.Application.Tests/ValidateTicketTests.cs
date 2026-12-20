using Boarding.Application.Validations.Commands;
using Boarding.Application.Validations.Queries;
using Boarding.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Boarding.Application.Tests;

public sealed class ValidateTicketTests : IAsyncLifetime
{
    private static readonly DateTime Start = new(2026, 4, 12, 6, 0, 0, DateTimeKind.Utc);
    private static readonly TimeZoneInfo Zagreb = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zagreb");

    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private readonly TestClock clock = new() { Now = Start };
    private BoardingDbContext context = null!;

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        context = NewContext();
        await DemoData.InitializeAsync(context);
    }

    [Fact]
    public async Task FirstBoardingIsAllowed()
    {
        Assert.Equal(new Decision(true, null), await Validate("J-01"));
    }

    [Fact]
    public async Task SingleTicketCannotBeUsedTwice()
    {
        await Validate("J-01");
        Assert.Equal(new Decision(false, "used"), await Validate("J-01"));
    }

    [Fact]
    public async Task UnrecognisedCodeIsDeclinedAsUnknown()
    {
        Assert.Equal(new Decision(false, "unknown"), await Validate("X-99"));
    }

    [Fact]
    public async Task EveryAttemptIsRecorded()
    {
        await Validate("J-01", "17");
        clock.Now = Start.AddMinutes(1);
        await Validate("J-01", "18");
        await Validate("X-99", "19");

        Assert.Equal(new[] {
            new HistoryItem("18", Start.AddMinutes(1), false, "used"),
            new HistoryItem("17", Start, true, null)
        }, await History("J-01"));
        Assert.Equal(new[] { new HistoryItem("19", Start.AddMinutes(1), false, "unknown") }, await History("X-99"));
    }

    [Fact]
    public async Task HistoryIsNotHiddenByOtherTickets()
    {
        await Validate("J-01");
        for (var number = 2; number <= 30; number++) {
            clock.Now = Start.AddSeconds(number);
            await Validate($"J-{number:00}");
        }

        Assert.Equal(new[] { new HistoryItem("17", Start, true, null) }, await History("J-01"));
    }

    [Fact]
    public async Task HistoryIsNewestFirstWhenTimesAreEqual()
    {
        await Validate("J-01", "1");
        await Validate("J-01", "2");
        await Validate("J-01", "3");

        Assert.Equal(new[] { "3", "2", "1" }, (await History("J-01")).Select(x => x.VehicleCode));
    }

    [Fact]
    public async Task HistoryIsOldestFirstWhenTimesAreEqual()
    {
        await Validate("J-01", "1");
        await Validate("J-01", "2");
        await Validate("J-01", "3");

        Assert.Equal(new[] { "1", "2", "3" },
            (await History("J-01", oldestFirst: true)).Select(x => x.VehicleCode));
    }

    [Fact]
    public async Task CodesIgnoreSurroundingSpacesAndCase()
    {
        Assert.Equal(new Decision(true, null), await Validate(" j-01 ", " 17 "));
        Assert.Equal(new Decision(false, "used"), await Validate("J-01"));

        Assert.Equal(new[] { "17", "17" }, (await History(" j-01")).Select(x => x.VehicleCode));
    }

    [Fact]
    public async Task SingleTicketIsAllowedOnceWhenReadersRace()
    {
        // The second reader loaded the ticket before the first reader saved its boarding.
        await using var secondContext = NewContext();
        await secondContext.Tickets.FindAsync("J-01");

        var first = await Validate("J-01", "17");
        var second = await new ValidateTicketCommandHandler(secondContext, clock, Zagreb)
            .Handle(new("J-01", "18"), default);

        Assert.Equal(new Decision(true, null), first);
        Assert.Equal(new Decision(false, "used"), second);
        Assert.Equal(new[] {
            new HistoryItem("18", Start, false, "used"),
            new HistoryItem("17", Start, true, null)
        }, await History("J-01"));
    }

    [Fact]
    public async Task TimedTicketKeepsItsFirstUseBetweenRequests()
    {
        Assert.Equal(new Decision(true, null), await Validate("V-01"));
        clock.Now = Start.AddMinutes(89);
        Assert.Equal(new Decision(true, null), await Validate("V-01"));
        clock.Now = Start.AddMinutes(90);
        Assert.Equal(new Decision(false, "expired"), await Validate("V-01"));
    }

    [Fact]
    public async Task MonthlyPassAllowsRepeatedRides()
    {
        Assert.Equal(new Decision(true, null), await Validate("M-04"));
        clock.Now = Start.AddHours(2);
        Assert.Equal(new Decision(true, null), await Validate("M-04"));
    }

    [Fact]
    public async Task HistoryIsPagedNewestFirst()
    {
        for (var ride = 1; ride <= 12; ride++) {
            clock.Now = Start.AddMinutes(ride);
            await Validate("M-04", $"{ride}");
        }

        Assert.Equal(new[] { "12", "11", "10", "9", "8", "7", "6", "5", "4", "3" },
            (await History("M-04", page: 1, pageSize: 10)).Select(x => x.VehicleCode));
        Assert.Equal(new[] { "2", "1" }, (await History("M-04", page: 2, pageSize: 10)).Select(x => x.VehicleCode));
        Assert.Empty(await History("M-04", page: 3, pageSize: 10));
    }

    [Fact]
    public async Task HistoryIsPagedOldestFirst()
    {
        for (var ride = 1; ride <= 12; ride++) {
            clock.Now = Start.AddMinutes(ride);
            await Validate("M-04", $"{ride}");
        }

        Assert.Equal(new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" },
            (await History("M-04", page: 1, pageSize: 10, oldestFirst: true)).Select(x => x.VehicleCode));
        Assert.Equal(new[] { "11", "12" },
            (await History("M-04", page: 2, pageSize: 10, oldestFirst: true)).Select(x => x.VehicleCode));
        Assert.Empty(await History("M-04", page: 3, pageSize: 10, oldestFirst: true));
    }

    private BoardingDbContext NewContext() =>
        new(new DbContextOptionsBuilder<BoardingDbContext>().UseSqlite(connection).Options);

    // Each validation gets its own context, like one HTTP request, so state must come from the database.
    private async Task<Decision> Validate(string ticketCode, string vehicleCode = "17")
    {
        await using var requestContext = NewContext();
        return await new ValidateTicketCommandHandler(requestContext, clock, Zagreb)
            .Handle(new(ticketCode, vehicleCode), default);
    }

    private Task<IReadOnlyList<HistoryItem>> History(string ticketCode, int page = 1, int pageSize = 10,
        bool oldestFirst = false) =>
        new GetHistoryQueryHandler(context).Handle(new(ticketCode, page, pageSize, oldestFirst), default);

    public async Task DisposeAsync()
    {
        await context.DisposeAsync();
        await connection.DisposeAsync();
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTime Now { get; set; }

        public override DateTimeOffset GetUtcNow() => new(Now);
    }
}
