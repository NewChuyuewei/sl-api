using CywApi.Core.Printing;
using Xunit;

namespace CywApi.Tests.Printing;

[Trait("Req", "CYWS-PRN-002")]
[Trait("Req", "CYWS-PRN-004")]
[Trait("Req", "CYWS-PRN-005")]
[Trait("Req", "CYWS-PRN-006")]
[Trait("Scenario", "PRNC-T-002")]
[Trait("Scenario", "PRNC-T-006")]
public sealed class PrinterSettingsValidatorTests
{
    [Fact]
    public void Defaults_AreDisabled_AndRequireNoWarning()
    {
        var result = PrinterSettingsValidator.Validate(PrinterSettings.Default);

        Assert.Same(PrinterSettings.Default, result.Settings);
        Assert.Equal(PrinterMode.Disabled, result.Mode);
        Assert.Equal(PrinterSettingsWarning.None, result.Warning);
        Assert.Null(result.WarningMessage);
        Assert.False(result.RestoredDefaults);
        Assert.Equal("disabled", result.Settings.Mode);
        Assert.False(result.Settings.StdoutDisplayAcknowledged);
        Assert.Equal(16384, result.Settings.MaxMessageChars);
        Assert.Equal(64, result.Settings.MaxLinesPerRecord);
        Assert.Equal(30.0f, result.Settings.BypassNoticeIntervalSeconds);
    }

