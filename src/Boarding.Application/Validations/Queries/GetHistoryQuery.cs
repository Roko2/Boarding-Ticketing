using Boarding.Application.Interfaces;
using Boarding.Core.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Boarding.Application.Validations.Queries;

// Page counts from 1. Newest first unless OldestFirst.
public sealed record GetHistoryQuery(string TicketCode, int Page, int PageSize, bool OldestFirst);
public sealed record HistoryItem(string VehicleCode, DateTime AtUtc, bool Allowed, string? Reason);

public sealed class GetHistoryQueryHandler(IBoardingDbContext context)
{
    public async Task<IReadOnlyList<HistoryItem>> Handle(GetHistoryQuery query, CancellationToken cancellationToken)
    {
        var ticketCode = Ticket.NormalizeCode(query.TicketCode);
        var attempts = context.Attempts.Where(x => x.TicketCode == ticketCode);
        // Id breaks ties in the same direction (the demo clock gives many attempts the same time),
        // so oldest first is the exact reverse of newest first.
        var ordered = query.OldestFirst
            ? attempts.OrderBy(x => x.AtUtc).ThenBy(x => x.Id)
            : attempts.OrderByDescending(x => x.AtUtc).ThenByDescending(x => x.Id);
        return await ordered
            .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
            .Select(x => new HistoryItem(x.VehicleCode, DateTime.SpecifyKind(x.AtUtc, DateTimeKind.Utc),
                x.Allowed, x.Reason))
            .ToListAsync(cancellationToken);
    }
}
