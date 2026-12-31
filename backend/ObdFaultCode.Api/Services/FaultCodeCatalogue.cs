using Microsoft.EntityFrameworkCore;
using ObdFaultCode.Api.Data;
using ObdFaultCode.Api.Models;

namespace ObdFaultCode.Api.Services;

/// <summary>
/// Query surface over the persisted catalogue of generic (SAE-standardised)
/// OBD-II fault codes. Rows live in SQLite via EF Core and are seeded from
/// <c>Data/fault-codes.json</c> at startup (see <see cref="FaultCodeSeeder"/>).
/// Manufacturer-specific codes (P1xxx and friends) are deliberately out of
/// scope: their meaning varies by make, so guessing at them would mislead
/// drivers.
///
/// Lookup normalises user input — "p0300", " P0300 " and "P0300" all resolve
/// to the same entry — because codes arrive from scanners, photos and
/// handwriting, not from careful typists.
/// </summary>
public sealed class FaultCodeCatalogue(ObdDbContext db)
{
    /// <summary>Every code in the catalogue, ordered by code.</summary>
    public async Task<IReadOnlyList<FaultCode>> AllAsync(
        CancellationToken cancellationToken = default)
    {
        var entities = await db.FaultCodes
            .AsNoTracking()
            .OrderBy(e => e.Code)
            .ToListAsync(cancellationToken);
        return entities.Select(e => e.ToDto()).ToList();
    }

    /// <summary>The distinct systems present in the catalogue, sorted.</summary>
    public async Task<IReadOnlyList<string>> SystemsAsync(
        CancellationToken cancellationToken = default) =>
        await db.FaultCodes
            .AsNoTracking()
            .Select(e => e.System)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync(cancellationToken);

    /// <summary>Returns the entry for <paramref name="rawCode"/>, or null.</summary>
    public async Task<FaultCode?> FindAsync(
        string? rawCode, CancellationToken cancellationToken = default)
    {
        var normalised = Normalise(rawCode);
        if (normalised is null)
        {
            return null;
        }

        var entity = await db.FaultCodes
            .AsNoTracking()
            .SingleOrDefaultAsync(e => e.Code == normalised, cancellationToken);
        return entity?.ToDto();
    }

    /// <summary>
    /// Filters the catalogue. Every supplied filter must match; a null or
    /// blank filter matches everything. Text search is case-insensitive
    /// (SQLite LIKE) across code, title and explanation in both languages,
    /// so a Hebrew keyword finds the entry just as an English one does.
    /// </summary>
    public async Task<IReadOnlyList<FaultCode>> SearchAsync(
        string? system, Severity? severity, string? text,
        CancellationToken cancellationToken = default)
    {
        IQueryable<FaultCodeEntity> query = db.FaultCodes.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(system))
        {
            var wanted = system.Trim().ToLowerInvariant();
            query = query.Where(e => e.System.ToLower() == wanted);
        }

        if (severity is not null)
        {
            query = query.Where(e => e.Severity == severity);
        }

        if (!string.IsNullOrWhiteSpace(text))
        {
            // Escape LIKE wildcards so a search for "%" or "_" is literal.
            var needle = text.Trim()
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_");
            var pattern = $"%{needle}%";
            query = query.Where(e =>
                EF.Functions.Like(e.Code, pattern, "\\")
                || EF.Functions.Like(e.Title, pattern, "\\")
                || EF.Functions.Like(e.TitleHe, pattern, "\\")
                || EF.Functions.Like(e.PlainExplanation, pattern, "\\")
                || EF.Functions.Like(e.PlainExplanationHe, pattern, "\\"));
        }

        var entities = await query
            .OrderBy(e => e.Code)
            .ToListAsync(cancellationToken);
        return entities.Select(e => e.ToDto()).ToList();
    }

    /// <summary>
    /// Canonical form of a DTC: trimmed, upper-case, exactly one system
    /// letter (P/B/C/U) plus four digits. Returns null for anything else,
    /// so malformed input is a clean "not found" instead of a crash.
    /// </summary>
    public static string? Normalise(string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return null;
        }

        var code = rawCode.Trim().ToUpperInvariant();
        if (code.Length != 5 || !"PBCU".Contains(code[0]))
        {
            return null;
        }

        return code.Skip(1).All(char.IsDigit) ? code : null;
    }
}
