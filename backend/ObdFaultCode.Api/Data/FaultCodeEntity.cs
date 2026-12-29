using ObdFaultCode.Api.Models;

namespace ObdFaultCode.Api.Data;

/// <summary>
/// Persistence shape for one fault code. Kept separate from the
/// <see cref="FaultCode"/> DTO so the HTTP contract can evolve without
/// dragging EF Core concerns (keys, setters) into it.
/// </summary>
public sealed class FaultCodeEntity
{
    /// <summary>Five-character DTC, e.g. P0300. Primary key.</summary>
    public string Code { get; set; } = string.Empty;

    public string System { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string PlainExplanation { get; set; } = string.Empty;

    public Severity Severity { get; set; }

    /// <summary>Stored as a JSON array in a single column (see ObdDbContext).</summary>
    public List<string> CommonCauses { get; set; } = [];

    public string DriveAdvice { get; set; } = string.Empty;

    /// <summary>Where the code's standard definition comes from, e.g. SAE J2012.</summary>
    public string Source { get; set; } = string.Empty;

    public FaultCode ToDto() => new(
        Code, System, Title, PlainExplanation, Severity, CommonCauses, DriveAdvice, Source);

    public static FaultCodeEntity FromDto(FaultCode code) => new()
    {
        Code = code.Code,
        System = code.System,
        Title = code.Title,
        PlainExplanation = code.PlainExplanation,
        Severity = code.Severity,
        CommonCauses = [.. code.CommonCauses],
        DriveAdvice = code.DriveAdvice,
        Source = code.Source,
    };

    /// <summary>Copies every field from <paramref name="source"/> onto this row.</summary>
    public void CopyFrom(FaultCodeEntity source)
    {
        System = source.System;
        Title = source.Title;
        PlainExplanation = source.PlainExplanation;
        Severity = source.Severity;
        CommonCauses = [.. source.CommonCauses];
        DriveAdvice = source.DriveAdvice;
        Source = source.Source;
    }
}
