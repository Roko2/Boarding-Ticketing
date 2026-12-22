using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Boarding.Api.Validations;

// POST body. Properties, not positional parameters: the OpenAPI generator reads attributes
// from properties only. A missing code stays "" and [Required] rejects it.
public sealed record PassRequest
{
    [Required, StringLength(64)]
    [Description("Ticket code, at most 64 characters. Matched ignoring surrounding spaces and case.")]
    public string TicketCode { get; init; } = "";

    [Required, StringLength(64)]
    [Description("Vehicle the reader is in, at most 64 characters. Stored trimmed, otherwise as sent.")]
    public string VehicleCode { get; init; } = "";
}
