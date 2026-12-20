namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;

public sealed class Participant
{
    private Participant() { }

    internal Participant(Match match, User user, int seat)
    {
        Match = match;
        MatchId = match.Id;
        User = user;
        UserId = user.Id;
        Seat = seat;
        Type = ParticipantType.Player;
    }

    public int Id { get; private set; }
    public int MatchId { get; private set; }
    public Match Match { get; private set; } = null!;
    public int UserId { get; private set; }
    public User User { get; private set; } = null!;
    public int? Seat { get; private set; }
    public ParticipantType Type { get; private set; }
    public DateTime? AbandonedAt { get; private set; }
    public bool IsPlayer => Type == ParticipantType.Player;
    public bool HasAbandoned => AbandonedAt.HasValue;

    internal void MarkAbandoned()
    {
        if (!IsPlayer || HasAbandoned)
            throw new InvalidOperationException("Solo puede abandonar un jugador activo.");

        AbandonedAt = DateTime.UtcNow;
    }
}
