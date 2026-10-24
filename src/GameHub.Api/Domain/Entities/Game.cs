namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;

public class Game
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Slug { get; set; } = "";
    public string Description { get; set; } = "";
    // TODO: agregar ImageUrl opcional para que el catálogo no dependa de íconos por módulo.
    public string Instructions { get; set; } = "";
    public int MinPlayers { get; set; } = 1;
    public int? MaxPlayers { get; set; } // null = sin máximo; la partida se inicia manualmente
    public TimeSpan? MaxDuration { get; set; }
    public int Version { get; set; } = 0; //varias versiones de un juego se relacionan mediante  el nombre
    public string GameModule { get; set; } = "";
    public GameHostingMode HostingMode { get; set; } // InProcess | ExternalService
    public string? ExternalEndpoint { get; set; } // solo si HostingMode = ExternalService
    public ICollection<GameConfiguration> Configurations { get; set; } = [];
    public ICollection<Match> Matches { get; set; } = [];
    public bool Hidden { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
