using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Theorycraft.Data;

/// <summary>Used by the dotnet-ef tool (migrations, database update).</summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<TheorycraftDbContext>
{
    public TheorycraftDbContext CreateDbContext(string[] args)
    {
        DotEnv.LoadIfPresent();

        var options = new DbContextOptionsBuilder<TheorycraftDbContext>()
            .UseNpgsql(PostgresConnection.FromEnvironment())
            .Options;

        return new TheorycraftDbContext(options);
    }
}
