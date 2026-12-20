namespace Boarding.Core.Tickets;

public enum TicketKind { Single, Timed, Monthly }

public sealed class Ticket
{
    public required string Code { get; init; }
    public TicketKind Kind { get; init; }
    public DateTime? FirstUseUtc { get; set; }
    public int? Year { get; init; }
    public int? Month { get; init; }

    // Codes match ignoring surrounding spaces and case. The seeded codes are upper case.
    public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

    // Returns the reason boarding is declined, or null when it is allowed.
    public string? Board(DateTime nowUtc)
    {
        if (FirstUseUtc is not null) { return "used"; }

        FirstUseUtc = nowUtc;
        return null;
    }
}
