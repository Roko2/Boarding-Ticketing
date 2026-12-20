using Boarding.Core.Tickets;
using Boarding.Core.Validations;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Boarding.Application.Interfaces;

public interface IBoardingDbContext
{
    DbSet<Ticket> Tickets { get; }
    DbSet<Attempt> Attempts { get; }
    ChangeTracker ChangeTracker { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
