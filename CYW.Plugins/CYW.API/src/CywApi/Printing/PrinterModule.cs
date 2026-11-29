using System;
using CywApi.Core.Printing;
using CywApi.Modules;

namespace CywApi.Printing;

/// <summary>
/// Owns the Printer adapter for one framework enable cycle. Registration is conditional in CywPlugin.
/// </summary>
/// <remarks>Requirements: CYWS-PRN-006, CYWS-PRN-010, CYWS-PRN-014, CYWS-PRN-015.</remarks>
internal sealed class PrinterModule : ICywModule
{
    private readonly PrinterSettingsValidationResult _validation;

    /// <summary>Captures the immutable enable-cycle validation snapshot.</summary>
    internal PrinterModule(PrinterSettingsValidationResult validation) =>
        _validation = validation ?? throw new ArgumentNullException(nameof(validation));

    /// <inheritdoc/>
    public string Name => "Printer";

    /// <inheritdoc/>
    public int Priority => 90;

    /// <inheritdoc/>
    public void OnEnable()
    {
        try
        {
            CywConsoleRouter.Activate(_validation);
            if (_validation.Mode == PrinterMode.Stdout && _validation.Settings.StdoutDisplayAcknowledged)
                CywConsoleRouter.WriteStartupDiagnostics();
        }
        catch
        {
            CywConsoleRouter.Disable();
            throw;
        }
    }

    /// <inheritdoc/>
    public void OnDisable() => CywConsoleRouter.Disable();
}
