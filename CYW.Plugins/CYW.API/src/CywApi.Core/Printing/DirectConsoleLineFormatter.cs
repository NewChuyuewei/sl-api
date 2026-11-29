using System.Text;
using CywApi.Core.Colors;
using CywApi.Core.Logging;

namespace CywApi.Core.Printing;

/// <summary>
/// Formats an already formatted CYW message into destination-neutral direct stdout lines.
/// </summary>
/// <remarks>
/// Requirements: CYWS-HLR-009, CYWS-PRN-008, CYWS-PRN-011, CYWS-PRN-012.
/// This type does not call global LabAPI formatting, infer sources, write to a console, or interpret
/// third-party color codes. The only ANSI sequences preserved are the existing CYW palette emitted by
/// <see cref="AnsiColorParser"/>; Printer adds only its level base color and reset.
/// </remarks>
public static class DirectConsoleLineFormatter
{
    private const char Escape = '\u001b';
    private const string PaletteCodes = "0123456789abcdefr";

    private static readonly string[] AllowedCywSgr = CreateAllowedCywSgr();
    private static readonly string Reset = AnsiColorParser.ToAnsi("&r")!;
    private static readonly string DebugBase = AnsiColorParser.ToAnsi("&7")!;
    private static readonly string InfoBase = AnsiColorParser.ToAnsi("&f")!;
    private static readonly string WarnBase = AnsiColorParser.ToAnsi("&e")!;
    private static readonly string ErrorBase = AnsiColorParser.ToAnsi("&c")!;

    /// <summary>
    /// Splits on LF while preserving empty interior and trailing segments, then prefixes every segment.
    /// Empty or null input produces one normal line. When colors are enabled, every line starts with
    /// the level base color and ends with reset. When colors are disabled, no ANSI is generated and all
    /// ESC characters, including otherwise valid CYW SGR supplied unexpectedly, are made visible.
    /// Unexpected post-format control characters are neutralized with the existing control-character
    /// semantics; no segment is silently truncated.
    /// </summary>
    /// <param name="formattedMessage">Message already produced by the existing CYW formatting choke point.</param>
    /// <param name="level">CYW level used for the prefix and optional base color.</param>
    /// <param name="assemblyName">
    /// Source assembly supplied by the caller; null becomes an empty name. Every control character,
    /// including LF, is escaped before prefix construction, and source text is never interpreted as SGR.
    /// </param>
    /// <param name="useColors">Whether existing CYW SGR and Printer level/reset sequences are enabled.</param>
    /// <returns>One fully prefixed destination-neutral string per LF-delimited segment.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="level"/> is not a defined value.</exception>
    public static IReadOnlyList<string> Format(
        string? formattedMessage,
        PrinterLogLevel level,
        string? assemblyName,
        bool useColors)
    {
        var style = GetLevelStyle(level);
        var source = ControlCharFilter.EscapeData(assemblyName) ?? string.Empty;
        var segments = (formattedMessage ?? string.Empty).Split('\n');
        var lines = new string[segments.Length];

        for (var i = 0; i < segments.Length; i++)
        {
            var continuation = i > 0 ? " +" : string.Empty;
            var prefix = $"[{style.Name}] [{source}]{continuation} ";
            var text = NeutralizeSegment(segments[i], useColors);
            lines[i] = useColors
                ? style.BaseColor + prefix + text + Reset
                : prefix + text;
        }

        return lines;
    }

    private static string[] CreateAllowedCywSgr()
    {
        var sequences = new string[PaletteCodes.Length];
        for (var i = 0; i < PaletteCodes.Length; i++)
            sequences[i] = AnsiColorParser.ToAnsi("&" + PaletteCodes[i])!;

        return sequences;
    }

    private static (string Name, string BaseColor) GetLevelStyle(PrinterLogLevel level) => level switch
    {
        PrinterLogLevel.Debug => ("DEBUG", DebugBase),
        PrinterLogLevel.Info => ("INFO", InfoBase),
        PrinterLogLevel.Warn => ("WARN", WarnBase),
        PrinterLogLevel.Error => ("ERROR", ErrorBase),
        _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Unknown Printer log level."),
    };

    private static string NeutralizeSegment(string segment, bool preserveCywSgr)
    {
        var builder = new StringBuilder(segment.Length + 16);
        for (var i = 0; i < segment.Length; i++)
        {
            var current = segment[i];
            if (preserveCywSgr
                && current == Escape
                && TryGetAllowedCywSgr(segment, i, out var sequence))
            {
                builder.Append(sequence);
                i += sequence!.Length - 1;
                continue;
            }

            if (IsControl(current))
                builder.Append(ControlCharFilter.Neutralize(current.ToString()));
            else
                builder.Append(current);
        }

        return builder.ToString();
    }

    private static bool TryGetAllowedCywSgr(string value, int offset, out string? sequence)
    {
        for (var i = 0; i < AllowedCywSgr.Length; i++)
        {
            var candidate = AllowedCywSgr[i];
            if (value.Length - offset >= candidate.Length
                && string.CompareOrdinal(value, offset, candidate, 0, candidate.Length) == 0)
            {
                sequence = candidate;
                return true;
            }
        }

        sequence = null;
        return false;
    }

    private static bool IsControl(char value) =>
        value < 0x20 || value == 0x7F || (value >= 0x80 && value <= 0x9F);
}
