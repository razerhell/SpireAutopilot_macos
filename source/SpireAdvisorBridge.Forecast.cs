using System.Text.Json.Nodes;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Runs;

namespace SpireAutopilot;

internal sealed partial class SpireAdvisorBridge
{
    // Observe only requests already made by the policy. Keep the last answer while a new move is pending.
    private sealed record Scope(WeakReference<IRunState> Run, int Act, int Floor, bool Combat)
    {
        internal bool Matches(IRunState state) => Run.TryGetTarget(out var run) && ReferenceEquals(run, state)
            && Act == state.CurrentActIndex && Floor == state.TotalFloor && Combat == CombatManager.Instance.IsInProgress;
    }
    private static (object? Loop, object? Serial, Scope? Scope) pendingForecast;
    private static (Scope? Scope, double Value, long Timestamp) prediction;

    private static void StepWithForecast(Binding api, object loop)
    {
        var before = api.Serial.GetValue(loop);
        api.Step.Invoke(loop, [0d]);
        var serial = api.Serial.GetValue(loop);
        if (Equals(before, serial) || RunManager.Instance.DebugOnlyGetState() is not { } state) return;
        pendingForecast = (loop, serial, new Scope(new(state), state.CurrentActIndex, state.TotalFloor, CombatManager.Instance.IsInProgress));
    }

    private static void RememberForecast(Binding api, object loop, JsonObject reply)
    {
        var pending = pendingForecast;
        if (pending.Scope == null || !ReferenceEquals(loop, pending.Loop) || !Equals(api.Serial.GetValue(loop), pending.Serial)) return;
        pendingForecast = default;
        if (RunManager.Instance.DebugOnlyGetState() is not { } state || !pending.Scope.Matches(state) ||
            reply["pwin"] is not JsonValue value || !value.TryGetValue<double>(out double p) || !(p is >= 0 and <= 1)) return;
        prediction = (pending.Scope, p, Environment.TickCount64);
    }

    internal static double? ForecastFor(IRunState state) => prediction.Scope is { } scope && scope.Matches(state)
        && Environment.TickCount64 - prediction.Timestamp < 30000 ? prediction.Value : null;
}
