using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ObdFaultCode.Api.Data;
using ObdFaultCode.Api.Models;
using ObdFaultCode.Api.Services;

namespace ObdFaultCode.Tests;

/// <summary>
/// Catalogue tests against a real (in-memory) SQLite database seeded from
/// the shipped seed file, so EF translation and the seeder are exercised
/// exactly as in production — no mocks of the query layer.
/// </summary>
public sealed class FaultCodeCatalogueTests : IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private ObdDbContext _db = null!;
    private FaultCodeCatalogue _catalogue = null!;

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ObdDbContext>()
            .UseSqlite(_connection)
            .Options;
        _db = new ObdDbContext(options);
        await FaultCodeSeeder.SyncAsync(_db);
        _catalogue = new FaultCodeCatalogue(_db);
    }

    public async Task DisposeAsync()
    {
        await _db.DisposeAsync();
        await _connection.DisposeAsync();
    }

    [Theory]
    [InlineData("P0300")]
    [InlineData("p0300")]
    [InlineData("  P0300  ")]
    public async Task Find_NormalisesCaseAndWhitespace(string raw)
    {
        var entry = await _catalogue.FindAsync(raw);

        Assert.NotNull(entry);
        Assert.Equal("P0300", entry.Code);
        Assert.Equal(Severity.High, entry.Severity);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("P300")]
    [InlineData("P03000")]
    [InlineData("X0300")]
    [InlineData("P03A0")]
    [InlineData("not-a-code")]
    public async Task Find_RejectsMalformedInput(string? raw)
    {
        Assert.Null(await _catalogue.FindAsync(raw));
    }

    [Fact]
    public async Task Find_UnknownWellFormedCode_ReturnsNull()
    {
        // Well-formed but not a generic code in the catalogue: no guessing.
        Assert.Null(await _catalogue.FindAsync("P9999"));
    }

    [Fact]
    public async Task Catalogue_HasNoDuplicateCodes_AndEveryEntryIsComplete()
    {
        var all = await _catalogue.AllAsync();
        var codes = all.Select(c => c.Code).ToList();

        Assert.Equal(codes.Count, codes.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(all, entry =>
        {
            Assert.Equal(entry.Code, FaultCodeCatalogue.Normalise(entry.Code));
            Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            Assert.False(string.IsNullOrWhiteSpace(entry.TitleHe));
            Assert.False(string.IsNullOrWhiteSpace(entry.PlainExplanation));
            Assert.False(string.IsNullOrWhiteSpace(entry.PlainExplanationHe));
            Assert.NotEmpty(entry.CommonCauses);
            // Hebrew causes mirror the English ones 1:1.
            Assert.Equal(entry.CommonCauses.Count, entry.CommonCausesHe.Count);
            Assert.All(entry.CommonCausesHe, c => Assert.False(string.IsNullOrWhiteSpace(c)));
            Assert.False(string.IsNullOrWhiteSpace(entry.DriveAdvice));
            Assert.False(string.IsNullOrWhiteSpace(entry.DriveAdviceHe));
            Assert.False(string.IsNullOrWhiteSpace(entry.Source));
        });
    }

    [Fact]
    public async Task Search_FiltersBySystemSeverityAndText()
    {
        var network = await _catalogue.SearchAsync("network", null, null);
        Assert.NotEmpty(network);
        Assert.All(network, c => Assert.Equal("Network", c.System));

        var critical = await _catalogue.SearchAsync(null, Severity.Critical, null);
        Assert.NotEmpty(critical);
        Assert.All(critical, c => Assert.Equal(Severity.Critical, c.Severity));

        // Case-insensitive text search across title/explanation.
        var misfires = await _catalogue.SearchAsync(null, null, "MISFIRE");
        Assert.Contains(misfires, c => c.Code == "P0300");
        Assert.Contains(misfires, c => c.Code == "P0301");
    }

    [Fact]
    public async Task Search_MatchesHebrewText()
    {
        // "הצתה" (ignition) appears in the Hebrew misfire titles/explanations.
        var results = await _catalogue.SearchAsync(null, null, "הצתה");
        Assert.Contains(results, c => c.Code == "P0300");
        Assert.Contains(results, c => c.Code == "P0301");

        var entry = await _catalogue.FindAsync("P0300");
        Assert.NotNull(entry);
        Assert.Contains("הצתה", entry.TitleHe);
    }

    [Fact]
    public async Task Search_LikeWildcardsAreLiteral()
    {
        // "%" must not act as a match-everything wildcard.
        var results = await _catalogue.SearchAsync(null, null, "%");
        Assert.Empty(results);
    }

    [Fact]
    public async Task Search_NoFilters_ReturnsWholeCatalogueSortedByCode()
    {
        var all = await _catalogue.SearchAsync(null, null, null);
        var catalogue = await _catalogue.AllAsync();

        Assert.Equal(catalogue.Count, all.Count);
        Assert.Equal(all.Select(c => c.Code).OrderBy(c => c), all.Select(c => c.Code));
    }

    [Fact]
    public async Task Systems_CoversAllFourDtcFamilies()
    {
        Assert.Equal(
            new[] { "Body", "Chassis", "Network", "Powertrain" },
            await _catalogue.SystemsAsync());
    }

    [Fact]
    public async Task Seeder_IsIdempotent_AndRepairsDrift()
    {
        var before = await _catalogue.AllAsync();

        // Simulate drift: corrupt a row, delete one, add a stale one.
        var p0300 = await _db.FaultCodes.SingleAsync(e => e.Code == "P0300");
        p0300.Title = "Corrupted title";
        var p0171 = await _db.FaultCodes.SingleAsync(e => e.Code == "P0171");
        _db.FaultCodes.Remove(p0171);
        _db.FaultCodes.Add(new FaultCodeEntity
        {
            Code = "P9999",
            System = "Powertrain",
            Title = "Stale row",
            PlainExplanation = "Not in the seed file.",
            Severity = Severity.Low,
            CommonCauses = ["Stale"],
            DriveAdvice = "None.",
            Source = "Stale",
        });
        await _db.SaveChangesAsync();
        _db.ChangeTracker.Clear();

        var count = await FaultCodeSeeder.SyncAsync(_db);
        _db.ChangeTracker.Clear();

        Assert.Equal(before.Count, count);
        var after = await _catalogue.AllAsync();
        Assert.Equal(before.Select(c => c.Code), after.Select(c => c.Code));
        Assert.Equal(
            before.Single(c => c.Code == "P0300").Title,
            after.Single(c => c.Code == "P0300").Title);
        Assert.Null(await _catalogue.FindAsync("P9999"));

        // A second sync changes nothing.
        await FaultCodeSeeder.SyncAsync(_db);
        _db.ChangeTracker.Clear();
        Assert.Equal(before.Count, (await _catalogue.AllAsync()).Count);
    }

    [Fact]
    public async Task Seeder_UpgradesDatabaseCreatedBeforeSourceColumn()
    {
        // A database from the first release: same table, no Source or
        // Hebrew columns. EnsureCreated alone would leave it broken; the
        // seeder must add the columns and fill them from the seed file.
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using (var create = connection.CreateCommand())
        {
            create.CommandText = """
                CREATE TABLE FaultCodes (
                    Code TEXT NOT NULL PRIMARY KEY,
                    System TEXT NOT NULL,
                    Title TEXT NOT NULL,
                    PlainExplanation TEXT NOT NULL,
                    Severity TEXT NOT NULL,
                    CommonCauses TEXT NOT NULL,
                    DriveAdvice TEXT NOT NULL
                );
                """;
            await create.ExecuteNonQueryAsync();
        }

        var options = new DbContextOptionsBuilder<ObdDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var db = new ObdDbContext(options);

        var count = await FaultCodeSeeder.SyncAsync(db);

        Assert.True(count >= 40, $"expected the full catalogue, got {count}");
        var catalogue = new FaultCodeCatalogue(db);
        var entry = await catalogue.FindAsync("P0011");
        Assert.NotNull(entry);
        Assert.False(string.IsNullOrWhiteSpace(entry.Source));
        Assert.False(string.IsNullOrWhiteSpace(entry.TitleHe));
        Assert.Equal(entry.CommonCauses.Count, entry.CommonCausesHe.Count);
    }
}
