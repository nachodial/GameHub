namespace GameHub.Tests.Unit;

using System.Text.Json;
using GameHub.Application.Games.DTOs;
using GameHub.Application.Games.Validators;

public class GameVersionTests
{
    [Fact]
    public void CatalogWrites_RequireExplicitEngineVersionOnCreateAndReplace()
    {
        const string json = """{"version":7}""";
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CreateGameRequest>(json, JsonSerializerOptions.Web));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<ReplaceGameRequest>(json, JsonSerializerOptions.Web));
    }

    [Fact]
    public async Task CatalogWrites_RejectNegativeEngineVersions()
    {
        const string json = """{"engineVersion":-1}""";
        var create = JsonSerializer.Deserialize<CreateGameRequest>(json, JsonSerializerOptions.Web)!;
        var replace = JsonSerializer.Deserialize<ReplaceGameRequest>(json, JsonSerializerOptions.Web)!;
        var cancellation = TestContext.Current.CancellationToken;
        var creation = await new CreateGameRequestValidator().ValidateAsync(create, cancellation);
        var replacement = await new ReplaceGameRequestValidator().ValidateAsync(replace, cancellation);
        Assert.Contains(creation.Errors, error => error.PropertyName == nameof(create.EngineVersion));
        Assert.Contains(replacement.Errors, error => error.PropertyName == nameof(replace.EngineVersion));
    }
}
