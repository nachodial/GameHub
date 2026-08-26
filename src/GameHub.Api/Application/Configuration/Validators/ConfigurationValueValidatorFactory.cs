namespace GameHub.Application.Configuration.Validators;

using GameHub.Domain.Enums;

public class ConfigurationValueValidatorFactory
{
    private readonly Dictionary<ConfigurationDataType, IConfigurationValueValidator> _validators;

    public ConfigurationValueValidatorFactory(IEnumerable<IConfigurationValueValidator> validators)
        => _validators = validators.ToDictionary(v => v.DataType);

    public IConfigurationValueValidator Get(ConfigurationDataType type) =>
        _validators.TryGetValue(type, out var validator)
            ? validator
            : throw new NotSupportedException($"No hay validador registrado para {type}.");
}
