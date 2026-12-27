namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>The system clock that also records every deadline set on it, so a test reads a time limit instead of waiting for it.</summary>
public sealed class RecordingTimeProvider : TimeProvider
{
    /// <summary>The deadlines set, in order.</summary>
    private readonly List<TimeSpan> _deadlines = [];

    /// <summary>Gets the deadlines set, in order.</summary>
    public IReadOnlyList<TimeSpan> Deadlines => _deadlines;

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _deadlines.Add(dueTime);
        return base.CreateTimer(callback, state, dueTime, period);
    }
}
