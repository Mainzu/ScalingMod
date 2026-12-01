using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using ScalingMod.ScalingModCode.Relics;
using ScalingMod.ScalingModCode.Ui;

namespace ScalingMod.ScalingModCode.Patches;

/// <summary>
/// Multiplies the player's max HP gains by (1 + x). The game has no hook for this, so CreatureCmd.GainMaxHp is patched.
/// </summary>
[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.GainMaxHp))]
public static class ScaleMaxHpGainPatch
{
    public static void Prefix(Creature creature, ref decimal amount, out int? __state)
    {
        __state = null;
        ScalingRelic? relic = creature.Player?.GetRelic<ScalingRelic>();
        if (relic == null || relic.Hundredths <= 0) return;

        decimal scaled = Math.Round(amount * ScalingSettings.RewardMultiplier(relic.X));
        if (LocalContext.IsMe(creature.Player) && (int)scaled > (int)amount)
        {
            __state = creature.MaxHp + (int)amount;
        }
        amount = scaled;
    }

    // GainMaxHp sets the new maximum before awaiting the accompanying heal.
    public static void Postfix(Creature creature, int? __state)
    {
        if (__state.HasValue) ScalingGainFeedback.ShowMaxHp(creature.MaxHp - __state.Value);
    }
}
