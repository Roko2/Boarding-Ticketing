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
builder.Services.AddOpenApi();

var app = builder.Build();
await using (var scope = app.Services.CreateAsyncScope()) {
    await DemoData.InitializeAsync(scope.ServiceProvider.GetRequiredService<BoardingDbContext>());
}
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
// /openapi/v1.json, and Swagger UI showing it at /swagger, in every environment:
// the documented run starts as Production.
app.MapOpenApi();
app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "Boarding API v1"));
app.Run();

public partial class Program { }
