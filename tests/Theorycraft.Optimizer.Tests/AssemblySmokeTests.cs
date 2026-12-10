using System.Reflection;

namespace Theorycraft.Optimizer.Tests;

public class AssemblySmokeTests
{
    [Fact]
    public void Assembly_IsReferencedAndLoadable()
    {
        var assembly = Assembly.Load("Theorycraft.Optimizer");

        Assert.Equal("Theorycraft.Optimizer", assembly.GetName().Name);
    }
}
