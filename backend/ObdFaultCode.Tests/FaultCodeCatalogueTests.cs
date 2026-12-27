using ObdFaultCode.Api.Models;
using ObdFaultCode.Api.Services;

namespace ObdFaultCode.Tests;

public sealed class FaultCodeCatalogueTests
{
    private readonly FaultCodeCatalogue _catalogue = new();

    [Theory]
    [InlineData("P0300")]
    [InlineData("p0300")]
    [InlineData("  P0300  ")]
    public void Find_NormalisesCaseAndWhitespace(string raw)
    {
        var entry = _catalogue.Find(raw);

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
    public void Find_RejectsMalformedInput(string? raw)
    {
        Assert.Null(_catalogue.Find(raw));
    }

    [Fact]
    public void Find_UnknownWellFormedCode_ReturnsNull()
    {
        // Well-formed but not a generic code in the catalogue: no guessing.
        Assert.Null(_catalogue.Find("P9999"));
    }

    [Fact]
    public void Catalogue_HasNoDuplicateCodes_AndEveryEntryIsComplete()
    {
        var codes = _catalogue.All.Select(c => c.Code).ToList();

        Assert.Equal(codes.Count, codes.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(_catalogue.All, entry =>
        {
            Assert.Equal(entry.Code, FaultCodeCatalogue.Normalise(entry.Code));
            Assert.False(string.IsNullOrWhiteSpace(entry.Title));
            Assert.False(string.IsNullOrWhiteSpace(entry.PlainExplanation));
            Assert.NotEmpty(entry.CommonCauses);
            Assert.False(string.IsNullOrWhiteSpace(entry.DriveAdvice));
        });
    }

    [Fact]
    public void Search_FiltersBySystemSeverityAndText()
    {
        var network = _catalogue.Search("network", null, null);
        Assert.NotEmpty(network);
        Assert.All(network, c => Assert.Equal("Network", c.System));

        var critical = _catalogue.Search(null, Severity.Critical, null);
        Assert.NotEmpty(critical);
        Assert.All(critical, c => Assert.Equal(Severity.Critical, c.Severity));

        var misfires = _catalogue.Search(null, null, "misfire");
        Assert.Contains(misfires, c => c.Code == "P0300");
        Assert.Contains(misfires, c => c.Code == "P0301");
    }

    [Fact]
    public void Search_NoFilters_ReturnsWholeCatalogueSortedByCode()
    {
        var all = _catalogue.Search(null, null, null);

        Assert.Equal(_catalogue.All.Count, all.Count);
        Assert.Equal(all.Select(c => c.Code).OrderBy(c => c), all.Select(c => c.Code));
    }

    [Fact]
    public void Systems_CoversAllFourDtcFamilies()
    {
        Assert.Equal(
            new[] { "Body", "Chassis", "Network", "Powertrain" },
            _catalogue.Systems);
    }
}
