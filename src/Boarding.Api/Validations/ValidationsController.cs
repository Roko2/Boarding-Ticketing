using Boarding.Application.Validations.Commands;
using Boarding.Application.Validations.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Boarding.Api.Validations;

[ApiController]
[Route("api/v1/validations")]
public sealed class ValidationsController(ValidateTicketCommandHandler validate, GetHistoryQueryHandler history)
    : ControllerBase
{
    // The OpenAPI description lists 200, 400 and 500. A 500 has no body: there is no exception handler.
    [HttpPost]
    [EndpointSummary("Decide whether a ticket may board, and record the attempt.")]
    [ProducesResponseType<Decision>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public Task<Decision> Validate(PassRequest request, CancellationToken cancellationToken) =>
        validate.Handle(new(request.TicketCode, request.VehicleCode), cancellationToken);

    [HttpGet("{ticketCode}")]
    [EndpointSummary("Get a ticket's validation attempts, one page at a time, newest first unless order=asc.")]
    [ProducesResponseType<IReadOnlyList<HistoryItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public Task<IReadOnlyList<HistoryItem>> History([FromQuery] HistoryRequest request,
        CancellationToken cancellationToken) =>
        history.Handle(new(request.TicketCode, request.Page, request.PageSize, request.Order == "asc"),
            cancellationToken);
}
