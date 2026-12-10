using System.Reflection;

namespace Theorycraft.Core.Tests;

public class AssemblySmokeTests
{
    [Fact]
    public void Assembly_IsReferencedAndLoadable()
    {
        var assembly = Assembly.Load("Theorycraft.Core");

        Assert.Equal("Theorycraft.Core", assembly.GetName().Name);
    }
}
