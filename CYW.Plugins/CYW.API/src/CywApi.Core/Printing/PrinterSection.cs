namespace CywApi.Core.Printing;

/// <summary>
/// Mutable, serializer-facing Printer configuration section with exactly five public properties.
/// Defaults keep every record on the existing LabAPI Logger path.
/// </summary>
/// <remarks>Requirements: CYWS-PRN-001, CYWS-PRN-002, CYWS-PRN-004, CYWS-PRN-005, CYWS-PRN-007.</remarks>
public sealed class PrinterSection
{
    /// <summary>
    /// Output mode: disabled or stdout, matched case-insensitively without whitespace trimming.
    /// Stdout additionally requires <see cref="StdoutDisplayAcknowledged"/>.
    /// </summary>
    public string Mode { get; set; } = PrinterSettings.DisabledModeName;

    /// <summary>Acknowledges the visible-stdout prerequisite and no-mirroring limitations.</summary>
    public bool StdoutDisplayAcknowledged { get; set; } = false;

    /// <summary>Maximum UTF-16 code units per record, inclusive range 256..65536.</summary>
    public int MaxMessageChars { get; set; } = PrinterSettings.DefaultMaxMessageChars;

    /// <summary>Maximum LF-delimited segments per record, inclusive range 1..1024.</summary>
    public int MaxLinesPerRecord { get; set; } = PrinterSettings.DefaultMaxLinesPerRecord;

    /// <summary>Aggregate bypass-notice interval in seconds, inclusive finite range 1..300.</summary>
    public float BypassNoticeIntervalSeconds { get; set; } = PrinterSettings.DefaultBypassNoticeIntervalSeconds;

    internal bool WasExplicitlyNull { get; private set; }

    /// <summary>
    /// Implements the configuration null-safe boundary. A non-null section is returned unchanged;
    /// an explicit null becomes a usable default section while retaining non-serialized provenance
    /// for <see cref="PrinterSettingsValidator.Validate"/>.
    /// </summary>
    /// <param name="section">Deserialized section, or null for explicit YAML null.</param>
    /// <returns>A non-null section with safe property access.</returns>
    public static PrinterSection FromNullable(PrinterSection? section) =>
        section ?? new PrinterSection { WasExplicitlyNull = true };

    /// <summary>
    /// Captures the five values and any explicit-null provenance in an immutable enable-cycle snapshot.
    /// </summary>
    /// <returns>An immutable snapshot suitable for validation.</returns>
    public PrinterSettings ToSettings() => new(
        Mode,
        StdoutDisplayAcknowledged,
        MaxMessageChars,
        MaxLinesPerRecord,
        BypassNoticeIntervalSeconds,
        WasExplicitlyNull);
}
