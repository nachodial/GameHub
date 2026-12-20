namespace GameHub.Tests.Infrastructure;

using Microsoft.Extensions.Configuration;
using Npgsql;

public static class TestDatabase
{
    public static string Server
    {
        get
        {
            var password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD");
            if (!string.IsNullOrWhiteSpace(password))
            {
                return new NpgsqlConnectionStringBuilder
                {
                    Host = "localhost", Database = "postgres", Username = "postgres", Password = password
                }.ConnectionString;
            }

            var configuration = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.Development.json")
                .Build();
            var connection = new NpgsqlConnectionStringBuilder(configuration.GetConnectionString("Postgres"));
            if (connection.Host is not ("localhost" or "127.0.0.1" or "::1"))
                throw new InvalidOperationException("Las pruebas requieren PostgreSQL local.");

            connection.Database = "postgres";
            return connection.ConnectionString;
        }
    }
}
