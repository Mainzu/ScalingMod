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
        await EnsureRelics(runState);

        // Raise every relic in one go, with no await in between: other players' actions (which can run whenever their
        // network message arrives) must see the same value on every machine. Milestone effects can await (popups,
        // card choices), so they run afterwards.
        var milestones = new List<(ScalingRelic Relic, int From, int To)>();
        foreach (var player in runState.Players)
        {
            ScalingRelic relic = player.GetRelic<ScalingRelic>()!;
            if (target <= relic.Hundredths) continue;
            milestones.Add((relic, relic.Hundredths / 100, target / 100));
            relic.Hundredths = target;
            relic.Flash();
        }
        ScalingTips.RefreshRewardPreview();

        foreach (var (relic, from, to) in milestones)
        {
            await relic.RunMilestones(from, to);
        }
    }

    /// Sets the party total directly, without milestone effects.
    public static async Task Set(IRunState runState, int hundredths)
    {
        await EnsureRelics(runState);
        foreach (var player in runState.Players)
        {
            player.GetRelic<ScalingRelic>()!.Hundredths = hundredths;
        }
        ScalingTips.RefreshRewardPreview();
    }

    /// Gives the Scaling relic to players who don't have it yet, before any value changes.
    private static async Task EnsureRelics(IRunState runState)
    {
        foreach (var player in runState.Players)
        {
            if (player.GetRelic<ScalingRelic>() == null) await RelicCmd.Obtain<ScalingRelic>(player);
        }
    }
}
