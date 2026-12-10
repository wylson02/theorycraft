using System.Reflection;

namespace Theorycraft.Api.Tests;

public class AssemblySmokeTests
{
    [Fact]
    public void Assembly_IsReferencedAndLoadable()
    {
        var assembly = Assembly.Load("Theorycraft.Api");

        Assert.Equal("Theorycraft.Api", assembly.GetName().Name);
    }
}
