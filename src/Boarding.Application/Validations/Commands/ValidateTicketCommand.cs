using Boarding.Application.Interfaces;
using Boarding.Core.Tickets;
using Boarding.Core.Validations;
using Microsoft.EntityFrameworkCore;

namespace Boarding.Application.Validations.Commands;

public sealed record ValidateTicketCommand(string TicketCode, string VehicleCode);
public sealed record Decision(bool Allowed, string? Reason);

public sealed class ValidateTicketCommandHandler(
    IBoardingDbContext context, TimeProvider clock, TimeZoneInfo operatorTimeZone)
{
    public async Task<Decision> Handle(ValidateTicketCommand command, CancellationToken cancellationToken)
    {
        var ticketCode = Ticket.NormalizeCode(command.TicketCode);
        var vehicleCode = command.VehicleCode.Trim();
        var now = clock.GetUtcNow().UtcDateTime;
        try {
            return await Decide(ticketCode, vehicleCode, now, cancellationToken);
        }
        catch (DbUpdateConcurrencyException) {
            // Another reader used this ticket after we read it. Decide again on the saved state.
            // One retry is enough: FirstUseUtc changes only once, so the second save can't conflict.
            context.ChangeTracker.Clear();
            return await Decide(ticketCode, vehicleCode, now, cancellationToken);
        }
    }

    // Every attempt is recorded, allowed or declined, in the same save as the ticket's first use.
    private async Task<Decision> Decide(string ticketCode, string vehicleCode, DateTime now,
        CancellationToken cancellationToken)
    {
        var ticket = await context.Tickets.FindAsync([ticketCode], cancellationToken);
        var reason = ticket is null ? "unknown" : ticket.Board(now, operatorTimeZone);
        bool allowed = reason is null;
        context.Attempts.Add(new Attempt {
            TicketCode = ticketCode,
            VehicleCode = vehicleCode,
            AtUtc = now,
            Allowed = allowed,
            Reason = reason
        });
        await context.SaveChangesAsync(cancellationToken);
        return new(allowed, reason);
    }
}
