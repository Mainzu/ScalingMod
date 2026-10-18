using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using ScalingMod.ScalingModCode.Relics;

namespace ScalingMod.ScalingModCode.Patches;

/// <summary>
/// Gives the player the Scaling relic at the configured starting value when a new single-player run is created.
/// In co-op the host's value is applied instead, on every machine (see <see cref="HostSettings"/>).
/// </summary>
[HarmonyPatch(typeof(RunState), nameof(RunState.CreateForNewRun))]
public static class StartingScalingPatch
{
    public static void Postfix(IReadOnlyList<Player> players)
    {
        if (players.Count > 1) return;
        HostSettings.ApplyStarting(players, ScalingConfig.ToHundredths(ScalingConfig.StartingScaling));
    }
}
