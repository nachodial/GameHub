namespace GameHub.Tests.Infrastructure;

using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

/// <summary>
/// Base de datos PostgreSQL efímera por test: crea la base, aplica migraciones y
/// permite abrir `AppDbContext` frescos (para detectar mutaciones en sitio real).
/// </summary>
public sealed class TestDb : IAsyncDisposable
{
    private readonly string _serverConnectionString = TestDatabase.Server;
    private NpgsqlDataSource? _dataSource;
    private const string Server = "Host=localhost;Port=5432;Username=postgres;Password=postgres";

    public string ConnectionString { get; private init; } = "";

    private TestDb(string connectionString) => ConnectionString = connectionString;

    public static async Task<TestDb> CreateAsync()
    {
        var databaseName = $"gamehub_tests_{Guid.NewGuid():N}";

        await using var connection = new NpgsqlConnection(Server);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE \"{databaseName}\"";
        await command.ExecuteNonQueryAsync();

        var testDb = new TestDb(
            new NpgsqlConnectionStringBuilder(Server) { Database = databaseName }.ConnectionString);
        await testDb.MigrateAsync();
        return testDb;
    }

    private async Task MigrateAsync()
    {
        await using var context = NewContext();
        await context.Database.MigrateAsync();
    }

    /// <summary>
    /// Data source de la base de pruebas: con `EnableDynamicJson` para poder escribir
    /// la BoardState jsonb del tablero (igual que en producción).
    /// </summary>
    private NpgsqlDataSource GetDataSource()
    {
        _dataSource ??= new NpgsqlDataSourceBuilder(ConnectionString)
            .EnableDynamicJson()
            .Build();
        return _dataSource;
    }

    /// <summary>Contexto nuevo: materializa entidades desde la BD (tracking desde cero).</summary>
    public AppDbContext NewContext() => new(
        new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(GetDataSource())
            .Options);

    public async ValueTask DisposeAsync()
    {
        // Cerrar conexiones activas antes de dropear la base.
        try
        {
            NpgsqlConnection.ClearAllPools();
            if (_dataSource is not null) await _dataSource.DisposeAsync();
            _dataSource = null;

            await using var connection = new NpgsqlConnection(Server);
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT pg_terminate_backend(pid) FROM pg_stat_activity WHERE datname = current_database() AND pid <> pg_backend_pid()";
            await command.ExecuteNonQueryAsync();
        }
        catch { /* la base puede ya no existir */ }

        // Best-effort: si queda bloqueada la dejamos para limpieza manual.
        try
        {
            await using var admin = new NpgsqlConnection(_serverConnectionString);
            await admin.OpenAsync();
            await using var drop = admin.CreateCommand();
            drop.CommandText = $"DROP DATABASE IF EXISTS \"{new NpgsqlConnectionStringBuilder(ConnectionString).Database}\"";
            await drop.ExecuteNonQueryAsync();
        }
        catch { }
    }

    /// <summary>Ejecuta SQL de apoyo (para simular escritores concurrentes en tests).</summary>
    public async Task<int> ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        return await command.ExecuteNonQueryAsync();
    }
}
