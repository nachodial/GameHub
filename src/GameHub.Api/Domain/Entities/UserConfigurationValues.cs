namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;

public class UserConfigurationValues
{
    public int Id { get; set; }
    public int ConfigId { get; set; }
    public Configuration Configuration { get; set; } = default!;
    public int UserId { get; set; }
    public User User { get; set; } = default!;
    public string Value { get; set; } = ""; //segun el tipo de la opción puede ser un texto, una cantidad, un bool, o un id de la ConfigurationOption
}
