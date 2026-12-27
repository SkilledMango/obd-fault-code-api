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
    /// <param name="search">Free text matched against code, title and explanation.</param>
    [HttpGet]
    public ActionResult<IReadOnlyList<FaultCode>> List(
        [FromQuery] string? system,
        [FromQuery] Severity? severity,
        [FromQuery] string? search)
    {
        var results = catalogue.Search(system, severity, search);
        return Ok(results);
    }

    /// <summary>The distinct systems present in the catalogue.</summary>
    [HttpGet("systems")]
    public ActionResult<IReadOnlyList<string>> Systems() => Ok(catalogue.Systems);

    /// <summary>
    /// Looks up one code. Input is case-insensitive and may carry surrounding
    /// whitespace (" p0300 " works). Unknown or malformed codes return 404
    /// with a plain-language problem detail — never a guess.
    /// </summary>
    [HttpGet("{code}")]
    public ActionResult<FaultCode> Get(string code)
    {
        var entry = catalogue.Find(code);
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
