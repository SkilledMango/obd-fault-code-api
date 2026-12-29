using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using ObdFaultCode.Api.Models;

namespace ObdFaultCode.Tests;

/// <summary>
/// Boots the real app against a throwaway SQLite file so integration tests
/// never touch a developer's fault-codes.db, and the startup seeding path
/// is exercised end to end.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath =
        Path.Combine(Path.GetTempPath(), $"obd-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:FaultCodes"] = $"Data Source={_dbPath}",
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            foreach (var suffix in new[] { "", "-shm", "-wal" })
            {
                try { File.Delete(_dbPath + suffix); } catch (IOException) { }
            }
        }
    }
}

public sealed class ApiIntegrationTests : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    public ApiIntegrationTests(ApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Get_KnownCode_ReturnsPlainLanguageEntry()
    {
        var entry = await _client.GetFromJsonAsync<FaultCode>("/api/fault-codes/P0420", JsonOptions);

        Assert.NotNull(entry);
        Assert.Equal("P0420", entry.Code);
        Assert.Contains("catalytic converter", entry.PlainExplanation,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Get_LowercaseCode_StillResolves()
    {
        var response = await _client.GetAsync("/api/fault-codes/p0171");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Get_UnknownCode_Returns404ProblemDetail()
    {
        var response = await _client.GetAsync("/api/fault-codes/P9999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("not a generic OBD-II code", body);
    }

    [Fact]
    public async Task List_WithSeverityFilter_ReturnsOnlyThatSeverity()
    {
        var results = await _client.GetFromJsonAsync<List<FaultCode>>(
            "/api/fault-codes?severity=Critical", JsonOptions);

        Assert.NotNull(results);
        Assert.NotEmpty(results);
        Assert.All(results, c => Assert.Equal(Severity.Critical, c.Severity));
    }

    [Fact]
    public async Task Systems_ListsTheFourFamilies()
    {
        var systems = await _client.GetFromJsonAsync<List<string>>(
            "/api/fault-codes/systems");

        Assert.NotNull(systems);
        Assert.Contains("Powertrain", systems);
        Assert.Contains("Network", systems);
    }

    [Fact]
    public async Task List_ReturnsSeededCatalogue()
    {
        var results = await _client.GetFromJsonAsync<List<FaultCode>>(
            "/api/fault-codes", JsonOptions);

        Assert.NotNull(results);
        Assert.True(results.Count >= 40, $"expected the seeded catalogue, got {results.Count}");
        Assert.Contains(results, c => c.Code == "P0300" && c.CommonCauses.Count > 0);
        Assert.All(results, c => Assert.False(string.IsNullOrWhiteSpace(c.Source)));
    }
}
