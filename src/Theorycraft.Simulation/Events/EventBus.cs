namespace Theorycraft.Simulation.Events;

/// <summary>Effect reacting to an event.</summary>
public delegate void SimulationEventHandler(SimulationEvent simulationEvent, CombatSession session);

/// <summary>Publishes fight events to the subscribed effects, in subscription order.</summary>
public sealed class EventBus
{
    private readonly Dictionary<SimulationEventType, List<SimulationEventHandler>> _handlers = [];
    private readonly List<(double Threshold, SimulationEventHandler Handler)> _healthThresholds = [];

    /// <summary>Calls <paramref name="handler"/> on every event of type <paramref name="type"/>.</summary>
    public void Subscribe(SimulationEventType type, SimulationEventHandler handler)
    {
        if (!_handlers.TryGetValue(type, out var list))
        {
            _handlers[type] = list = [];
        }

        list.Add(handler);
    }

    /// <summary>
    /// Calls <paramref name="handler"/> once, when the target's health goes strictly below
    /// <paramref name="threshold"/> of its maximum (0.3 = 30%).
    /// </summary>
    public void SubscribeHealthBelow(double threshold, SimulationEventHandler handler)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(threshold, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(threshold, 1);
        _healthThresholds.Add((threshold, handler));
    }

    /// <summary>Thresholds registered with <see cref="SubscribeHealthBelow"/>.</summary>
    internal IReadOnlyList<(double Threshold, SimulationEventHandler Handler)> HealthThresholds => _healthThresholds;

    internal void Publish(SimulationEvent simulationEvent, CombatSession session)
    {
        if (_handlers.TryGetValue(simulationEvent.Type, out var list))
        {
            // Copy: a handler may subscribe another one while we iterate.
            foreach (var handler in list.ToArray())
            {
                handler(simulationEvent, session);
            }
        }
    }
}
