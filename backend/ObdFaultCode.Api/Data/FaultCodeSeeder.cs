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
        await EnsureAddedColumnsAsync(db, cancellationToken);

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

    // Columns added after the first release, with the SQL default used when
    // upgrading an existing database. The sync below overwrites the defaults
    // from the seed file immediately, so they only need to satisfy NOT NULL.
    private static readonly (string Name, string Default)[] AddedColumns =
    [
        ("Source", "''"),
        ("TitleHe", "''"),
        ("PlainExplanationHe", "''"),
        ("CommonCausesHe", "'[]'"),
        ("DriveAdviceHe", "''"),
    ];

    /// <summary>
    /// EnsureCreated never alters an existing database, so a database
    /// created before a column existed would break every query. Add any
    /// missing columns; the sync below then fills them from the seed file.
    /// (Still no migrations: this is reference data, and these additive
    /// upgrades are the whole schema history so far.)
    /// </summary>
    private static async Task EnsureAddedColumnsAsync(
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
            var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA table_info(FaultCodes);";
                await using var reader = await pragma.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    // Column 1 of table_info is the column name.
                    existingColumns.Add(reader.GetString(1));
                }
            }

            foreach (var (name, defaultValue) in AddedColumns)
            {
                if (!existingColumns.Contains(name))
                {
                    // Column names/defaults are compile-time constants above,
                    // never user input, so composing the DDL is safe here.
#pragma warning disable EF1002 // interpolated DDL from constants only
                    await db.Database.ExecuteSqlRawAsync(
                        $"ALTER TABLE FaultCodes ADD COLUMN {name} TEXT NOT NULL DEFAULT {defaultValue};",
                        cancellationToken);
#pragma warning restore EF1002
                }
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
                || string.IsNullOrWhiteSpace(code.TitleHe)
                || string.IsNullOrWhiteSpace(code.PlainExplanation)
                || string.IsNullOrWhiteSpace(code.PlainExplanationHe)
                || code.CommonCauses.Count == 0
                || code.CommonCauses.Any(string.IsNullOrWhiteSpace)
                // Hebrew causes mirror the English ones 1:1, so a translation
                // can never silently drift out of sync with its source.
                || code.CommonCausesHe.Count != code.CommonCauses.Count
                || code.CommonCausesHe.Any(string.IsNullOrWhiteSpace)
                || string.IsNullOrWhiteSpace(code.DriveAdvice)
                || string.IsNullOrWhiteSpace(code.DriveAdviceHe)
                || string.IsNullOrWhiteSpace(code.Source))
            {
                throw new InvalidOperationException(
                    $"Seed entry '{code.Code}' is incomplete: system, title, explanation, " +
                    "at least one cause, drive advice and a definition source are all " +
                    "required, in English and Hebrew alike.");
            }
        }
    }
}
