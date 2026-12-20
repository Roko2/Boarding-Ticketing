using System.Globalization;
using Boarding.Core.Tickets;
using Xunit;

namespace Boarding.Application.Tests;

public sealed class TicketTests
{
    private static readonly TimeZoneInfo Zagreb = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zagreb");
    private static readonly DateTime Start = new(2026, 4, 12, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void SingleTicketIsAllowedOnce()
    {
        var ticket = new Ticket { Code = "J-01", Kind = TicketKind.Single };

        Assert.Null(ticket.Board(Start, Zagreb));
        Assert.Equal("used", ticket.Board(Start.AddMinutes(1), Zagreb));
    }

    [Fact]
    public void TimedTicketIsValidFor90MinutesFromFirstUse()
    {
        var ticket = new Ticket { Code = "V-01", Kind = TicketKind.Timed };

        Assert.Null(ticket.Board(Start, Zagreb));
        Assert.Null(ticket.Board(Start.AddMinutes(30), Zagreb));
        Assert.Null(ticket.Board(Start.AddMinutes(90).AddSeconds(-1), Zagreb));
        Assert.Equal("expired", ticket.Board(Start.AddMinutes(90), Zagreb));
        Assert.Equal(Start, ticket.FirstUseUtc);
    }

    // Zagreb is UTC+2 in April (summer time) and UTC+1 in December.
    [Theory]
    [InlineData(4, "2026-03-31T21:59:59Z", "not_yet_valid")]
    [InlineData(4, "2026-03-31T22:00:00Z", null)]
    [InlineData(4, "2026-04-30T21:59:59Z", null)]
    [InlineData(4, "2026-04-30T22:00:00Z", "expired")]
    [InlineData(12, "2026-11-30T22:59:59Z", "not_yet_valid")]
    [InlineData(12, "2026-11-30T23:00:00Z", null)]
    [InlineData(12, "2026-12-31T22:59:59Z", null)]
    [InlineData(12, "2026-12-31T23:00:00Z", "expired")]
    public void MonthlyPassFollowsTheOperatorsCalendarMonth(int month, string nowUtc, string? expected)
    {
        Assert.Equal(expected, Monthly(month).Board(Utc(nowUtc), Zagreb));
    }

    [Fact]
    public void MonthlyPassAllowsRepeatedRides()
    {
        var ticket = Monthly(4);

        Assert.Null(ticket.Board(Start, Zagreb));
        Assert.Null(ticket.Board(Start.AddHours(1), Zagreb));
        Assert.Null(ticket.Board(Start.AddDays(10), Zagreb));
    }

    [Fact]
    public void MonthlyPassUsesTheGivenTimeZone()
    {
        var now = Utc("2026-03-31T22:30:00Z");
        var london = TimeZoneInfo.FindSystemTimeZoneById("Europe/London");

        Assert.Null(Monthly(4).Board(now, Zagreb));
        Assert.Equal("not_yet_valid", Monthly(4).Board(now, london));
    }

    private static Ticket Monthly(int month) =>
        new() { Code = $"M-{month:00}", Kind = TicketKind.Monthly, Year = 2026, Month = month };

    private static DateTime Utc(string value) =>
        DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);
}
