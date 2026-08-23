public class ConfigurationOption
{
    public int Id { get; set; }
    public int ConfigId { get; set; }
    public Configuration Configuration { get; set; }
    public string Name { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string? Description { get; set; }
    public int Order { get; set; }
}