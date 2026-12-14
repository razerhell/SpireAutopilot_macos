using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Runs;

namespace SpireAutopilot;

public partial class AutopilotHost
{
    private double nextForecast;
    private bool forecastWarning;

    private void UpdateForecast()
    {
        if (exiting || clock < nextForecast) return;
        nextForecast = clock + .5;
        try
        {
            if (!config.ShowForecast || !game.RunActive || game.RunFinished ||
                RunManager.Instance.DebugOnlyGetState() is not { Players.Count: 1, GameMode: GameMode.Standard or GameMode.Dread } state ||
                LocalContext.GetMe(state) is not { Creature.IsAlive: true } me || me.Creature.MaxHp <= 0)
            {
                panel.SetForecast("");
                return;
            }
            if (RunManager.Instance.IsChangingRooms || SpireAdvisorBridge.ForecastFor(state) is not double pwin)
            {
                panel.SetForecast("");
                return;
            }
            string prefix = game.RunIdentity is { } id && MischiefUsed(id) ? "辅助局 · " : "";
            panel.SetForecast(prefix + $"预测当前胜率  {pwin * 100:0.0}%");
        }
        catch (Exception e)
        {
            if (!forecastWarning) GD.PrintErr("[SpireAutopilot] Forecast: " + e.GetType().Name);
            forecastWarning = true;
            nextForecast = clock + 3;
            panel.SetForecast("");
        }
    }
}
