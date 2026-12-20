namespace GameHub.Tests.Unit;

using GameHub.Application.Configuration.Validators;
using GameHub.Domain.Entities;

public class ConfigurationValueTests
{
    [Fact]
    public void Integer_WhenStepSpansEntireRange_UsesDistanceFromMinimumWithoutOverflow()
    {
        var definition = new Configuration
        {
            Validation = new ConfigurationValidation { Min = int.MinValue, Step = 3 }
        };
        var validator = new IntegerConfigurationValueValidator();
        Assert.True(validator.IsValid(definition, int.MaxValue.ToString(), out _));
        Assert.False(validator.IsValid(definition, (int.MaxValue - 1).ToString(), out _));
    }

    [Theory]
    [InlineData("[", "abc", false)]
    [InlineData("^[a-z]+$", "123", false)]
    [InlineData("^[a-z]+$", "abc", true)]
    [InlineData(null, "abc", true)]
    public void String_ValidatesPatternWithoutThrowingForInvalidDefinitions(string? pattern, string value, bool expected)
    {
        var definition = new Configuration { Validation = new ConfigurationValidation { Regex = pattern } };
        var validator = new StringConfigurationValueValidator();
        Assert.Equal(expected, validator.IsValid(definition, value, out _));
    }
}
