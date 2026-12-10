using System.Reflection;

namespace Theorycraft.Ingestion.Tests;

public class AssemblySmokeTests
{
    [Fact]
    public void Assembly_IsReferencedAndLoadable()
    {
        var assembly = Assembly.Load("Theorycraft.Ingestion");

        Assert.Equal("Theorycraft.Ingestion", assembly.GetName().Name);
    }
}
