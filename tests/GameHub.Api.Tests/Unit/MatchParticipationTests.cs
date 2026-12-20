namespace GameHub.Tests.Unit;

using GameHub.Domain.Entities;
using GameHub.Tests.Infrastructure;
using GameHub.Domain.Enums;

public class MatchParticipationTests
{
    private static readonly FakeInternalGame SeatRules = new();

    [Fact]
    public void AddPlayer_WhenSeatOmitted_FillsFirstGap()
    {
        var room = Match.TryCreateCustom(new Game { MaxPlayers = 3 }, new User { Id = 1 }, SeatRules, requestedSeat: 3)!;
        room.AddPlayer(new User { Id = 2 }, SeatRules, 1);
        Assert.Equal(2, room.AddPlayer(new User { Id = 3 }, SeatRules)!.Seat);
        Assert.True(room.IsFull);
        Assert.Null(room.AddPlayer(new User { Id = 4 }, SeatRules));
    }

    [Fact]
    public void AddPlayer_WhenSeatsAreNotConsecutive_UsesEngineOrderAndRespectsCapacity()
    {
        var rules = new FakeInternalGame { Seats = [5, 3, 1] };
        var game = new Game { MinPlayers = 2, MaxPlayers = 2 };
        var creator = new User { Id = 1 };
        Assert.Null(Match.TryCreateCustom(game, creator, rules, requestedSeat: 2));

        var match = Match.TryCreateCustom(game, creator, rules)!;
        Assert.Equal(5, match.Owner!.Seat);
        var guest = new User { Id = 2 };
        Assert.Null(match.AddPlayer(guest, rules, 2));
        Assert.Null(match.AddPlayer(guest, rules, 5));
        Assert.Equal(3, match.AddPlayer(guest, rules)!.Seat);
        Assert.True(match.CanStart());
        Assert.True(match.IsFull);
        Assert.Null(match.AddPlayer(new User { Id = 3 }, rules, 1));
    }

    [Fact]
    public void Participants_IsReadOnlyAndReflectsChangesToTheMatch()
    {
        var creator = new User { Id = 10 };
        var room = Match.TryCreateCustom(new Game(), creator, SeatRules)!;
        var participants = room.Participants;
        var collection = Assert.IsAssignableFrom<ICollection<Participant>>(participants);
        Assert.Throws<NotSupportedException>(collection.Clear);
        Assert.Null(room.AddPlayer(creator, SeatRules));
        Assert.Null(room.AddPlayer(new User { Id = 20 }, SeatRules, 1));
        Assert.Single(participants);

        var second = room.AddPlayer(new User { Id = 20 }, SeatRules);
        Assert.NotNull(second);
        Assert.Equal(2, participants.Count);
        Assert.Same(room, second.Match);
        room.RemoveParticipant(second);
        Assert.Single(participants);
    }

    [Fact]
    public void RemoveParticipant_WhenOwnerLeaves_TransfersOwnershipAndRotatesCode()
    {
        var room = Match.TryCreateCustom(new Game(), new User { Id = 10 }, SeatRules, requestedSeat: 2)!;
        var invitation = room.JoinCode;
        Assert.True(room.IsOwner(10));
        var successor = room.AddPlayer(new User { Id = 20 }, SeatRules);
        room.RemoveParticipant(room.Owner!);
        Assert.True(room.IsOwner(20));
        Assert.Same(successor, room.Owner);
        Assert.Equal(10, room.CreatorUserId);
        Assert.NotEqual(invitation, room.JoinCode);
        room.RemoveParticipant(successor!);
        Assert.True(room.IsClosed);
        Assert.Null(room.Owner);
        Assert.Null(room.JoinCode);
    }

    [Fact]
    public void CreateCustom_PrivateRoomRequiresPasswordHash()
    {
        Assert.Throws<ArgumentException>(() =>
            Match.TryCreateCustom(new Game(), new User { Id = 1 }, SeatRules, MatchVisibility.Private));
    }
}
