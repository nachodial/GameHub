namespace GameHub.Domain.Entities;

public class ConfigurationValidation
{
    // Sin Id, sin ConfigId — EF los maneja como shadow properties
    public int? Min { get; set; }
    public int? Max { get; set; }
    public int? Step { get; set; }
    public string? Regex { get; set; }
    public int? MinLength { get; set; }
    public int? MaxLength { get; set; }
}