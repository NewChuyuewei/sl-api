using System;
using CywApi.Core.Printing;

namespace CywApi.Printing;

/// <summary>
/// Enable-cycle adapter between already formatted CYW records and the pure Printer Core logic.
/// Successful direct records have exactly one destination; every other result returns to CywLog's
/// original LabAPI Logger dispatch.
/// </summary>
/// <remarks>
/// Requirements: CYWS-PRN-001, CYWS-PRN-003, CYWS-PRN-006, CYWS-PRN-007,
/// CYWS-PRN-008, CYWS-PRN-009, CYWS-PRN-010, CYWS-PRN-013, CYWS-PRN-014, CYWS-PRN-019.
/// </remarks>
internal static class CywConsoleRouter
{
    private static readonly object StateSync = new();
    private static RouterState? _current;

    /// <summary>Activates a fresh immutable enable-cycle state without emitting output.</summary>
    internal static void Activate(PrinterSettingsValidationResult validation)
    {
        if (validation == null)
            throw new ArgumentNullException(nameof(validation));

        lock (StateSync)
        {
            if (_current != null)
                throw new InvalidOperationException("Printer router is already active for this enable cycle.");

            _current = new RouterState(validation);
        }
    }

    /// <summary>
    /// Marks the active state and sink unavailable before clearing settings, aggregate counters,
    /// and failure state. No global console writer or encoding state is touched.
    /// </summary>
    internal static void Disable()
    {
        RouterState? state;
        lock (StateSync)
        {
            state = _current;
            if (state == null)
                return;

            state.MarkUnavailable();
            _current = null;
        }

        state.Clear();
    }

    /// <summary>
    /// Attempts one already formatted CYW record. True means direct stdout accepted the complete
    /// record; false instructs CywLog to use the record's original LabAPI Logger method.
    /// </summary>
    internal static bool TryWrite(PrinterLogLevel level, string formattedMessage, bool useColors)
    {
        RouterState? state;
        lock (StateSync)
            state = _current;

        return state != null && state.TryWrite(level, formattedMessage, useColors);
    }

    /// <summary>
    /// Emits the two distinct active-route diagnostics: a structured no-mirroring/prerequisite
    /// warning and a direct confirmation. A failed direct confirmation falls back to Logger.
    /// </summary>
    internal static void WriteStartupDiagnostics()
    {
        RouterState? state;
        lock (StateSync)
            state = _current;

        if (state == null)
            return;

        CywLog.WritePrinterDiagnostic(
            PrinterLogLevel.Warn,
            "&e[printer] direct stdout is active: ordinary CywLog records are not mirrored to LabAPI/structured/game logs. "
            + "Visible stdout requires --printStd or la_show_stdout_and_stderr: true. "
            + "To restore Logger-only output, set printer.mode: disabled and restart the server/plugin.");

        var formatted = CywLog.Format("CYW stdout route active.");
        var useColors = CywPlugin.Instance?.Config?.Log.UseColors == true;
        if (!state.TryWrite(PrinterLogLevel.Info, formatted, useColors))
            CywLog.WriteDirectLogger(PrinterLogLevel.Info, formatted);
    }

    private sealed class RouterState
    {
        private readonly object _settingsSync = new();
        private readonly object _noticeSync = new();
        private readonly SystemConsoleLineSink _sink = new();
        private PrinterSettingsValidationResult? _validation;
        private volatile bool _available = true;
        private DateTime _bypassWindowStartedUtc;
        private long _messageTooLongCount;
        private long _tooManyLinesCount;

        internal RouterState(PrinterSettingsValidationResult validation) => _validation = validation;

        internal void MarkUnavailable()
        {
            _available = false;
            _sink.Disable();
        }

        internal void Clear()
        {
            lock (_settingsSync)
                _validation = null;

            lock (_noticeSync)
            {
                _bypassWindowStartedUtc = default;
                _messageTooLongCount = 0;
                _tooManyLinesCount = 0;
            }
        }

        internal bool TryWrite(PrinterLogLevel level, string formattedMessage, bool useColors)
        {
            PrinterSettingsValidationResult? validation;
            lock (_settingsSync)
            {
                if (!_available)
                    return false;

                validation = _validation;
            }

            if (validation == null)
                return false;

            var decision = PrinterRouteDecider.Decide(
                validation,
                formattedMessage,
                _available && !_sink.IsDisabled,
                _sink.IsFailed);

            if (decision.Destination == PrinterRouteDestination.Logger)
            {
                RecordBypass(decision, validation.Settings);
                return false;
            }

            var lines = DirectConsoleLineFormatter.Format(
                formattedMessage,
                level,
                typeof(CywLog).Assembly.GetName().Name,
                useColors);
            var result = _sink.WriteRecord(lines);
            if (result.Status == ConsoleSinkWriteStatus.Success)
                return true;

            if (result.Status == ConsoleSinkWriteStatus.Failure)
                ReportFailure(result);

            return false;
        }

        private void RecordBypass(PrinterRouteDecision decision, PrinterSettings settings)
        {
            if (decision.Reason != PrinterRouteReason.MessageTooLong
                && decision.Reason != PrinterRouteReason.TooManyLines)
                return;

            string? warning = null;
            lock (_noticeSync)
            {
                var now = DateTime.UtcNow;
                if (_messageTooLongCount == 0 && _tooManyLinesCount == 0)
                    _bypassWindowStartedUtc = now;

                if (decision.Reason == PrinterRouteReason.MessageTooLong)
                    _messageTooLongCount++;
                else
                    _tooManyLinesCount++;

                if ((now - _bypassWindowStartedUtc).TotalSeconds >= settings.BypassNoticeIntervalSeconds)
                {
                    warning = "&e[printer] direct stdout eligibility bypass aggregate: "
                        + $"message_too_long={_messageTooLongCount}, too_many_lines={_tooManyLinesCount}. "
                        + "Complete records used LabAPI Logger; record contents are omitted.";
                    _bypassWindowStartedUtc = default;
                    _messageTooLongCount = 0;
                    _tooManyLinesCount = 0;
                }
            }

            if (warning != null)
                CywLog.WritePrinterDiagnostic(PrinterLogLevel.Warn, warning);
        }

        private static void ReportFailure(ConsoleSinkWriteResult result)
        {
            var exceptionName = result.Exception?.GetType().Name ?? "Exception";
            var partialDetail = result.PossiblePartialWrite
                ? " A partial write may have occurred, so the Logger copy may duplicate output."
                : " The failure occurred before stdout WriteLine was attempted.";

            CywLog.WritePrinterDiagnostic(
                PrinterLogLevel.Warn,
                $"&e[printer] direct stdout write failed ({exceptionName}).{partialDetail} "
                + "The complete record was returned to Logger; direct sink is disabled for the rest of this enable cycle.");
        }
    }
}
