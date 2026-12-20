namespace GameHub.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

public class TestDbIsolationTests
{
    [Fact]
    public async Task DisposeAsync_WhenAnotherDatabaseIsOpen_KeepsItsConnectionAlive()
    {
        await using var remainingDatabase = await TestDb.CreateAsync();
        await using var context = remainingDatabase.NewContext();
        await context.Database.OpenConnectionAsync(TestContext.Current.CancellationToken);

        var temporaryDatabase = await TestDb.CreateAsync();
        await temporaryDatabase.DisposeAsync();

        Assert.Empty(await context.Matches.ToListAsync(TestContext.Current.CancellationToken));
    }
}
