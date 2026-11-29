using System;
using System.Collections.Generic;

namespace CywApi.Printing;

/// <summary>
/// Synchronous full-line stdout sink. One per-record lock prevents direct CYW records from
/// interleaving with one another; formatting and LabAPI fallback remain outside this lock.
/// </summary>
/// <remarks>Requirements: CYWS-PRN-009, CYWS-PRN-013, CYWS-PRN-014, CYWS-PRN-019.</remarks>
internal sealed class SystemConsoleLineSink
{
    private readonly object _recordSync = new();
    private volatile bool _disabled;
    private volatile bool _failed;

    /// <summary>Gets whether a write failure latched this sink until a fresh enable cycle.</summary>
    internal bool IsFailed => _failed;

    /// <summary>Gets whether adapter disable has made this sink unavailable.</summary>
    internal bool IsDisabled => _disabled;

    /// <summary>
    /// Writes all lines of one record synchronously. A failure before obtaining the writer is a
    /// pre-write failure; once WriteLine is attempted, partial output is conservatively possible.
    /// No failed sink is retried.
    /// </summary>
    internal ConsoleSinkWriteResult WriteRecord(IReadOnlyList<string> lines)
    {
        if (_disabled || _failed)
            return ConsoleSinkWriteResult.Unavailable;

        lock (_recordSync)
        {
            if (_disabled || _failed)
                return ConsoleSinkWriteResult.Unavailable;

            var writeAttempted = false;
            try
            {
                var output = System.Console.Out;
                for (var i = 0; i < lines.Count; i++)
                {
                    writeAttempted = true;
                    output.WriteLine(lines[i]);
                }

                return ConsoleSinkWriteResult.Success;
            }
            catch (Exception ex)
            {
                _failed = true;
                return ConsoleSinkWriteResult.Failure(ex, writeAttempted);
            }
        }
    }

    /// <summary>
    /// Marks the sink unavailable before waiting for any in-flight record, then clears its failure
    /// state for eventual object disposal. A new enable cycle creates a new sink instead.
    /// </summary>
    internal void Disable()
    {
        _disabled = true;
        lock (_recordSync)
            _failed = false;
    }
}

/// <summary>Identifies the result of one synchronous record write.</summary>
internal enum ConsoleSinkWriteStatus
{
    /// <summary>Every line was accepted by the direct writer.</summary>
    Success,

    /// <summary>The sink was disabled or had already failed; no write was attempted.</summary>
    Unavailable,

    /// <summary>A writer exception latched the failure state.</summary>
    Failure,
}

/// <summary>Immutable failure/success information for router fallback handling.</summary>
internal sealed class ConsoleSinkWriteResult
{
    private ConsoleSinkWriteResult(ConsoleSinkWriteStatus status, Exception? exception, bool possiblePartialWrite)
    {
        Status = status;
        Exception = exception;
        PossiblePartialWrite = possiblePartialWrite;
    }

    /// <summary>Gets the successful result.</summary>
    internal static ConsoleSinkWriteResult Success { get; } = new(ConsoleSinkWriteStatus.Success, null, false);

    /// <summary>Gets the unavailable result.</summary>
    internal static ConsoleSinkWriteResult Unavailable { get; } = new(ConsoleSinkWriteStatus.Unavailable, null, false);

    /// <summary>Gets the write status.</summary>
    internal ConsoleSinkWriteStatus Status { get; }

    /// <summary>Gets the writer exception for a failed result.</summary>
    internal Exception? Exception { get; }

    /// <summary>Gets whether at least one WriteLine was attempted before failure.</summary>
    internal bool PossiblePartialWrite { get; }

    /// <summary>Creates a failed result and preserves possible-partial-write semantics.</summary>
    internal static ConsoleSinkWriteResult Failure(Exception exception, bool possiblePartialWrite) =>
        new(ConsoleSinkWriteStatus.Failure, exception, possiblePartialWrite);
}
