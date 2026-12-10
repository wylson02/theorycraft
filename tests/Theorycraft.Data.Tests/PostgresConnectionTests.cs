using Npgsql;

namespace Theorycraft.Data.Tests;

public class PostgresConnectionTests
{
    private static Func<string, string?> Variables(Dictionary<string, string> values) =>
        name => values.GetValueOrDefault(name);

    private static readonly Dictionary<string, string> RequiredOnly = new()
    {
        ["POSTGRES_USER"] = "tc_user",
        ["POSTGRES_PASSWORD"] = "s3cret",
        ["POSTGRES_DB"] = "tc_db",
    };

    [Fact]
    public void FromEnvironment_UsesAllVariables()
    {
        var values = new Dictionary<string, string>(RequiredOnly)
        {
            ["POSTGRES_HOST"] = "db.internal",
            ["POSTGRES_PORT"] = "6543",
        };

        var builder = new NpgsqlConnectionStringBuilder(PostgresConnection.FromEnvironment(Variables(values)));

        Assert.Equal("db.internal", builder.Host);
        Assert.Equal(6543, builder.Port);
        Assert.Equal("tc_user", builder.Username);
        Assert.Equal("s3cret", builder.Password);
        Assert.Equal("tc_db", builder.Database);
    }

    [Fact]
    public void FromEnvironment_DefaultsHostAndPort()
    {
        var builder = new NpgsqlConnectionStringBuilder(PostgresConnection.FromEnvironment(Variables(RequiredOnly)));

        Assert.Equal("localhost", builder.Host);
        Assert.Equal(5432, builder.Port);
    }

    [Theory]
    [InlineData("POSTGRES_USER")]
    [InlineData("POSTGRES_PASSWORD")]
    [InlineData("POSTGRES_DB")]
    public void FromEnvironment_MissingRequiredVariable_Throws(string missing)
    {
        var values = new Dictionary<string, string>(RequiredOnly);
        values.Remove(missing);

        var ex = Assert.Throws<InvalidOperationException>(() => PostgresConnection.FromEnvironment(Variables(values)));
        Assert.Contains(missing, ex.Message);
    }
}
