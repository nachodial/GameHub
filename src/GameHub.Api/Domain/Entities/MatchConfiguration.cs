namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;

public sealed class MatchConfiguration
{
    private MatchConfiguration() { }

    internal MatchConfiguration(Match match, GameConfiguration setting, string value)
    {
        var definition = setting.Configuration;
        Match = match;
        MatchId = match.Id;
        GameConfigurationId = setting.Id;
        ConfigId = setting.ConfigId;
        Name = definition.Name;
        DisplayName = definition.DisplayName;
        DataType = definition.DataType;
        Order = definition.Order;
        Value = value;

        if (DataType == ConfigurationDataType.Select)
        {
            var option = definition.Options.Single(item => item.Id.ToString() == value);
            OptionName = option.Name;
            OptionDisplayName = option.DisplayName;
        }
    }

    public int Id { get; private set; }
    public int MatchId { get; private set; }
    public Match Match { get; private set; } = null!;

    // Identificadores de origen. La partida sobrevive a la desvinculación del catálogo.
    public int GameConfigurationId { get; private set; }
    public int ConfigId { get; private set; }
    public string Name { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public ConfigurationDataType DataType { get; private set; }
    public int Order { get; private set; }
    public string Value { get; private set; } = "";
    public string? OptionName { get; private set; }
    public string? OptionDisplayName { get; private set; }
}
