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

    /// <summary>Hebrew title; every entry is bilingual (see FaultCode).</summary>
    public string TitleHe { get; set; } = string.Empty;

    public string PlainExplanation { get; set; } = string.Empty;

    public string PlainExplanationHe { get; set; } = string.Empty;

    public Severity Severity { get; set; }

    /// <summary>Stored as a JSON array in a single column (see ObdDbContext).</summary>
    public List<string> CommonCauses { get; set; } = [];

    /// <summary>Hebrew causes, same JSON-array storage; mirrors CommonCauses 1:1.</summary>
    public List<string> CommonCausesHe { get; set; } = [];

    public string DriveAdvice { get; set; } = string.Empty;

    public string DriveAdviceHe { get; set; } = string.Empty;

    /// <summary>Where the code's standard definition comes from, e.g. SAE J2012.</summary>
    public string Source { get; set; } = string.Empty;

    public FaultCode ToDto() => new(
        Code, System, Title, TitleHe, PlainExplanation, PlainExplanationHe,
        Severity, CommonCauses, CommonCausesHe, DriveAdvice, DriveAdviceHe, Source);

    public static FaultCodeEntity FromDto(FaultCode code) => new()
    {
        Code = code.Code,
        System = code.System,
        Title = code.Title,
        TitleHe = code.TitleHe,
        PlainExplanation = code.PlainExplanation,
        PlainExplanationHe = code.PlainExplanationHe,
        Severity = code.Severity,
        CommonCauses = [.. code.CommonCauses],
        CommonCausesHe = [.. code.CommonCausesHe],
        DriveAdvice = code.DriveAdvice,
        DriveAdviceHe = code.DriveAdviceHe,
        Source = code.Source,
    };

    /// <summary>Copies every field from <paramref name="source"/> onto this row.</summary>
    public void CopyFrom(FaultCodeEntity source)
    {
        System = source.System;
        Title = source.Title;
        TitleHe = source.TitleHe;
        PlainExplanation = source.PlainExplanation;
        PlainExplanationHe = source.PlainExplanationHe;
        Severity = source.Severity;
        CommonCauses = [.. source.CommonCauses];
        CommonCausesHe = [.. source.CommonCausesHe];
        DriveAdvice = source.DriveAdvice;
        DriveAdviceHe = source.DriveAdviceHe;
        Source = source.Source;
    }
}
