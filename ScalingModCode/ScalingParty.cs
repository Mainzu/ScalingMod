using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Runs;
using ScalingMod.ScalingModCode.Relics;
using ScalingMod.ScalingModCode.Ui;

namespace ScalingMod.ScalingModCode;

/// <summary>
/// Scaling is one value shared by the whole party. Every player has a Scaling relic holding that value; any player's
/// pickup raises it for everyone, so enemies and rewards follow the same number for all players.
/// </summary>
public static class ScalingParty
{
    /// The party's scaling in hundredths. Taking the highest relic keeps old saves (per-player values) working.
    public static int Hundredths(IRunState runState) =>
        runState.Players.Count == 0 ? 0 : runState.Players.Max(p => p.GetRelic<ScalingRelic>()?.Hundredths ?? 0);

    public static decimal X(IRunState runState) => Hundredths(runState) / 100m;

    /// Raises the party total. Each player's relic runs its own milestones (relic pickups repeat, popups for the local player).
    public static async Task Gain(IRunState runState, int hundredths)
    {
        int target = Hundredths(runState) + hundredths;
        foreach (var player in runState.Players)
        {
            ScalingRelic relic = player.GetRelic<ScalingRelic>() ?? await RelicCmd.Obtain<ScalingRelic>(player);
            if (target > relic.Hundredths) await relic.Gain(target - relic.Hundredths);
        }
        ScalingTips.RefreshRewardPreview();
    }

    /// Sets the party total directly, without milestone effects.
    public static async Task Set(IRunState runState, int hundredths)
    {
        foreach (var player in runState.Players)
        {
            ScalingRelic relic = player.GetRelic<ScalingRelic>() ?? await RelicCmd.Obtain<ScalingRelic>(player);
            relic.Hundredths = hundredths;
        }
        ScalingTips.RefreshRewardPreview();
    }
}
