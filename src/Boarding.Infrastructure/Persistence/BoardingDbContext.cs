using Boarding.Application.Interfaces;
using Boarding.Core.Tickets;
using Boarding.Core.Validations;
using Microsoft.EntityFrameworkCore;

namespace Boarding.Infrastructure.Persistence;

public sealed class BoardingDbContext(DbContextOptions<BoardingDbContext> options) : DbContext(options), IBoardingDbContext
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Attempt> Attempts => Set<Attempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Ticket>().HasKey(x => x.Code);
        // Saving a ticket fails if another request changed FirstUseUtc after this one read it.
        modelBuilder.Entity<Ticket>().Property(x => x.FirstUseUtc).IsConcurrencyToken();
        // The history reads one ticket's attempts, newest first.
        modelBuilder.Entity<Attempt>().HasIndex(x => new { x.TicketCode, x.AtUtc });
    }
}
