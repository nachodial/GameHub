namespace GameHub.Domain.Entities;

public class MatchConfiguration
{
    public int Id { get; set; }
    public int GameConfigurationId { get; set; }
    public GameConfiguration GameConfiguration { get; set; } = default!;
    public int MatchId { get; set; }
    public Match Match { get; set; } = default!;
    public string Value { get; set; } = ""; //segun el tipo de la opción puede ser un texto, una cantidad, un bool, o un id de la ConfigurationOption
}
