using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ObdFaultCode.Api.Models;
using ObdFaultCode.Api.Services;

namespace ObdFaultCode.Api.Data;

/// <summary>
/// Loads the catalogue from the seed data file (<c>Data/fault-codes.json</c>,
/// embedded in the assembly so it travels with the binary) and syncs it
/// into SQLite on startup.
///
/// The seed file is the source of truth: rows missing from the database are
/// inserted, changed rows are updated, and rows no longer in the file are
/// removed. That makes catalogue edits a data-file change plus a restart —
/// no migration, no manual SQL — and re-running the sync is a no-op.
/// </summary>
public static class FaultCodeSeeder
{
    private const string SeedResourceName = "ObdFaultCode.Api.Data.fault-codes.json";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>Reads and validates the embedded seed file.</summary>
    public static IReadOnlyList<FaultCode> LoadSeed()
    {
        var assembly = typeof(FaultCodeSeeder).Assembly;
        using var stream = assembly.GetManifestResourceStream(SeedResourceName)
            ?? throw new InvalidOperationException(
                $"Seed resource '{SeedResourceName}' not found in {assembly.GetName().Name}.");

        var codes = JsonSerializer.Deserialize<List<FaultCode>>(stream, JsonOptions)
            ?? throw new InvalidOperationException("Seed file deserialised to null.");

        Validate(codes);
        return codes;
    }

    /// <summary>
    /// Creates the schema if needed and syncs the seed file into it.
    /// Returns the number of codes in the catalogue after syncing.
    /// </summary>
    public static async Task<int> SyncAsync(
        ObdDbContext db, CancellationToken cancellationToken = default)
    {
        var seed = LoadSeed();

        await db.Database.EnsureCreatedAsync(cancellationToken);
        await EnsureSourceColumnAsync(db, cancellationToken);

        var existing = await db.FaultCodes
            .ToDictionaryAsync(e => e.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var seedCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var code in seed)
        {
            seedCodes.Add(code.Code);
            var incoming = FaultCodeEntity.FromDto(code);
            if (existing.TryGetValue(code.Code, out var row))
            {
                row.CopyFrom(incoming);
            }
            else
            {
                db.FaultCodes.Add(incoming);
            }
        }

        foreach (var stale in existing.Values.Where(e => !seedCodes.Contains(e.Code)))
        {
            db.FaultCodes.Remove(stale);
        }

        await db.SaveChangesAsync(cancellationToken);
        return seed.Count;
    }

    /// <summary>
    /// EnsureCreated never alters an existing database, so a database
    /// created before the Source column existed would break every query.
    /// Add the column if it is missing; the sync below then fills it from
    /// the seed file. (Still no migrations: this is reference data, and
    /// this one additive upgrade is the whole schema history so far.)
    /// </summary>
    private static async Task EnsureSourceColumnAsync(
        ObdDbContext db, CancellationToken cancellationToken)
    {
        var connection = db.Database.GetDbConnection();
        var wasClosed = connection.State != System.Data.ConnectionState.Open;
        if (wasClosed)
        {
            await connection.OpenAsync(cancellationToken);
        }

        try
        {
            await using var pragma = connection.CreateCommand();
            pragma.CommandText = "PRAGMA table_info(FaultCodes);";
            var hasSource = false;
            await using (var reader = await pragma.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    // Column 1 of table_info is the column name.
                    if (string.Equals(reader.GetString(1), "Source", StringComparison.OrdinalIgnoreCase))
                    {
                        hasSource = true;
                    }
                }
            }

            if (!hasSource)
            {
                await db.Database.ExecuteSqlRawAsync(
                    "ALTER TABLE FaultCodes ADD COLUMN Source TEXT NOT NULL DEFAULT '';",
                    cancellationToken);
            }
        }
        finally
        {
            if (wasClosed)
            {
                await connection.CloseAsync();
            }
        }
    }

    /// <summary>
    /// Fails fast on a bad seed file instead of serving a broken catalogue:
    /// every code must be well-formed and unique, and every entry complete.
    /// </summary>
    private static void Validate(IReadOnlyList<FaultCode> codes)
    {
        if (codes.Count == 0)
        {
            throw new InvalidOperationException("Seed file contains no fault codes.");
        }

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in codes)
        {
            if (FaultCodeCatalogue.Normalise(code.Code) != code.Code)
            {
                throw new InvalidOperationException(
                    $"Seed code '{code.Code}' is not a canonical DTC (system letter + four digits).");
            }

            if (!seen.Add(code.Code))
            {
                throw new InvalidOperationException($"Seed file duplicates code '{code.Code}'.");
            }

            if (string.IsNullOrWhiteSpace(code.System)
                || string.IsNullOrWhiteSpace(code.Title)
                || string.IsNullOrWhiteSpace(code.PlainExplanation)
                || code.CommonCauses.Count == 0
                || code.CommonCauses.Any(string.IsNullOrWhiteSpace)
                || string.IsNullOrWhiteSpace(code.DriveAdvice)
                || string.IsNullOrWhiteSpace(code.Source))
            {
                throw new InvalidOperationException(
                    $"Seed entry '{code.Code}' is incomplete: system, title, explanation, " +
                    "at least one cause, drive advice and a definition source are all required.");
            }
        }
    }
}
