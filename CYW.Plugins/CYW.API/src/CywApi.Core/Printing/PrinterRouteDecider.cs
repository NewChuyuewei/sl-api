namespace CywApi.Core.Printing;

/// <summary>Identifies the single destination selected for one CYW-owned record.</summary>
/// <remarks>Requirements: CYWS-PRN-001, CYWS-PRN-008, CYWS-PRN-009.</remarks>
public enum PrinterRouteDestination
{
    /// <summary>Use the existing LabAPI Logger mapping and formatting path.</summary>
    Logger = 0,

    /// <summary>Use direct stdout only; a successful direct record is not mirrored to Logger.</summary>
    DirectStdout = 1,
}

/// <summary>Explains why a record was or was not eligible for direct stdout.</summary>
/// <remarks>Requirements: CYWS-PRN-002, CYWS-PRN-003, CYWS-PRN-007, CYWS-PRN-014.</remarks>
public enum PrinterRouteReason
{
    /// <summary>The record is eligible for direct stdout.</summary>
    None = 0,

    /// <summary>Printer routing is disabled.</summary>
    Disabled = 1,

    /// <summary>Stdout was selected without visible-display acknowledgement.</summary>
    StdoutDisplayNotAcknowledged = 2,

    /// <summary>The Printer module is unavailable for this enable cycle.</summary>
    ModuleUnavailable = 3,

    /// <summary>A prior direct-sink failure disabled direct output for this enable cycle.</summary>
    DirectSinkFailed = 4,

    /// <summary>The complete record exceeds the configured character limit.</summary>
    MessageTooLong = 5,

    /// <summary>The complete record exceeds the configured LF-segment limit.</summary>
    TooManyLines = 6,
}

/// <summary>
/// Structured, message-content-free route decision with the measurements needed by later aggregate
/// bypass notices.
/// </summary>
/// <remarks>Requirements: CYWS-PRN-007, CYWS-PRN-008, CYWS-PRN-009.</remarks>
public sealed class PrinterRouteDecision
{
    internal PrinterRouteDecision(
        PrinterRouteDestination destination,
        PrinterRouteReason reason,
        int messageLength,
        int lineCount)
    {
        Destination = destination;
        Reason = reason;
        MessageLength = messageLength;
        LineCount = lineCount;
    }

    /// <summary>Gets the single selected destination.</summary>
    public PrinterRouteDestination Destination { get; }

    /// <summary>Gets the structured eligibility or fallback reason.</summary>
    public PrinterRouteReason Reason { get; }

    /// <summary>Gets the record length in UTF-16 code units; message contents are not retained.</summary>
    public int MessageLength { get; }

    /// <summary>Gets the LF-delimited segment count, including a final empty segment after trailing LF.</summary>
    public int LineCount { get; }
}

/// <summary>
/// Pure route-eligibility logic for CYW-owned records. It performs no output and retains no message.
/// </summary>
/// <remarks>
/// Requirements: CYWS-HLR-009, CYWS-PRN-001, CYWS-PRN-002, CYWS-PRN-003,
/// CYWS-PRN-007, CYWS-PRN-008, CYWS-PRN-009, CYWS-PRN-014, CYWS-PRN-015.
/// The adapter supplies a failure flag latched for the whole enable cycle; a round restart must not
/// clear that flag. Only a new enable cycle may construct fresh routing state.
/// </remarks>
public static class PrinterRouteDecider
{
    /// <summary>
    /// Selects exactly one destination. Oversize records always fall back as complete records; this
    /// method never truncates text. Null message text is measured as an empty record.
    /// </summary>
    /// <param name="validation">Validated enable-cycle settings.</param>
    /// <param name="message">Already formatted CYW message used only for length and LF counting.</param>
    /// <param name="moduleAvailable">Whether the Printer module is available in this enable cycle.</param>
    /// <param name="directSinkFailed">Whether a prior sink failure latched Logger fallback for this enable cycle.</param>
    /// <returns>A structured decision without message contents.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validation"/> is null.</exception>
    public static PrinterRouteDecision Decide(
        PrinterSettingsValidationResult validation,
        string? message,
        bool moduleAvailable,
        bool directSinkFailed)
    {
        if (validation == null)
            throw new ArgumentNullException(nameof(validation));

        var text = message ?? string.Empty;
        var lineCount = 1;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
                lineCount++;
        }

        if (validation.Mode == PrinterMode.Disabled)
            return Logger(PrinterRouteReason.Disabled, text.Length, lineCount);

        if (!validation.Settings.StdoutDisplayAcknowledged)
            return Logger(PrinterRouteReason.StdoutDisplayNotAcknowledged, text.Length, lineCount);

        if (!moduleAvailable)
            return Logger(PrinterRouteReason.ModuleUnavailable, text.Length, lineCount);

        if (directSinkFailed)
            return Logger(PrinterRouteReason.DirectSinkFailed, text.Length, lineCount);

        if (text.Length > validation.Settings.MaxMessageChars)
            return Logger(PrinterRouteReason.MessageTooLong, text.Length, lineCount);

        if (lineCount > validation.Settings.MaxLinesPerRecord)
            return Logger(PrinterRouteReason.TooManyLines, text.Length, lineCount);

        return new PrinterRouteDecision(
            PrinterRouteDestination.DirectStdout,
            PrinterRouteReason.None,
            text.Length,
            lineCount);
    }

    private static PrinterRouteDecision Logger(PrinterRouteReason reason, int messageLength, int lineCount) =>
        new(PrinterRouteDestination.Logger, reason, messageLength, lineCount);
}