    [Fact]
    public void NullSection_RestoresWholeSection_AndReturnsSpecificWarning()
    {
        var result = PrinterSettingsValidator.Validate(null);

        Assert.Same(PrinterSettings.Default, result.Settings);
        Assert.Equal(PrinterMode.Disabled, result.Mode);
        Assert.Equal(PrinterSettingsWarning.NullSectionRestored, result.Warning);
        Assert.True(result.RestoredDefaults);
        Assert.Contains("null", result.WarningMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("entire printer section", result.WarningMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ConfigBoundaryFactory_ExplicitNull_PreservesDefaultsAndWarningProvenance()
    {
        var section = PrinterSection.FromNullable(null);

        Assert.Equal("disabled", section.Mode);
        Assert.False(section.StdoutDisplayAcknowledged);
        Assert.Equal(16384, section.MaxMessageChars);
        Assert.Equal(64, section.MaxLinesPerRecord);
        Assert.Equal(30f, section.BypassNoticeIntervalSeconds);

        var result = PrinterSettingsValidator.Validate(section.ToSettings());

        Assert.Same(PrinterSettings.Default, result.Settings);
        Assert.Equal(PrinterMode.Disabled, result.Mode);
        Assert.Equal(PrinterSettingsWarning.NullSectionRestored, result.Warning);
        Assert.True(result.RestoredDefaults);
        Assert.Contains("null", result.WarningMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ConfigBoundaryFactory_NonNullSection_DoesNotProduceNullWarning()
    {
        var original = new PrinterSection
        {
            Mode = "STDOUT",
            StdoutDisplayAcknowledged = true,
        };

        var section = PrinterSection.FromNullable(original);
        var result = PrinterSettingsValidator.Validate(section.ToSettings());

        Assert.Same(original, section);
        Assert.Equal(PrinterMode.Stdout, result.Mode);
        Assert.Equal(PrinterSettingsWarning.None, result.Warning);
        Assert.Equal("STDOUT", result.Settings.Mode);
    }

    [Fact]
    public void PrinterSection_ExposesExactlyFivePublicSerializedProperties()
    {
        var propertyNames = typeof(PrinterSection)
            .GetProperties()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            new[]
            {
                "BypassNoticeIntervalSeconds",
                "MaxLinesPerRecord",
                "MaxMessageChars",
                "Mode",
                "StdoutDisplayAcknowledged",
            },
            propertyNames);
    }

    [Theory]
    [InlineData("disabled")]
    [InlineData("DISABLED")]
    [InlineData("DiSaBlEd")]
    public void DisabledMode_IsOrdinalCaseInsensitive(string mode)
    {
        var settings = ValidSettings(mode, acknowledged: false);

        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Same(settings, result.Settings);
        Assert.Equal(PrinterMode.Disabled, result.Mode);
        Assert.Equal(PrinterSettingsWarning.None, result.Warning);
        Assert.Null(result.WarningMessage);
    }

    [Theory]
    [InlineData("stdout")]
    [InlineData("STDOUT")]
    [InlineData("StDoUt")]
    public void AcknowledgedStdout_IsValid_AndCaseInsensitive(string mode)
    {
        var settings = ValidSettings(mode, acknowledged: true, maxChars: 512, maxLines: 8, interval: 12.5f);

        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Same(settings, result.Settings);
        Assert.Equal(PrinterMode.Stdout, result.Mode);
        Assert.Equal(PrinterSettingsWarning.None, result.Warning);
        Assert.Null(result.WarningMessage);
        Assert.False(result.RestoredDefaults);
        Assert.Equal(512, result.Settings.MaxMessageChars);
        Assert.Equal(8, result.Settings.MaxLinesPerRecord);
        Assert.Equal(12.5f, result.Settings.BypassNoticeIntervalSeconds);
    }

    [Fact]
    public void StdoutWithoutAcknowledgement_PreservesSettings_AndWarns()
    {
        var settings = ValidSettings("stdout", acknowledged: false, maxChars: 777, maxLines: 9, interval: 11f);

        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Same(settings, result.Settings);
        Assert.Equal(PrinterMode.Stdout, result.Mode);
        Assert.Equal(PrinterSettingsWarning.StdoutDisplayAcknowledgementRequired, result.Warning);
        Assert.False(result.RestoredDefaults);
        Assert.Contains("stdout_display_acknowledged", result.WarningMessage);
        Assert.Equal(777, result.Settings.MaxMessageChars);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("file")]
    [InlineData(" stdout ")]
    [InlineData("stdout\n")]
    public void UnknownMode_RestoresWholeSection_WithSingleWarning(string? mode)
    {
        var settings = ValidSettings(mode, acknowledged: true, maxChars: 512, maxLines: 8, interval: 12f);

        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Same(PrinterSettings.Default, result.Settings);
        Assert.Equal(PrinterMode.Disabled, result.Mode);
        Assert.Equal(PrinterSettingsWarning.UnknownModeRestored, result.Warning);
        Assert.True(result.RestoredDefaults);
        Assert.False(result.Settings.StdoutDisplayAcknowledged);
        Assert.Equal(16384, result.Settings.MaxMessageChars);
        Assert.Equal(64, result.Settings.MaxLinesPerRecord);
        Assert.Equal(30f, result.Settings.BypassNoticeIntervalSeconds);
        Assert.Contains("Unknown printer mode", result.WarningMessage);
    }

    [Fact]
    public void NumericMinimumBoundaries_AreInclusive()
    {
        var settings = ValidSettings("stdout", acknowledged: true, maxChars: 256, maxLines: 1, interval: 1f);

        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Equal(PrinterSettingsWarning.None, result.Warning);
        Assert.Same(settings, result.Settings);
    }

    [Fact]
    public void NumericMaximumBoundaries_AreInclusive()
    {
        var settings = ValidSettings("stdout", acknowledged: true, maxChars: 65536, maxLines: 1024, interval: 300f);

        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Equal(PrinterSettingsWarning.None, result.Warning);
        Assert.Same(settings, result.Settings);
    }

    [Theory]
    [InlineData(255)]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65537)]
    [InlineData(int.MaxValue)]
    public void InvalidMessageLimit_RestoresWholeSection(int maxChars)
    {
        var settings = ValidSettings("stdout", acknowledged: true, maxChars: maxChars, maxLines: 8, interval: 12f);

        AssertInvalidNumeric(settings);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1025)]
    [InlineData(int.MaxValue)]
    public void InvalidLineLimit_RestoresWholeSection(int maxLines)
    {
        var settings = ValidSettings("stdout", acknowledged: true, maxChars: 512, maxLines: maxLines, interval: 12f);

        AssertInvalidNumeric(settings);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(0.999f)]
    [InlineData(300.001f)]
    [InlineData(301f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void InvalidNoticeInterval_RestoresWholeSection(float interval)
    {
        var settings = ValidSettings("stdout", acknowledged: true, maxChars: 512, maxLines: 8, interval: interval);

        AssertInvalidNumeric(settings);
    }

    [Fact]
    public void InvalidNumericTakesPrecedence_OverAcknowledgement_AndStillReturnsOneWarning()
    {
        var settings = ValidSettings("stdout", acknowledged: false, maxChars: 255, maxLines: 8, interval: 12f);

        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Equal(PrinterSettingsWarning.InvalidNumericRestored, result.Warning);
        Assert.Same(PrinterSettings.Default, result.Settings);
        Assert.True(result.RestoredDefaults);
    }

    [Fact]
    public void Snapshot_IsImmutable_AndIndependentOfCallerVariables()
    {
        var mode = "stdout";
        var acknowledged = true;
        var maxChars = 512;
        var maxLines = 8;
        var interval = 12f;
        var settings = new PrinterSettings(mode, acknowledged, maxChars, maxLines, interval);

        mode = "disabled";
        acknowledged = false;
        maxChars = 256;
        maxLines = 1;
        interval = 1f;

        var result = PrinterSettingsValidator.Validate(settings);
        Assert.Equal("stdout", result.Settings.Mode);
        Assert.True(result.Settings.StdoutDisplayAcknowledged);
        Assert.Equal(512, result.Settings.MaxMessageChars);
        Assert.Equal(8, result.Settings.MaxLinesPerRecord);
        Assert.Equal(12f, result.Settings.BypassNoticeIntervalSeconds);
    }

    private static PrinterSettings ValidSettings(
        string? mode,
        bool acknowledged,
        int maxChars = 16384,
        int maxLines = 64,
        float interval = 30f) =>
        new(mode, acknowledged, maxChars, maxLines, interval);

    private static void AssertInvalidNumeric(PrinterSettings settings)
    {
        var result = PrinterSettingsValidator.Validate(settings);

        Assert.Same(PrinterSettings.Default, result.Settings);
        Assert.Equal(PrinterMode.Disabled, result.Mode);
        Assert.Equal(PrinterSettingsWarning.InvalidNumericRestored, result.Warning);
        Assert.True(result.RestoredDefaults);
        Assert.Contains("numeric limits", result.WarningMessage, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(16384, result.Settings.MaxMessageChars);
        Assert.Equal(64, result.Settings.MaxLinesPerRecord);
        Assert.Equal(30f, result.Settings.BypassNoticeIntervalSeconds);
        Assert.False(result.Settings.StdoutDisplayAcknowledged);
    }
}
