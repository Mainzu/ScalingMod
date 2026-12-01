using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using ScalingMod.ScalingModCode.Relics;

namespace ScalingMod.ScalingModCode.Patches;

[HarmonyPatch]
internal static class RelicPotionDescriptionPatch
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        yield return AccessTools.PropertyGetter(typeof(RelicModel), nameof(RelicModel.DynamicDescription));
        yield return AccessTools.PropertyGetter(typeof(RelicModel), nameof(RelicModel.DynamicEventDescription));
        yield return AccessTools.PropertyGetter(typeof(RelicModel), "AdditionalRestSiteHealText");
        yield return AccessTools.PropertyGetter(typeof(PotionModel), nameof(PotionModel.DynamicDescription));
    }

    private static void Postfix(AbstractModel __instance, LocString? __result)
    {
        if (__result == null || !__instance.IsMutable || __instance is ScalingRelic) return;

        Player? owner = RelicPotionScalingPatch.GetOwner(__instance);
        Player? recipient = owner;
        // The Potion Lab also uses unowned, mutable potions while the run is paused.
        if (recipient == null && RunManager.Instance is { IsPaused: false } manager && manager.DebugOnlyGetState() is { } run)
        {
            recipient = LocalContext.GetMe(run.Players);
        }
        if (recipient?.GetRelic<ScalingRelic>() is not { Hundredths: > 0 } scaling) return;

        IEnumerable<DynamicVar> variables = __instance switch
        {
            RelicModel relic => relic.DynamicVars.Values,
            PotionModel potion => potion.DynamicVars.Values,
            _ => [],
        };
        foreach (DynamicVar variable in variables)
        {
            if (!RelicPotionScalingPatch.ScalesVar(__instance, variable)
                || !__result.Variables.TryGetValue(variable.Name, out object? localized) || localized != variable) continue;

            decimal amount = variable.BaseValue;
            if (owner == null) amount = RelicPotionScalingPatch.Scale(__instance, variable, amount, scaling.X);
            if (amount == variable.PreviewValue) continue;

            // Keep the dynamic variable's formatting and leave the live relic values alone.
            DynamicVar preview = variable.Clone();
            preview.EnchantedValue = amount;
            preview.PreviewValue = amount;
            __result.Add(preview);
        }
    }
}
