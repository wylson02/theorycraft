using System.Reflection;

namespace Theorycraft.Simulation.Tests;

public class AssemblySmokeTests
{
    [Fact]
    public void Assembly_IsReferencedAndLoadable()
    {
        var assembly = Assembly.Load("Theorycraft.Simulation");

        Assert.Equal("Theorycraft.Simulation", assembly.GetName().Name);
    }
}
