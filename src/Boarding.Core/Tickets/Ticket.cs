namespace Boarding.Core.Tickets;

public enum TicketKind { Single, Timed, Monthly }

public sealed class Ticket
{
    private static readonly TimeSpan TimedValidity = TimeSpan.FromMinutes(90);

    public required string Code { get; init; }
    public TicketKind Kind { get; init; }
    public DateTime? FirstUseUtc { get; set; }
    public int? Year { get; init; }
    public int? Month { get; init; }

    // Codes match ignoring surrounding spaces and case. The seeded codes are upper case.
    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    // Returns the reason boarding is declined, or null when it is allowed.
    // All times are UTC; the operator's time zone only decides which calendar month it is.
    public string? Board(DateTime nowUtc, TimeZoneInfo operatorTimeZone)
    {
        var reason = Kind switch {
            TicketKind.Single => FirstUseUtc is null ? null : "used",
            TicketKind.Timed => FirstUseUtc is null || nowUtc < FirstUseUtc + TimedValidity ? null : "expired",
            TicketKind.Monthly => MonthlyReason(nowUtc, operatorTimeZone),
            _ => throw new InvalidOperationException($"Unknown ticket kind {Kind}.")
        };

        // Only the first successful use is kept; later rides don't move it.
        if (reason is null) { FirstUseUtc ??= nowUtc; }
        return reason;
    }

    // Months follow the operator's local time: in Zagreb, 2026-03-31T22:30Z is already 1 April.
    private string? MonthlyReason(DateTime nowUtc, TimeZoneInfo operatorTimeZone)
    {
        var local = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, operatorTimeZone);
        var current = local.Year * 12 + local.Month;
        var valid = Year * 12 + Month; // null when the pass has no month, so it is never valid
        return current == valid ? null : current < valid ? "not_yet_valid" : "expired";
    }
}
