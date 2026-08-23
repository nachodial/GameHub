using Api.Enums;

public interface IConfigurationValueValidator
{
    ConfigurationDataType DataType { get; }

    // Recibe la Configuration completa (no solo las reglas) porque el
    // validador de tipo Select necesita las Options, no solo Min/Max.
    bool IsValid(Configuration configuration, string rawValue, out string? error);
}