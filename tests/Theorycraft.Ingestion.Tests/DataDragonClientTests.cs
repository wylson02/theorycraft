using System.Net;
using System.Text.Json;
using Theorycraft.Ingestion.DataDragon;
using Theorycraft.Ingestion.Tests.Fakes;

namespace Theorycraft.Ingestion.Tests;

public class DataDragonClientTests
{
    private readonly FakeHttpMessageHandler _handler = new();

    private DataDragonClient CreateClient() => new(_handler.CreateClient());

    [Fact]
    public async Task GetLatestVersion_ReturnsFirstEntry()
    {
        _handler.Respond("/api/versions.json", """["15.24.1", "15.23.1", "15.22.1"]""");

        var version = await CreateClient().GetLatestVersionAsync();

        Assert.Equal("15.24.1", version);
        Assert.Equal(["/api/versions.json"], _handler.RequestedPaths);
    }

    [Fact]
    public async Task GetLatestVersion_EmptyList_Throws()
    {
        _handler.Respond("/api/versions.json", "[]");

        await Assert.ThrowsAsync<InvalidOperationException>(() => CreateClient().GetLatestVersionAsync());
    }

    [Fact]
    public async Task GetLatestVersion_HttpError_Throws()
    {
        _handler.Respond("/api/versions.json", "oops", HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<HttpRequestException>(() => CreateClient().GetLatestVersionAsync());
    }

    [Fact]
    public async Task GetChampionsJson_RequestsChampionFullAndReturnsRawJson()
    {
        const string json = """{"type":"champion","data":{"Ahri":{"id":"Ahri"}}}""";
        _handler.Respond("/cdn/15.24.1/data/en_US/championFull.json", json);

        var content = await CreateClient().GetChampionsJsonAsync("15.24.1");

        Assert.Equal(json, content);
        Assert.Equal(["/cdn/15.24.1/data/en_US/championFull.json"], _handler.RequestedPaths);
    }

    [Fact]
    public async Task GetItemsJson_RequestsItemJsonAndReturnsRawJson()
    {
        const string json = """{"type":"item","data":{"1001":{"name":"Boots"}}}""";
        _handler.Respond("/cdn/15.24.1/data/en_US/item.json", json);

        var content = await CreateClient().GetItemsJsonAsync("15.24.1");

        Assert.Equal(json, content);
        Assert.Equal(["/cdn/15.24.1/data/en_US/item.json"], _handler.RequestedPaths);
    }

    [Fact]
    public async Task GetItemsJson_NotFound_Throws()
    {
        await Assert.ThrowsAsync<HttpRequestException>(() => CreateClient().GetItemsJsonAsync("15.24.1"));
    }

    [Fact]
    public async Task GetChampionsJson_MalformedJson_Throws()
    {
        _handler.Respond("/cdn/15.24.1/data/en_US/championFull.json", "{ not json");

        await Assert.ThrowsAnyAsync<JsonException>(() => CreateClient().GetChampionsJsonAsync("15.24.1"));
    }
}
