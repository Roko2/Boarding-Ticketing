using System.ComponentModel.DataAnnotations;
using Boarding.Application.Validations.Commands;
using Boarding.Application.Validations.Queries;
using Microsoft.AspNetCore.Mvc;

namespace Boarding.Api.Controllers;

public sealed record PassRequest(
    [Required, StringLength(64)] string TicketCode,
    [Required, StringLength(64)] string VehicleCode);

// GET {ticketCode}?page=1&pageSize=10&order=desc: one page at a time, newest first unless order=asc.
// The page cap keeps (Page - 1) * PageSize within int.
// An empty order= counts as not given (newest first); an empty page= or pageSize= is a 400.
public sealed record HistoryRequest(
    [FromRoute, StringLength(64)] string TicketCode,
    [FromQuery, Range(1, 1_000_000)] int Page = 1,
    [FromQuery, AllowedValues(10, 50, 100)] int PageSize = 10,
    [FromQuery, AllowedValues("desc", "asc")] string Order = "desc");

[ApiController]
[Route("api/v1/validations")]
public sealed class ValidationsController(ValidateTicketCommandHandler validate, GetHistoryQueryHandler history)
    : ControllerBase
{
    [HttpPost]
    public Task<Decision> Validate(PassRequest request, CancellationToken cancellationToken) =>
        validate.Handle(new(request.TicketCode, request.VehicleCode), cancellationToken);

    [HttpGet("{ticketCode}")]
    public Task<IReadOnlyList<HistoryItem>> History([FromQuery] HistoryRequest request,
        CancellationToken cancellationToken) =>
        history.Handle(new(request.TicketCode, request.Page, request.PageSize, request.Order == "asc"),
            cancellationToken);
}
