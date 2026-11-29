using CywApi.Core.Printing;
using Xunit;

namespace CywApi.Tests.Printing;

[Trait("Req", "CYWS-PRN-001")]
[Trait("Req", "CYWS-PRN-002")]
[Trait("Req", "CYWS-PRN-003")]
[Trait("Req", "CYWS-PRN-007")]
[Trait("Req", "CYWS-PRN-008")]
[Trait("Req", "CYWS-PRN-009")]
[Trait("Req", "CYWS-PRN-014")]
[Trait("Req", "CYWS-PRN-015")]
[Trait("Scenario", "PRNC-T-003")]
public sealed class PrinterRouteDeciderTests
{
    [Fact]
    public void DisabledMode_AlwaysUsesLogger()
    {
        var validation = PrinterSettingsValidator.Validate(PrinterSettings.Default);

        var decision = Decide(validation, "abc\ndef");

        Assert.Equal(PrinterRouteDestination.Logger, decision.Destination);
        Assert.Equal(PrinterRouteReason.Disabled, decision.Reason);
        Assert.Equal(7, decision.MessageLength);
        Assert.Equal(2, decision.LineCount);
    }

    [Fact]
    public void UnknownModeRestoredToDisabled_UsesLogger()
    {
        var validation = PrinterSettingsValidator.Validate(Settings("invalid", acknowledged: true));

        var decision = Decide(validation, "message");

        Assert.Equal(PrinterRouteDestination.Logger, decision.Destination);
        Assert.Equal(PrinterRouteReason.Disabled, decision.Reason);
    }

    [Fact]
    public void StdoutWithoutAcknowledgement_UsesLogger()
    {
        var validation = PrinterSettingsValidator.Validate(Settings("stdout", acknowledged: false));

        var decision = Decide(validation, "message");

        Assert.Equal(PrinterRouteDestination.Logger, decision.Destination);
        Assert.Equal(PrinterRouteReason.StdoutDisplayNotAcknowledged, decision.Reason);
    }

    [Fact]
    public void UnavailableModule_UsesLogger()
    {
        var validation = ValidStdout();

        var decision = PrinterRouteDecider.Decide(validation, "message", moduleAvailable: false, directSinkFailed: false);

        Assert.Equal(PrinterRouteDestination.Logger, decision.Destination);
        Assert.Equal(PrinterRouteReason.ModuleUnavailable, decision.Reason);
    }

    [Fact]
    public void EligibleRecord_UsesOnlyDirectStdout()
    {
        var decision = Decide(ValidStdout(), "first\nsecond");

        Assert.Equal(PrinterRouteDestination.DirectStdout, decision.Destination);
        Assert.Equal(PrinterRouteReason.None, decision.Reason);
        Assert.Equal(12, decision.MessageLength);
        Assert.Equal(2, decision.LineCount);
    }

    [Fact]
    public void NullMessage_IsOneEligibleEmptyLine()
    {
        var decision = Decide(ValidStdout(), null);

        Assert.Equal(PrinterRouteDestination.DirectStdout, decision.Destination);
        Assert.Equal(0, decision.MessageLength);
        Assert.Equal(1, decision.LineCount);
    }

    [Fact]
    public void MessageAtCharacterLimit_IsEligible()
    {
        var validation = ValidStdout(maxChars: 256);
        var message = new string('x', 256);

        var decision = Decide(validation, message);

        Assert.Equal(PrinterRouteDestination.DirectStdout, decision.Destination);
        Assert.Equal(256, decision.MessageLength);
    }

    [Fact]
    public void MessageOverCharacterLimit_FallsBackWithAggregateReason()
    {
        var validation = ValidStdout(maxChars: 256);
        var message = new string('x', 257);

        var decision = Decide(validation, message);

        Assert.Equal(PrinterRouteDestination.Logger, decision.Destination);
        Assert.Equal(PrinterRouteReason.MessageTooLong, decision.Reason);
        Assert.Equal(257, decision.MessageLength);
        Assert.Equal(1, decision.LineCount);
    }

