namespace CywApi.Core.Printing;

/// <summary>Describes the single optional warning produced by Printer settings validation.</summary>
/// <remarks>Requirements: CYWS-PRN-002, CYWS-PRN-005.</remarks>
public enum PrinterSettingsWarning
{
    /// <summary>The settings are valid and require no warning.</summary>
    None = 0,

    /// <summary>A null section was replaced by the complete default section.</summary>
    NullSectionRestored = 1,

    /// <summary>Unknown mode text caused the complete section to be restored to defaults.</summary>
    UnknownModeRestored = 2,

    /// <summary>An invalid numeric value caused the complete section to be restored to defaults.</summary>
    InvalidNumericRestored = 3,

    /// <summary>Stdout was selected without the required display acknowledgement.</summary>
    StdoutDisplayAcknowledgementRequired = 4,
}

/// <summary>
/// Immutable validation result containing the effective enable-cycle snapshot, its normalized mode,
/// and at most one warning for the adapter to send through the existing Logger.
/// </summary>
/// <remarks>Requirements: CYWS-PRN-002, CYWS-PRN-005, CYWS-PRN-006.</remarks>
public sealed class PrinterSettingsValidationResult
{
    internal PrinterSettingsValidationResult(
        PrinterSettings settings,
        PrinterMode mode,
        PrinterSettingsWarning warning,
        string? warningMessage)
    {
        Settings = settings;
        Mode = mode;
        Warning = warning;
        WarningMessage = warningMessage;
    }

    /// <summary>Gets the effective immutable settings snapshot.</summary>
    public PrinterSettings Settings { get; }

    /// <summary>Gets the normalized, case-insensitively parsed mode.</summary>
    public PrinterMode Mode { get; }

    /// <summary>Gets the single validation warning category.</summary>
    public PrinterSettingsWarning Warning { get; }

    /// <summary>Gets the Logger-ready warning text, or null when no warning is required.</summary>
    public string? WarningMessage { get; }

    /// <summary>Gets a value indicating whether the entire section was restored to defaults.</summary>
    public bool RestoredDefaults =>
        Warning == PrinterSettingsWarning.NullSectionRestored
        || Warning == PrinterSettingsWarning.UnknownModeRestored
        || Warning == PrinterSettingsWarning.InvalidNumericRestored;
}

/// <summary>
/// Validates an immutable Printer configuration snapshot without referencing LabAPI or game types.
/// </summary>
/// <remarks>
/// Requirements: CYWS-HLR-009, CYWS-PRN-002, CYWS-PRN-004, CYWS-PRN-005,
/// CYWS-PRN-006, CYWS-PRN-007. Validation and warning emission are separate: the later adapter
/// sends <see cref="PrinterSettingsValidationResult.WarningMessage"/> through the existing Logger.
/// </remarks>
public static class PrinterSettingsValidator
{
    /// <summary>Minimum inclusive value for <see cref="PrinterSettings.MaxMessageChars"/>.</summary>
    public const int MinMessageChars = 256;

    /// <summary>Maximum inclusive value for <see cref="PrinterSettings.MaxMessageChars"/>.</summary>
    public const int MaxMessageChars = 65536;

    /// <summary>Minimum inclusive value for <see cref="PrinterSettings.MaxLinesPerRecord"/>.</summary>
    public const int MinLinesPerRecord = 1;

    /// <summary>Maximum inclusive value for <see cref="PrinterSettings.MaxLinesPerRecord"/>.</summary>
    public const int MaxLinesPerRecord = 1024;

    /// <summary>Minimum inclusive aggregate notice interval in seconds.</summary>
    public const float MinBypassNoticeIntervalSeconds = 1.0f;

    /// <summary>Maximum inclusive aggregate notice interval in seconds.</summary>
    public const float MaxBypassNoticeIntervalSeconds = 300.0f;

    /// <summary>
    /// Validates one enable-cycle snapshot. Mode matching is ordinal and case-insensitive; surrounding
    /// whitespace is not trimmed. Unknown modes and invalid numeric values restore all five values to
    /// defaults and return one warning. A valid stdout selection without acknowledgement preserves the
    /// supplied settings and returns its distinct warning. Disabled mode never warns solely because
    /// acknowledgement is absent.
    /// </summary>
    /// <param name="settings">Configuration snapshot, or null to represent an explicit null section.</param>
    /// <returns>The effective settings, normalized mode, and zero or one warning.</returns>
    public static PrinterSettingsValidationResult Validate(PrinterSettings? settings)
    {
        if (settings == null || settings.WasExplicitlyNull)
        {
            return Invalid(
                PrinterSettingsWarning.NullSectionRestored,
                "Printer configuration section is null; the entire printer section was restored to defaults.");
        }

        PrinterMode mode;
        if (string.Equals(settings.Mode, PrinterSettings.DisabledModeName, StringComparison.OrdinalIgnoreCase))
        {
            mode = PrinterMode.Disabled;
        }
        else if (string.Equals(settings.Mode, PrinterSettings.StdoutModeName, StringComparison.OrdinalIgnoreCase))
        {
            mode = PrinterMode.Stdout;
        }
        else
        {
            return Invalid(
                PrinterSettingsWarning.UnknownModeRestored,
                "Unknown printer mode; the entire printer section was restored to defaults.");
        }

        if (!HasValidNumericValues(settings))
        {
            return Invalid(
                PrinterSettingsWarning.InvalidNumericRestored,
                "Printer numeric limits are invalid; the entire printer section was restored to defaults.");
        }

        if (mode == PrinterMode.Stdout && !settings.StdoutDisplayAcknowledged)
        {
            return new PrinterSettingsValidationResult(
                settings,
                mode,
                PrinterSettingsWarning.StdoutDisplayAcknowledgementRequired,
                "Printer stdout mode requires stdout_display_acknowledged: true; records remain on the LabAPI Logger.");
        }

        return new PrinterSettingsValidationResult(settings, mode, PrinterSettingsWarning.None, null);
    }

    private static PrinterSettingsValidationResult Invalid(PrinterSettingsWarning warning, string message) =>
        new(PrinterSettings.Default, PrinterMode.Disabled, warning, message);

    private static bool HasValidNumericValues(PrinterSettings settings)
    {
        var interval = settings.BypassNoticeIntervalSeconds;
        return settings.MaxMessageChars >= MinMessageChars
            && settings.MaxMessageChars <= MaxMessageChars
            && settings.MaxLinesPerRecord >= MinLinesPerRecord
            && settings.MaxLinesPerRecord <= MaxLinesPerRecord
            && !float.IsNaN(interval)
            && !float.IsInfinity(interval)
            && interval >= MinBypassNoticeIntervalSeconds
            && interval <= MaxBypassNoticeIntervalSeconds;
    }
}
