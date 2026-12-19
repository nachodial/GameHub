namespace GameHub.Tests.Infrastructure;

using Npgsql;

/// <summary>
/// Crea bases de datos PostgreSQL efímeras para pruebas. Requiere el postgres de
/// docker-compose levantado (`docker compose up postgres -d`).
/// </summary>
public static class TestDatabase
{
    public static string Server
    {
        get
        {
            var password = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD");
            if (string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("Configurá POSTGRES_PASSWORD para las pruebas de PostgreSQL local.");

            return new NpgsqlConnectionStringBuilder
            {
                Host = "localhost", Port = 5432, Username = "postgres", Password = password
            }.ConnectionString;
        }
    }

    public static async Task<string> CreateAsync()
    {
        var name = $"gamehub_tests_{Guid.NewGuid():N}";

        await using var connection = new NpgsqlConnection(Server);
        await connection.OpenAsync();

        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE \"{name}\"";
        await command.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(Server) { Database = name }.ConnectionString;
    }
}
