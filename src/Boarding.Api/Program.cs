using Boarding.Api;
using Boarding.Application.Interfaces;
using Boarding.Application.Validations.Commands;
using Boarding.Application.Validations.Queries;
using Boarding.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var database = builder.Configuration.GetConnectionString("Boarding") ?? "Data Source=boarding.db";
builder.Services.AddDbContext<BoardingDbContext>(options => options.UseSqlite(database));
builder.Services.AddScoped<IBoardingDbContext>(services => services.GetRequiredService<BoardingDbContext>());
builder.Services.AddScoped<ValidateTicketCommandHandler>();
builder.Services.AddScoped<GetHistoryQueryHandler>();
builder.Services.AddSingleton<TimeProvider>(builder.Configuration["Demo:ClockFile"] is { Length: > 0 } path
    ? new DemoTimeProvider(path) : TimeProvider.System);
// The operator's time zone decides calendar months for monthly passes. An unknown id stops startup.
var timeZoneId = builder.Configuration["Operator:TimeZone"]
    ?? throw new InvalidOperationException("Set Operator:TimeZone, for example Europe/Zagreb.");
builder.Services.AddSingleton(TimeZoneInfo.FindSystemTimeZoneById(timeZoneId));
builder.Services.AddControllers();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope()) {
    await DemoData.InitializeAsync(scope.ServiceProvider.GetRequiredService<BoardingDbContext>());
}
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.Run();

public partial class Program { }
