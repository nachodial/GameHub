namespace GameHub.Tests.Infrastructure;

using GameHub.Infrastructure.Data;
using GameHub.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

public sealed class TestDb : IAsyncDisposable
{
    private readonly string _server = TestDatabase.Server;
    private readonly string _databaseName = $"gamehub_tests_{Guid.NewGuid():N}";
    private readonly NpgsqlDataSource _dataSource;

    private TestDb()
    {
        var connection = new NpgsqlConnectionStringBuilder(_server) { Database = _databaseName };
        _dataSource = DatabaseExtensions.CreateDataSource(connection.ConnectionString);
    }

    public static async Task<TestDb> CreateAsync()
    {
        var database = new TestDb();
        await database.ExecuteAdminAsync($"CREATE DATABASE \"{database._databaseName}\"");
        try
        {
            await using var context = database.NewContext();
            await context.Database.MigrateAsync();
            return database;
        }
        catch
        {
            await database.DisposeAsync();
            throw;
        }
    }

    public string ConnectionString => new NpgsqlConnectionStringBuilder(_server) { Database = _databaseName }.ConnectionString;

    public AppDbContext NewContext() => new(
        new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_dataSource).Options);

    public async ValueTask DisposeAsync()
    {
        await _dataSource.DisposeAsync();
        await ExecuteAdminAsync($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)");
    }

    private async Task ExecuteAdminAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_server);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int> ExecuteAsync(string sql)
    {
        await using var command = _dataSource.CreateCommand(sql);
        return await command.ExecuteNonQueryAsync();
    }
}
