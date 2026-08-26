namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;

public class Configuration
{
    public int Id { get; set; }
    public ConfigurationScope Scope { get; set; }
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? Description { get; set; }
    public bool Required { get; set; } = false;
    public int Order { get; set; }
    public string? DefaultValue { get; set; }
    public ConfigurationDataType DataType { get; set; }

    public ConfigurationValidation? Validation { get; set; } // nullable = opcional
    public ICollection<ConfigurationOption> Options { get; set; } = [];
}