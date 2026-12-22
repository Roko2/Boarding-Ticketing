using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace Boarding.Api.Validations;

// GET {ticketCode}?page=1&pageSize=10&order=desc: one page at a time, newest first unless order=asc.
// A missing value keeps its default; an empty or other value is a 400.
// The page cap keeps (Page - 1) * PageSize within int.
// Properties, not positional parameters: the OpenAPI generator reads attributes from properties only.
public sealed record HistoryRequest
{
    [FromRoute(Name = "ticketCode"), StringLength(64)]
    [Description("Ticket code, at most 64 characters. Matched ignoring surrounding spaces and case.")]
    public string TicketCode { get; init; } = "";

    [FromQuery(Name = "page"), Range(1, 1_000_000)]
    [Description("Page number, from 1. Default 1.")]
    public int Page { get; init; } = 1;

    [FromQuery(Name = "pageSize"), AllowedValues(10, 50, 100)]
    [Description("Attempts per page: 10 (default), 50 or 100.")]
    public int PageSize { get; init; } = 10;

    [FromQuery(Name = "order"), AllowedValues("desc", "asc")]
    [Description("desc (default, newest first) or asc (oldest first).")]
    public string Order { get; init; } = "desc";
}
