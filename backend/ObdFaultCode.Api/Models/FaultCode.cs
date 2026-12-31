namespace ObdFaultCode.Api.Models;

/// <summary>How urgently a fault code should be looked at.</summary>
public enum Severity
{
    Low,
    Medium,
    High,
    Critical,
}

/// <summary>
/// One generic OBD-II diagnostic trouble code (DTC) explained in plain
/// language. <see cref="Code"/> follows the standard five-character format:
/// a system letter (P powertrain, B body, C chassis, U network) followed by
/// four digits, e.g. P0300. <see cref="Source"/> names where the code's
/// standard definition comes from; the plain-language text is written for
/// this project, not copied from the standard. Every entry is bilingual:
/// the <c>He</c> fields carry the same explanation in Hebrew, so an Israeli
/// driver reading a scanner in English can still get the answer in Hebrew.
/// </summary>
public sealed record FaultCode(
    string Code,
    string System,
    string Title,
    string TitleHe,
    string PlainExplanation,
    string PlainExplanationHe,
    Severity Severity,
    IReadOnlyList<string> CommonCauses,
    IReadOnlyList<string> CommonCausesHe,
    string DriveAdvice,
    string DriveAdviceHe,
    string Source);
