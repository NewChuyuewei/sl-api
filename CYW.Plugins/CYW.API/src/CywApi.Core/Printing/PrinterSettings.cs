namespace CywApi.Core.Printing;

/// <summary>
/// Immutable snapshot of the five Printer configuration values. The mode text remains unvalidated
/// until <see cref="PrinterSettingsValidator.Validate"/> is called.
/// </summary>
/// <remarks>
/// Requirements: CYWS-HLR-009, CYWS-PRN-004, CYWS-PRN-005, CYWS-PRN-006.
/// An adapter creates a snapshot during enable; later configuration mutations cannot affect it.
/// </remarks>
public sealed class PrinterSettings
{
    /// <summary>Configuration text that selects <see cref="PrinterMode.Disabled"/>.</summary>
    public const string DisabledModeName = "disabled";

    /// <summary>Configuration text that selects <see cref="PrinterMode.Stdout"/>.</summary>
    public const string StdoutModeName = "stdout";

    /// <summary>Default maximum UTF-16 code-unit count for one record.</summary>
    public const int DefaultMaxMessageChars = 16384;

    /// <summary>Default maximum LF-delimited segment count for one record.</summary>
    public const int DefaultMaxLinesPerRecord = 64;

    /// <summary>Default aggregate bypass-notice interval in seconds.</summary>
    public const float DefaultBypassNoticeIntervalSeconds = 30.0f;

    private static readonly PrinterSettings DefaultInstance = new(
        DisabledModeName,
        stdoutDisplayAcknowledged: false,
        DefaultMaxMessageChars,
        DefaultMaxLinesPerRecord,
        DefaultBypassNoticeIntervalSeconds);

    /// <summary>
    /// Initializes an immutable configuration snapshot. Values are deliberately accepted without
    /// normalization so validation can reject the complete section as one unit.
    /// </summary>
    /// <param name="mode">Configured mode text; null is invalid when supplied as a non-null section.</param>
    /// <param name="stdoutDisplayAcknowledged">Whether the operator acknowledged visible-stdout limitations.</param>
    /// <param name="maxMessageChars">Maximum record length in UTF-16 code units.</param>
    /// <param name="maxLinesPerRecord">Maximum LF-delimited segment count.</param>
    /// <param name="bypassNoticeIntervalSeconds">Aggregate bypass-notice interval in seconds.</param>
    public PrinterSettings(
        string? mode,
        bool stdoutDisplayAcknowledged,
        int maxMessageChars,
        int maxLinesPerRecord,
        float bypassNoticeIntervalSeconds)
    {
        Mode = mode;
        StdoutDisplayAcknowledged = stdoutDisplayAcknowledged;
        MaxMessageChars = maxMessageChars;
        MaxLinesPerRecord = maxLinesPerRecord;
        BypassNoticeIntervalSeconds = bypassNoticeIntervalSeconds;
    }

    internal PrinterSettings(
        string? mode,
        bool stdoutDisplayAcknowledged,
        int maxMessageChars,
        int maxLinesPerRecord,
        float bypassNoticeIntervalSeconds,
        bool wasExplicitlyNull)
        : this(mode, stdoutDisplayAcknowledged, maxMessageChars, maxLinesPerRecord, bypassNoticeIntervalSeconds)
    {
        WasExplicitlyNull = wasExplicitlyNull;
    }

    internal bool WasExplicitlyNull { get; }

    /// <summary>Gets the shared immutable default snapshot.</summary>
    public static PrinterSettings Default => DefaultInstance;

    /// <summary>Gets the unvalidated mode text.</summary>
    public string? Mode { get; }

    /// <summary>Gets a value indicating whether visible-stdout limitations were acknowledged.</summary>
    public bool StdoutDisplayAcknowledged { get; }

    /// <summary>Gets the maximum record length in UTF-16 code units.</summary>
    public int MaxMessageChars { get; }

    /// <summary>Gets the maximum LF-delimited segment count.</summary>
    public int MaxLinesPerRecord { get; }

    /// <summary>Gets the aggregate bypass-notice interval in seconds.</summary>
    public float BypassNoticeIntervalSeconds { get; }
}
