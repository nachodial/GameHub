namespace GameHub.Tests.Unit;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

public class MatchParticipationTests
{
    [Fact]
    public void AddPlayer_WhenSeatOmitted_FillsFirstGap()
    {
        var room = Match.CreateCustom(new Game { MaxPlayers = 3 }, new User { Id = 1 }, requestedSeat: 3);
        room.AddPlayer(new User { Id = 2 }, 1);
        Assert.Equal(2, room.AddPlayer(new User { Id = 3 })!.Seat);
        Assert.True(room.IsFull);
        Assert.Null(room.AddPlayer(new User { Id = 4 }));
    }

    [Fact]
    public void Participants_IsReadOnlyAndReflectsChangesToTheMatch()
    {
        var creator = new User { Id = 10 };
        var room = Match.CreateCustom(new Game(), creator);
        var participants = room.Participants;
        var collection = Assert.IsAssignableFrom<ICollection<Participant>>(participants);
        Assert.Throws<NotSupportedException>(collection.Clear);
        Assert.Null(room.AddPlayer(creator));
        Assert.Null(room.AddPlayer(new User { Id = 20 }, 1));
        Assert.Single(participants);

        var second = room.AddPlayer(new User { Id = 20 });
        Assert.NotNull(second);
        Assert.Equal(2, participants.Count);
        Assert.Same(room, second.Match);
        room.RemoveParticipant(second);
        Assert.Single(participants);
    }

    [Fact]
    public void RemoveParticipant_WhenOwnerLeaves_TransfersOwnershipAndRotatesCode()
    {
        var room = Match.CreateCustom(new Game(), new User { Id = 10 }, requestedSeat: 2);
        var invitation = room.JoinCode;
        Assert.True(room.IsOwner(10));
        var successor = room.AddPlayer(new User { Id = 20 });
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
            Match.CreateCustom(new Game(), new User { Id = 1 }, MatchVisibility.Private));
    }
}
