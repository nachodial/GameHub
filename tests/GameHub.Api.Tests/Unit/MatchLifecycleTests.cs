using GameHub.Application.GameEngines;
using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime.DTOs;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

namespace GameHub.Tests.Unit;

public class MatchLifecycleTests
{
    private static Participant Player(int seat) => new() { Type = ParticipantType.Player, Seat = seat };

    [Fact]
    public void ApplyResult_SetsFinishedStateWithReasonAndWinners()
    {
        var match = new Match { Status = MatchStatus.Started };
        var result = new MatchResult(MatchEndReason.Win, [1]);

        MatchLifecycle.ApplyResult(match, result);

        Assert.Equal(MatchStatus.Finished, match.Status);
        Assert.NotNull(match.EndedAt);
        Assert.Equal(MatchEndReason.Win, match.EndReason);
        Assert.Equal([1], match.WinnerSeats);
    }

    [Fact]
    public void ApplyResult_DrawHasEmptyWinnerSeats()
    {
        var match = new Match { Status = MatchStatus.Started };

        MatchLifecycle.ApplyResult(match, new MatchResult(MatchEndReason.Draw, []));

        Assert.Equal(MatchEndReason.Draw, match.EndReason);
        Assert.Equal([], match.WinnerSeats);
    }

    [Fact]
    public void ApplyResult_AbandonedKeepsParticipantsUnchanged()
    {
        var match = new Match { Status = MatchStatus.Started, Participants = [Player(1), Player(2)] };

        MatchLifecycle.ApplyResult(match, new MatchResult(MatchEndReason.Abandoned, [2]));

        Assert.Equal([2], match.WinnerSeats);
        Assert.Equal(2, match.Participants.Count); // el que abandonó no se borra
    }
}
