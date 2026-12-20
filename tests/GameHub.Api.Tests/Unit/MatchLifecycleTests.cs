namespace GameHub.Tests.Unit;

using GameHub.Domain.Entities;
using GameHub.Tests.Infrastructure;
using GameHub.Domain.Enums;
using GameHub.Domain.Matches;

public class MatchLifecycleTests
{
    private static readonly FakeInternalGame SeatRules = new();

    private static Match CreateDuel()
    {
        var game = new Game { MinPlayers = 2, MaxPlayers = 2 };
        var match = Match.TryCreateCustom(game, new User { Id = 1 }, SeatRules)!;
        match.AddPlayer(new User { Id = 2 }, SeatRules);
        match.MarkStarted();
        return match;
    }

    [Fact]
    public void MarkStarted_RequiresEnoughPlayersAndInvalidatesInvitation()
    {
        var match = Match.TryCreateCustom(new Game { MinPlayers = 2 }, new User { Id = 1 }, SeatRules)!;
        Assert.Throws<InvalidOperationException>(match.MarkStarted);
        Assert.True(match.IsPending);
        Assert.NotNull(match.JoinCode);
        match.AddPlayer(new User { Id = 2 }, SeatRules);
        match.MarkStarted();

        Assert.True(match.IsStarted);
        Assert.Null(match.JoinCode);
        Assert.Equal(1, match.Revision);
        Assert.Throws<InvalidOperationException>(match.MarkStarted);
        Assert.Throws<InvalidOperationException>(() => match.RemoveParticipant(match.Participants.First()));
        Assert.Null(match.AddPlayer(new User { Id = 3 }, SeatRules));
    }

    [Fact]
    public void ApplyGameChange_WinProtectsResultFromExternalChanges()
    {
        var match = CreateDuel();
        int[] winners = [1];
        match.ApplyGameChange(new MatchResult(MatchEndReason.Win, winners));
        winners[0] = 2;
        match.WinnerSeats[0] = 2;

        Assert.Equal(MatchStatus.Finished, match.Status);
        Assert.NotNull(match.EndedAt);
        Assert.Equal(MatchEndReason.Win, match.EndReason);
        Assert.Equal([1], match.WinnerSeats);
        Assert.Equal(2, match.Revision);
        Assert.Throws<InvalidOperationException>(match.CancelMatch);
    }

    [Fact]
    public void MatchResult_UsesWinnerValuesAndIgnoresLaterInputChanges()
    {
        int[] winners = [1];
        var result = new MatchResult(MatchEndReason.Win, winners);
        winners[0] = 2;
        Assert.Equal(new MatchResult(MatchEndReason.Win, [1]), result);
        Assert.Throws<ArgumentException>(() => new MatchResult(MatchEndReason.Draw, [1]));
    }

    [Fact]
    public void ApplyGameChange_WhenWinningSeatIsMissing_LeavesGameUnchanged()
    {
        var match = CreateDuel();
        var result = new MatchResult(MatchEndReason.Win, [3]);
        Assert.Throws<InvalidOperationException>(() => match.ApplyGameChange(result));
        Assert.True(match.IsStarted);
        Assert.Equal(1, match.Revision);
        Assert.Null(match.EndedAt);
    }

    [Fact]
    public void ApplyGameChange_DrawHasEmptyWinnerSeats()
    {
        var match = CreateDuel();
        match.ApplyGameChange(new MatchResult(MatchEndReason.Draw, []));
        Assert.Equal(MatchEndReason.Draw, match.EndReason);
        Assert.Empty(match.WinnerSeats);
    }

    [Fact]
    public void RecordAbandonment_OnlyMarksTheLeavingPlayer()
    {
        var match = CreateDuel();
        var leavingPlayer = match.Participants.First();
        match.RecordAbandonment(leavingPlayer);

        Assert.True(match.IsStarted);
        Assert.True(leavingPlayer.HasAbandoned);
        Assert.Throws<InvalidOperationException>(() => match.RecordAbandonment(leavingPlayer));
        match.ApplyGameChange(new MatchResult(MatchEndReason.Abandoned, [2]));
        Assert.Equal([2], match.WinnerSeats);
        Assert.Equal(2, match.Participants.Count);
    }

    [Fact]
    public void ApplyGameChange_WhenCanceled_CannotOverwriteClosure()
    {
        var match = CreateDuel();
        match.CancelMatch();
        Assert.Throws<InvalidOperationException>(() => match.ApplyGameChange(new MatchResult(MatchEndReason.Win, [1])));
        Assert.Equal(MatchStatus.Canceled, match.Status);
        Assert.Equal(2, match.Revision);
        Assert.Empty(match.WinnerSeats);
    }
}
