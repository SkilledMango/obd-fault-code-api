using Microsoft.AspNetCore.Mvc;
using ObdFaultCode.Api.Models;
using ObdFaultCode.Api.Services;

namespace ObdFaultCode.Api.Controllers;

[ApiController]
[Route("api/fault-codes")]
public sealed class FaultCodesController(FaultCodeCatalogue catalogue) : ControllerBase
{
    /// <summary>Lists fault codes, optionally filtered.</summary>
    /// <param name="system">Powertrain, Body, Chassis or Network.</param>
    /// <param name="severity">Low, Medium, High or Critical.</param>
    /// <param name="search">Free text (English or Hebrew) matched against code, title and explanation.</param>
    /// <param name="cancellationToken">Request cancellation.</param>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FaultCode>>> List(
        [FromQuery] string? system,
        [FromQuery] Severity? severity,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        var results = await catalogue.SearchAsync(system, severity, search, cancellationToken);
        return Ok(results);
    }

    /// <summary>The distinct systems present in the catalogue.</summary>
    [HttpGet("systems")]
    public async Task<ActionResult<IReadOnlyList<string>>> Systems(
        CancellationToken cancellationToken) =>
        Ok(await catalogue.SystemsAsync(cancellationToken));

    /// <summary>
    /// Looks up one code. Input is case-insensitive and may carry surrounding
    /// whitespace (" p0300 " works). Unknown or malformed codes return 404
    /// with a plain-language problem detail — never a guess.
    /// </summary>
    [HttpGet("{code}")]
    public async Task<ActionResult<FaultCode>> Get(
        string code, CancellationToken cancellationToken)
    {
        var entry = await catalogue.FindAsync(code, cancellationToken);
        if (entry is null)
        {
            return Problem(
                title: "Fault code not found",
                detail: $"'{code}' is not a generic OBD-II code in this catalogue. " +
                        "Manufacturer-specific codes vary by make and are not guessed at here.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(entry);
    }
}
