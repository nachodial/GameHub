namespace GameHub.Domain.Entities;

public sealed class MatchConfiguration
{
    private MatchConfiguration() { }

    internal MatchConfiguration(Match match, GameConfiguration setting, string value)
    {
        Match = match;
        MatchId = match.Id;
        GameConfiguration = setting;
        GameConfigurationId = setting.Id;
        Value = value;
    }

    public int Id { get; private set; }
    public int GameConfigurationId { get; private set; }
    public GameConfiguration GameConfiguration { get; private set; } = null!;
    public int MatchId { get; private set; }
    public Match Match { get; private set; } = null!;
    public string Value { get; private set; } = "";
}
