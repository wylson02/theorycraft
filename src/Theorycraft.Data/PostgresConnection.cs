using System.Globalization;
using Npgsql;

namespace Theorycraft.Data;

/// <summary>
/// Builds the PostgreSQL connection string from the POSTGRES_* environment
/// variables (the same ones docker-compose reads from .env).
/// </summary>
public static class PostgresConnection
{
    public const string DefaultHost = "localhost";
    public const int DefaultPort = 5432;

    public static string FromEnvironment(Func<string, string?>? getVariable = null)
    {
        getVariable ??= Environment.GetEnvironmentVariable;

        var portValue = getVariable("POSTGRES_PORT");
        var port = string.IsNullOrWhiteSpace(portValue)
            ? DefaultPort
            : int.Parse(portValue, CultureInfo.InvariantCulture);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = Optional(getVariable, "POSTGRES_HOST") ?? DefaultHost,
            Port = port,
            Username = Required(getVariable, "POSTGRES_USER"),
            Password = Required(getVariable, "POSTGRES_PASSWORD"),
            Database = Required(getVariable, "POSTGRES_DB"),
        };

        return builder.ConnectionString;
    }

    private static string? Optional(Func<string, string?> getVariable, string name)
    {
        var value = getVariable(name);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static string Required(Func<string, string?> getVariable, string name) =>
        Optional(getVariable, name)
        ?? throw new InvalidOperationException(
            $"Environment variable '{name}' is not set. Copy .env.example to .env or set it in the environment.");
}
