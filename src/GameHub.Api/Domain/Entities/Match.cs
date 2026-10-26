namespace GameHub.Domain.Entities;

using System.ComponentModel.DataAnnotations.Schema;
using GameHub.Domain.Enums;

public class Match
{
    public int Id { get; set; }
    public int GameId { get; set; }
    public Game Game { get; set; } = default!;
    public int? OwnerId { get; set; }
    public Participant? Owner { get; set; }
    [NotMapped] public bool IsCustomMatch => OwnerId is not null; //es custom solo cuando fue creada por un usuario (owner)
    public ICollection<Participant> Participants { get; set; } = [];
    public MatchStatus Status { get; set; }
    public MatchVisibility Visibility { get; set; }
    public string? JoinCode { get; set; } //solo necesario si visibility es private o friendsOnly. Permite acceder a la partida directamente
    public string? PasswordHash { get; set; }//solo necesario si visibility es private
    public ICollection<MatchConfiguration> Configurations = [];
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; set; }

    /// <summary>
    /// Token de concurrencia y versión del estado expuesta por SignalR. Cada cambio de estado emitible la incrementa en 1.
    /// </summary>
    public int Revision { get; set; }

    /// <summary>Solo con <see cref="MatchStatus.Finished"/>: por qué terminó.</summary>
    public MatchEndReason? EndReason { get; set; }

    /// <summary>
    /// Asientos ganadores (vacío en empate, abandono unilateral o timeout sin definición).
    /// </summary>
    public int[] WinnerSeats { get; set; } = [];
}