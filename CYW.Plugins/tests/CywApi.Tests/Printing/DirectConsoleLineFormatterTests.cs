using CywApi.Core.Colors;
using CywApi.Core.Printing;
using Xunit;

namespace CywApi.Tests.Printing;

[Trait("Req", "CYWS-PRN-008")]
[Trait("Req", "CYWS-PRN-011")]
[Trait("Req", "CYWS-PRN-012")]
[Trait("Scenario", "PRNC-T-004")]
[Trait("Scenario", "PRNC-T-005")]
public sealed class DirectConsoleLineFormatterTests
{
    private const string Esc = "\u001b";
    private static readonly string Reset = AnsiColorParser.ToAnsi("&r")!;

    [Theory]
    [InlineData(PrinterLogLevel.Debug, "DEBUG")]
    [InlineData(PrinterLogLevel.Info, "INFO")]
    [InlineData(PrinterLogLevel.Warn, "WARN")]
    [InlineData(PrinterLogLevel.Error, "ERROR")]
    public void ColorsOff_UsesExactLevelAndSourcePrefix(PrinterLogLevel level, string levelName)
    {
        var line = Assert.Single(DirectConsoleLineFormatter.Format("message", level, "Custom.Source", useColors: false));

        Assert.Equal($"[{levelName}] [Custom.Source] message", line);
        Assert.DoesNotContain(Esc, line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyInput_ProducesOneNormalLine(string? input)
    {
        var line = Assert.Single(DirectConsoleLineFormatter.Format(input, PrinterLogLevel.Info, "0CywApi", useColors: false));

        Assert.Equal("[INFO] [0CywApi] ", line);
    }

    [Fact]
    public void NullAssemblyName_ProducesEmptySourceWithoutFailing()
    {
        var line = Assert.Single(DirectConsoleLineFormatter.Format("message", PrinterLogLevel.Info, null, useColors: false));

        Assert.Equal("[INFO] [] message", line);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AssemblyNameControls_CannotInjectAnsiOrLines(bool useColors)
    {
        const string source = "Bad\u001b[31m\u001b]0;title\u0007\r\n\u009b&cSource";
        var expectedBase = useColors ? AnsiColorParser.ToAnsi("&f")! : string.Empty;
        var expectedReset = useColors ? Reset : string.Empty;

        var lines = DirectConsoleLineFormatter.Format("message", PrinterLogLevel.Info, source, useColors);

        var line = Assert.Single(lines);
        Assert.Equal(
            expectedBase + "[INFO] [Bad␛[31m␛]0;title␇␍␊\\u009B&cSource] message" + expectedReset,
            line);

        var withoutFormatterSgr = useColors
            ? line.Substring(expectedBase.Length, line.Length - expectedBase.Length - Reset.Length)
            : line;
        Assert.DoesNotContain(Esc, withoutFormatterSgr, StringComparison.Ordinal);
        Assert.DoesNotContain("\n", line, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", line, StringComparison.Ordinal);
        Assert.DoesNotContain("\u009b", line, StringComparison.Ordinal);
    }

    [Fact]
    public void LfSplit_PreservesEmptyInteriorAndTrailingSegments()
    {
        var lines = DirectConsoleLineFormatter.Format("first\n\nthird\n", PrinterLogLevel.Warn, "0CywApi", useColors: false);

        Assert.Equal(
            new[]
            {
                "[WARN] [0CywApi] first",
                "[WARN] [0CywApi] + ",
                "[WARN] [0CywApi] + third",
                "[WARN] [0CywApi] + ",
            },
            lines);
    }

    [Fact]
    public void ConsecutiveLf_EverySegmentHasContinuationPrefix()
    {
        var lines = DirectConsoleLineFormatter.Format("\n\n", PrinterLogLevel.Error, "Source", useColors: false);

        Assert.Equal(
            new[]
            {
                "[ERROR] [Source] ",
                "[ERROR] [Source] + ",
                "[ERROR] [Source] + ",
            },
            lines);
    }

    [Theory]
    [InlineData(PrinterLogLevel.Debug, "&7", "DEBUG")]
    [InlineData(PrinterLogLevel.Info, "&f", "INFO")]
    [InlineData(PrinterLogLevel.Warn, "&e", "WARN")]
    [InlineData(PrinterLogLevel.Error, "&c", "ERROR")]
    public void ColorsOn_AddsExpectedBaseAndReset(PrinterLogLevel level, string colorCode, string levelName)
    {
        var expectedBase = AnsiColorParser.ToAnsi(colorCode)!;

        var line = Assert.Single(DirectConsoleLineFormatter.Format("message", level, "0CywApi", useColors: true));

        Assert.Equal($"{expectedBase}[{levelName}] [0CywApi] message{Reset}", line);
    }

    [Fact]
    public void ColorsOn_EverySegmentStartsBaseAndEndsReset()
    {
        var expectedBase = AnsiColorParser.ToAnsi("&e")!;

        var lines = DirectConsoleLineFormatter.Format("one\n\ntwo\n", PrinterLogLevel.Warn, "Source", useColors: true);

        Assert.Equal(4, lines.Count);
        Assert.All(lines, line =>
        {
            Assert.StartsWith(expectedBase + "[WARN] [Source]", line, StringComparison.Ordinal);
            Assert.EndsWith(Reset, line, StringComparison.Ordinal);
        });
        Assert.Equal(expectedBase + "[WARN] [Source] + " + Reset, lines[1]);
        Assert.Equal(expectedBase + "[WARN] [Source] + " + Reset, lines[3]);
    }

    [Fact]
    public void ColorsOn_PreservesEveryExistingCywPaletteSequence()
    {
        const string palette = "0123456789abcdefr";
        var input = string.Concat(palette.Select(code => AnsiColorParser.ToAnsi("&" + code)));
        var expectedBase = AnsiColorParser.ToAnsi("&f")!;

        var line = Assert.Single(DirectConsoleLineFormatter.Format(input, PrinterLogLevel.Info, "0CywApi", useColors: true));

        Assert.Equal(expectedBase + "[INFO] [0CywApi] " + input + Reset, line);
    }

    [Fact]
    public void ColorsOn_UnclosedExistingCywColorCannotBleedToNextSegment()
    {
        var red = AnsiColorParser.ToAnsi("&c")!;
        var expectedBase = AnsiColorParser.ToAnsi("&f")!;

        var lines = DirectConsoleLineFormatter.Format(red + "red\nplain", PrinterLogLevel.Info, "Source", useColors: true);

        Assert.Equal(expectedBase + "[INFO] [Source] " + red + "red" + Reset, lines[0]);
        Assert.Equal(expectedBase + "[INFO] [Source] + plain" + Reset, lines[1]);
    }

    [Fact]
    public void ColorsOff_UnexpectedValidCywSgrIsMadeVisible_AndOutputHasZeroEsc()
    {
        var red = AnsiColorParser.ToAnsi("&c")!;

        var line = Assert.Single(DirectConsoleLineFormatter.Format(red + "text", PrinterLogLevel.Info, "Source", useColors: false));

        Assert.Equal("[INFO] [Source] ␛[91mtext", line);
        Assert.DoesNotContain(Esc, line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnexpectedCsiAfterFormatting_IsNeutralized(bool useColors)
    {
        var line = Assert.Single(DirectConsoleLineFormatter.Format("a\u001b[38;5;200mb", PrinterLogLevel.Info, "Source", useColors));
        var expectedBase = useColors ? AnsiColorParser.ToAnsi("&f") : string.Empty;
        var expectedReset = useColors ? Reset : string.Empty;

        Assert.Equal(expectedBase + "[INFO] [Source] a␛[38;5;200mb" + expectedReset, line);
    }

    [Fact]
    public void RawOscCsiBelCrC1AndDel_AreAllNeutralized()
    {
        const string input = "a\u001b]0;title\u0007b\u001b[31mc\rd\u009b31me\u007ff";

        var line = Assert.Single(DirectConsoleLineFormatter.Format(input, PrinterLogLevel.Info, "Source", useColors: false));

        Assert.Equal("[INFO] [Source] a␛]0;title␇b␛[31mc␍d\\u009B31me␡f", line);
        Assert.DoesNotContain(Esc, line, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", line, StringComparison.Ordinal);
        Assert.DoesNotContain("\u0007", line, StringComparison.Ordinal);
        Assert.DoesNotContain("\u009b", line, StringComparison.Ordinal);
        Assert.DoesNotContain("\u007f", line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("abc\u001b")]
    [InlineData("\u001b[")]
    [InlineData("\u001b[9")]
    [InlineData("\u001b[999m")]
    [InlineData("\u001b[2J")]
    public void TruncatedOrUnknownEscapeSequences_CannotSurvive(string input)
    {
        var line = Assert.Single(DirectConsoleLineFormatter.Format(input, PrinterLogLevel.Info, "Source", useColors: false));

        Assert.DoesNotContain(Esc, line, StringComparison.Ordinal);
        Assert.Contains("␛", line, StringComparison.Ordinal);
    }

    [Fact]
    public void ForgedPrefixes_AreContentBehindRealPrefix_OnEveryLine()
    {
        var lines = DirectConsoleLineFormatter.Format(
            "[ERROR] [Other] forged\n[INFO] [0CywApi] + also forged",
            PrinterLogLevel.Debug,
            "ActualSource",
            useColors: false);

        Assert.Equal("[DEBUG] [ActualSource] [ERROR] [Other] forged", lines[0]);
        Assert.Equal("[DEBUG] [ActualSource] + [INFO] [0CywApi] + also forged", lines[1]);
    }

    [Fact]
    public void CarriageReturnBeforeLf_CannotErasePrefix()
    {
        var lines = DirectConsoleLineFormatter.Format("safe\r\nnext", PrinterLogLevel.Info, "Source", useColors: false);

        Assert.Equal("[INFO] [Source] safe␍", lines[0]);
        Assert.Equal("[INFO] [Source] + next", lines[1]);
    }

    [Fact]
    public void UnicodeAndNonControlEdgeCharacters_ArePreserved()
    {
        var line = Assert.Single(DirectConsoleLineFormatter.Format("中文 café 😀 ~\u00a0", PrinterLogLevel.Info, "Source", useColors: false));

        Assert.Equal("[INFO] [Source] 中文 café 😀 ~\u00a0", line);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UndefinedLevel_Throws(bool useColors)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DirectConsoleLineFormatter.Format("message", (PrinterLogLevel)99, "Source", useColors));
    }
}
