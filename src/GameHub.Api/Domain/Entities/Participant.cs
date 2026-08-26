namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;

public class Participant
{
    public int Id { get; set; }
    public int MatchId { get; set; }
    public Match Match { get; set; } = default!;
    public int UserId { get; set; }
    public User User { get; set; } = default!;
    public int? Seat { get; set; } //Seat es unicamente para jugadores, no tiene sentido que un espectador ocupe un asiento
    public ParticipantType Type { get; set; }
}