    [Fact]
    public void MessageAtLineLimit_IsEligible()
    {
        var validation = ValidStdout(maxLines: 4);

        var decision = Decide(validation, "a\nb\nc\nd");

        Assert.Equal(PrinterRouteDestination.DirectStdout, decision.Destination);
        Assert.Equal(4, decision.LineCount);
    }

    [Fact]
    public void MessageOverLineLimit_FallsBackWithAggregateReason()
    {
        var validation = ValidStdout(maxLines: 4);

        var decision = Decide(validation, "a\nb\nc\nd\ne");

        Assert.Equal(PrinterRouteDestination.Logger, decision.Destination);
        Assert.Equal(PrinterRouteReason.TooManyLines, decision.Reason);
        Assert.Equal(5, decision.LineCount);
    }

    [Fact]
    public void TrailingLf_CountsFinalEmptyLine()
    {
        var validation = ValidStdout(maxLines: 2);

        var atLimit = Decide(validation, "text\n");
        var overLimit = Decide(ValidStdout(maxLines: 1), "text\n");

        Assert.Equal(PrinterRouteDestination.DirectStdout, atLimit.Destination);
        Assert.Equal(2, atLimit.LineCount);
        Assert.Equal(PrinterRouteReason.TooManyLines, overLimit.Reason);
    }

    [Fact]
    public void DirectSinkFailedFlag_SelectsLogger_OnRepeatedDecisions()
    {
        var validation = ValidStdout();

        var beforeRestart = PrinterRouteDecider.Decide(validation, "one", moduleAvailable: true, directSinkFailed: true);
        var afterRoundRestart = PrinterRouteDecider.Decide(validation, "two", moduleAvailable: true, directSinkFailed: true);

        Assert.Equal(PrinterRouteReason.DirectSinkFailed, beforeRestart.Reason);
        Assert.Equal(PrinterRouteDestination.Logger, beforeRestart.Destination);
        Assert.Equal(PrinterRouteReason.DirectSinkFailed, afterRoundRestart.Reason);
        Assert.Equal(PrinterRouteDestination.Logger, afterRoundRestart.Destination);
    }

    [Fact]
    public void DirectSinkFailedFlag_IsAnExplicitDecisionInput()
    {
        var validation = ValidStdout();

        var failed = PrinterRouteDecider.Decide(validation, "message", moduleAvailable: true, directSinkFailed: true);
        var newEnableCycle = PrinterRouteDecider.Decide(validation, "message", moduleAvailable: true, directSinkFailed: false);

        Assert.Equal(PrinterRouteReason.DirectSinkFailed, failed.Reason);
        Assert.Equal(PrinterRouteDestination.DirectStdout, newEnableCycle.Destination);
    }

    [Fact]
    public void Metrics_UseUtf16Length_AndDoNotRequireMessageRetention()
    {
        var decision = Decide(ValidStdout(), "A😀B");

        Assert.Equal(4, decision.MessageLength);
        Assert.Equal(1, decision.LineCount);
        Assert.DoesNotContain(decision.GetType().GetProperties(), property => property.PropertyType == typeof(string));
    }

    [Fact]
    public void NullValidation_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            PrinterRouteDecider.Decide(null!, "message", moduleAvailable: true, directSinkFailed: false));
    }

    private static PrinterSettingsValidationResult ValidStdout(int maxChars = 16384, int maxLines = 64) =>
        PrinterSettingsValidator.Validate(Settings("stdout", acknowledged: true, maxChars, maxLines));

    private static PrinterSettings Settings(
        string mode,
        bool acknowledged,
        int maxChars = 16384,
        int maxLines = 64) =>
        new(mode, acknowledged, maxChars, maxLines, 30f);

    private static PrinterRouteDecision Decide(PrinterSettingsValidationResult validation, string? message) =>
        PrinterRouteDecider.Decide(validation, message, moduleAvailable: true, directSinkFailed: false);
}
