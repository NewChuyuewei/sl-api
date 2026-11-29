namespace CywApi.Core.Printing;

/// <summary>
/// Identifies the configured output mode for CYW-owned records.
/// </summary>
/// <remarks>Requirements: CYWS-HLR-009, CYWS-PRN-001, CYWS-PRN-002, CYWS-PRN-004.</remarks>
public enum PrinterMode
{
    /// <summary>Keeps every record on the existing LabAPI Logger path.</summary>
    Disabled = 0,

    /// <summary>Allows eligible records to use direct stdout after explicit display acknowledgement.</summary>
    Stdout = 1,
}
