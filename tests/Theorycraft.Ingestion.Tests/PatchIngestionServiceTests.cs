using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Theorycraft.Data;
using Theorycraft.Data.Entities;
using Microsoft.Extensions.Options;
using Theorycraft.Ingestion.CommunityDragon;
using Theorycraft.Ingestion.DataDragon;
using Theorycraft.Ingestion.Tests.Fakes;

namespace Theorycraft.Ingestion.Tests;

public sealed class PatchIngestionServiceTests : IDisposable
{
    private const string VersionsPath = "/api/versions.json";
    private const string ChampionsPath = "/cdn/15.24.1/data/en_US/championFull.json";
    private const string ItemsPath = "/cdn/15.24.1/data/en_US/item.json";
    private const string ChampionsJson = """{"type":"champion","data":{"Ahri":{},"Garen":{}}}""";
    private const string ItemsJson = """{"type":"item","data":{"1001":{}}}""";

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeHttpMessageHandler _handler = new FakeHttpMessageHandler()
        .Respond(VersionsPath, """["15.24.1", "15.23.1"]""")
        .Respond(ChampionsPath, ChampionsJson)
        .Respond(ItemsPath, ItemsJson);

    private readonly TheorycraftDbContext _db = new(
        new DbContextOptionsBuilder<TheorycraftDbContext>()
            .UseInMemoryDatabase($"ingestion-{Guid.NewGuid()}")
            .Options);

    private PatchIngestionService CreateService() => new(
        _db,
        new DataDragonClient(_handler.CreateClient()),
        new CommunityDragonClient(_handler.CreateClient()),
        Options.Create(new IngestionOptions()),
        new FixedTimeProvider(Now),
        NullLogger<PatchIngestionService>.Instance);

    [Fact]
    public async Task VersionAlreadyInDatabase_DownloadsNothingAndStoresNothing()
    {
        _db.Patches.Add(new Patch { Version = "15.24.1", IngestedAt = Now.AddDays(-1) });
        await _db.SaveChangesAsync();

        var result = await CreateService().IngestLatestAsync();

        Assert.Equal(new PatchIngestionResult("15.24.1", PatchIngestionOutcome.AlreadyIngested), result);
        Assert.Equal([VersionsPath], _handler.RequestedPaths);
        Assert.Equal(1, await _db.Patches.CountAsync());
        Assert.Equal(0, await _db.PatchFiles.CountAsync());
    }

    [Fact]
    public async Task NewVersion_StoresPatchWithChampionsAndItems()
    {
        var result = await CreateService().IngestLatestAsync();

        Assert.Equal(new PatchIngestionResult("15.24.1", PatchIngestionOutcome.Ingested), result);
        Assert.Equal([VersionsPath, ChampionsPath, ItemsPath], _handler.RequestedPaths);

        var patch = await _db.Patches.Include(p => p.Files).SingleAsync();
        Assert.Equal("15.24.1", patch.Version);
        Assert.Equal(Now, patch.IngestedAt);
        Assert.Equal(2, patch.Files.Count);
        Assert.Equal(ChampionsJson, patch.Files.Single(f => f.Kind == PatchFileKind.Champions).Content);
        Assert.Equal(ItemsJson, patch.Files.Single(f => f.Kind == PatchFileKind.Items).Content);
    }

    [Fact]
    public async Task OlderVersionInDatabase_IngestsLatest()
    {
        _db.Patches.Add(new Patch { Version = "15.23.1", IngestedAt = Now.AddDays(-14) });
        await _db.SaveChangesAsync();

        var result = await CreateService().IngestLatestAsync();

        Assert.Equal(PatchIngestionOutcome.Ingested, result.Outcome);
        Assert.Equal(2, await _db.Patches.CountAsync());
    }

    [Fact]
    public async Task DownloadFailure_StoresNothing()
    {
        _handler.Respond(ItemsPath, "boom", System.Net.HttpStatusCode.ServiceUnavailable);

        await Assert.ThrowsAsync<HttpRequestException>(() => CreateService().IngestLatestAsync());

        Assert.Equal(0, await _db.Patches.CountAsync());
    }

    public void Dispose() => _db.Dispose();

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
