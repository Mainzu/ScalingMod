using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using ScalingMod.ScalingModCode.Ui;

namespace ScalingMod.ScalingModCode.Patches;

[HarmonyPatch(typeof(PlayerCmd), nameof(PlayerCmd.GainGold))]
internal static class GoldGainFeedbackPatch
{
    private sealed class Gain(Player player, Gain? previous)
    {
        public Player Player { get; } = player;
        public int StartingGold { get; } = player.Gold;
        public Gain? Previous { get; } = previous;
        public int Bonus;
    }

    [ThreadStatic]
    private static Gain? _current;

    private static void Prefix(Player player, out Gain? __state)
    {
        __state = LocalContext.IsMe(player) ? new Gain(player, _current) : null;
        if (__state != null) _current = __state;
    }

    // GainGold runs its gold modifiers synchronously before the first await. Capture only Scaling's contribution.
    internal static void Record(Player player, decimal before, decimal after)
    {
        if (_current?.Player == player && after > before)
        {
            _current.Bonus += (int)after - (int)before;
        }
    }

    private static void Postfix(Gain? __state, ref Task __result)
    {
        if (__state == null) return;
        _current = __state.Previous;
        if (__state.Bonus > 0) __result = ShowAfterGain(__result, __state);
    }

    private static async Task ShowAfterGain(Task original, Gain gain)
    {
        await original;
        ScalingGainFeedback.ShowGold(Math.Min(gain.Bonus, gain.Player.Gold - gain.StartingGold));
    }
}
