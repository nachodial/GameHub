namespace GameHub.Tests.Integration;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using GameHub.Domain.Matches;
using GameHub.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

public class ParticipantAbandonmentMigrationTests
{
    [Fact]
    public async Task MigrateAsync_WhenDuelEndedByAbandonment_PreservesLeavingPlayerAndTime()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await using var database = await TestDb.CreateAsync();
        await using var context = database.NewContext();
        var creator = new User { Nickname = "leaver" };
        var opponent = new User { Nickname = "winner" };
        context.HubUsers.AddRange(creator, opponent);
        await context.SaveChangesAsync(cancellationToken);

        var match = Match.TryCreateCustom(new Game(), creator, new FakeInternalGame())!;
        match.AddPlayer(opponent, new FakeInternalGame());
        context.Matches.Add(match);
        await context.SaveChangesAsync(cancellationToken);
        match.LinkInitialOwner();
        match.MarkStarted();
        match.RecordAbandonment(match.Owner!);
        match.ApplyGameChange(new MatchResult(MatchEndReason.Abandoned, [2]));
        await context.SaveChangesAsync(cancellationToken);
        var endedAt = await context.Matches.Select(item => item.EndedAt).SingleAsync(cancellationToken);

        await context.Database.MigrateAsync("MatchOwnershipAndStart", cancellationToken);
        var historicalId = await context.Database.SqlQueryRaw<int>("""SELECT "AbandonedByUserId" AS "Value" FROM "Matches" """)
            .SingleAsync(cancellationToken);
        Assert.Equal(creator.Id, historicalId);

        await context.Database.MigrateAsync("ParticipantAbandonment", cancellationToken);
        await using var verification = database.NewContext();
        var players = await verification.Participants.OrderBy(player => player.Seat).ToListAsync(cancellationToken);
        Assert.Equal(endedAt, players[0].AbandonedAt);
        Assert.Null(players[1].AbandonedAt);
    }
}
