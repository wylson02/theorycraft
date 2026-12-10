using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Theorycraft.Data.Entities;

namespace Theorycraft.Data.Tests;

/// <summary>Checks the EF Core model (no database connection is opened).</summary>
public class TheorycraftDbContextModelTests
{
    private static IModel CreateDesignTimeModel()
    {
        var options = new DbContextOptionsBuilder<TheorycraftDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .Options;

        using var context = new TheorycraftDbContext(options);
        return context.GetService<IDesignTimeModel>().Model;
    }

    [Fact]
    public void Patch_Version_HasUniqueIndex()
    {
        var patch = CreateDesignTimeModel().FindEntityType(typeof(Patch))!;

        var index = Assert.Single(patch.GetIndexes(), i => i.Properties.Single().Name == nameof(Patch.Version));
        Assert.True(index.IsUnique);
    }

    [Fact]
    public void PatchFile_Content_IsStoredAsJsonb()
    {
        var content = CreateDesignTimeModel().FindEntityType(typeof(PatchFile))!.FindProperty(nameof(PatchFile.Content))!;

        Assert.Equal("jsonb", content.GetColumnType());
        Assert.False(content.IsNullable);
    }

    [Fact]
    public void PatchFile_Kind_IsStoredAsText()
    {
        var kind = CreateDesignTimeModel().FindEntityType(typeof(PatchFile))!.FindProperty(nameof(PatchFile.Kind))!;

        Assert.Equal(typeof(string), kind.GetProviderClrType());
    }

    [Fact]
    public void PatchFile_PatchIdAndKind_IsUnique()
    {
        var file = CreateDesignTimeModel().FindEntityType(typeof(PatchFile))!;

        var index = Assert.Single(file.GetIndexes(), i => i.Properties.Count == 2);
        Assert.True(index.IsUnique);
        Assert.Equal(
            [nameof(PatchFile.PatchId), nameof(PatchFile.Kind)],
            index.Properties.Select(p => p.Name));
    }

    [Fact]
    public void PatchFile_IsDeletedWithItsPatch()
    {
        var file = CreateDesignTimeModel().FindEntityType(typeof(PatchFile))!;

        var foreignKey = Assert.Single(file.GetForeignKeys());
        Assert.Equal(typeof(Patch), foreignKey.PrincipalEntityType.ClrType);
        Assert.Equal(DeleteBehavior.Cascade, foreignKey.DeleteBehavior);
    }
}
