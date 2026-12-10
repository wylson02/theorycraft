namespace Theorycraft.Data;

/// <summary>Loads a local .env file (searching parent directories) for development.</summary>
public static class DotEnv
{
    /// <summary>
    /// Loads the nearest .env file, if any. Variables already set in the
    /// environment always win (no clobbering).
    /// </summary>
    public static void LoadIfPresent() => DotNetEnv.Env.TraversePath().NoClobber().Load();
}
