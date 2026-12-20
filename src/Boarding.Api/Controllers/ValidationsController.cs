using System.ComponentModel.DataAnnotations;
using Boarding.Application.Validations.Commands;
using Boarding.Application.Validations.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Boarding.Api.Controllers;

public sealed record PassRequest(
    [Required, StringLength(64)] string TicketCode,
    [Required, StringLength(64)] string VehicleCode);

[ApiController]
[Route("api/v1/validations")]
public sealed class ValidationsController(ValidateTicketCommandHandler validate, GetHistoryQueryHandler history)
    : ControllerBase
{
    [HttpPost]
    public Task<Decision> Validate(PassRequest request, CancellationToken cancellationToken) =>
        validate.Handle(new(request.TicketCode, request.VehicleCode), cancellationToken);

    [HttpGet("{ticketCode}")]
    public Task<IReadOnlyList<HistoryItem>> History([StringLength(64)] string ticketCode,
        CancellationToken cancellationToken) =>
        history.Handle(new(ticketCode), cancellationToken);
}
