namespace GameHub.Domain.Entities;

public class GameConfiguration
{
    public int Id { get; set; }
    public int ConfigId { get; set; }
    public Configuration Configuration { get; set; } = default!;
    public int GameId { get; set; }
    public Game Game { get; set; } = default!;
    public ICollection<MatchConfiguration> MatchConfigurations { get; set; } = [];
}
