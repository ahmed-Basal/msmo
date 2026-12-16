using Msmo.Shared.Persistence;
using Xunit;

namespace Msmo.UnitTests;

public sealed class ConnectionStringTests
{
    [Fact]
    public void NormalizeNpgsqlConnectionString_ConvertsPostgresUri()
    {
        const string uri = "postgresql://postgres:secret%40123@roundhouse.proxy.rlwy.net:12345/railway";
        var normalized = DbContextExtensions.NormalizeNpgsqlConnectionString(uri);

        var parsed = new Npgsql.NpgsqlConnectionStringBuilder(normalized);
        Assert.Equal("roundhouse.proxy.rlwy.net", parsed.Host);
        Assert.Equal(12345, parsed.Port);
        Assert.Equal("railway", parsed.Database);
        Assert.Equal("postgres", parsed.Username);
        Assert.Equal("secret@123", parsed.Password);
    }

    [Fact]
    public void NormalizeNpgsqlConnectionString_PassesThroughKeyValueFormat()
    {
        const string kv = "Host=localhost;Port=5432;Database=msmo;Username=msmo;Password=dev";
        Assert.Equal(kv, DbContextExtensions.NormalizeNpgsqlConnectionString(kv));
    }
}
