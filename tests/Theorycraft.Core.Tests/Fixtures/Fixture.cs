namespace Theorycraft.Core.Tests.Fixtures;

/// <summary>Reads test data files copied next to the test assembly.</summary>
internal static class Fixture
{
    public static string Read(params string[] relativePath) =>
        File.ReadAllText(Path.Combine([AppContext.BaseDirectory, "Fixtures", .. relativePath]));
}
