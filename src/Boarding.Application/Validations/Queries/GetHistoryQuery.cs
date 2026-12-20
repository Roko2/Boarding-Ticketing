using Boarding.Application.Interfaces;
using Boarding.Core.Tickets;
using Microsoft.EntityFrameworkCore;

namespace Boarding.Application.Validations.Queries;

public sealed record GetHistoryQuery(string TicketCode);
public sealed record HistoryItem(string VehicleCode, DateTime AtUtc, bool Allowed, string? Reason);

public sealed class GetHistoryQueryHandler(IBoardingDbContext context)
{
    public async Task<IReadOnlyList<HistoryItem>> Handle(GetHistoryQuery query, CancellationToken cancellationToken)
    {
        var ticketCode = Ticket.NormalizeCode(query.TicketCode);
        return await context.Attempts
            .Where(x => x.TicketCode == ticketCode)
            .OrderByDescending(x => x.AtUtc).ThenByDescending(x => x.Id)
            .Select(x => new HistoryItem(x.VehicleCode, DateTime.SpecifyKind(x.AtUtc, DateTimeKind.Utc),
                x.Allowed, x.Reason))
            .ToListAsync(cancellationToken);
    }
}
