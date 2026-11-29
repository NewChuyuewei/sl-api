namespace CywApi.Core.Printing;

/// <summary>
/// Identifies the CYW log level used by direct-line prefixes and level base colors.
/// </summary>
/// <remarks>Requirements: CYWS-HLR-009, CYWS-PRN-011, CYWS-PRN-012.</remarks>
public enum PrinterLogLevel
{
    /// <summary>Debug records, using gray as the direct-line base color.</summary>
    Debug = 0,

    /// <summary>Informational records, using white as the direct-line base color.</summary>
    Info = 1,

    /// <summary>Warning records, using yellow as the direct-line base color.</summary>
    Warn = 2,

    /// <summary>Error records, using red as the direct-line base color.</summary>
    Error = 3,
}
