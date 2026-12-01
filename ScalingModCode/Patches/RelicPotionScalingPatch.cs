using System.Collections.Concurrent;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using ScalingMod.ScalingModCode.Relics;

namespace ScalingMod.ScalingModCode.Patches;

/// <summary>
/// Multiplies the numbers on the player's relics and potions by (1 + x), the same way the RelicUpgrades mod scales
/// relics: by adjusting the DynamicVar values they read when triggering.
/// Gold and max HP vars are excluded because those gains are already scaled where they are received.
/// </summary>
[HarmonyPatch(typeof(DynamicVar), nameof(DynamicVar.BaseValue), MethodType.Getter)]
public static class RelicPotionScalingPatch
{
    private static readonly AccessTools.FieldRef<DynamicVar, AbstractModel?> VarOwner =
        AccessTools.FieldRefAccess<DynamicVar, AbstractModel?>("_owner");
    private static readonly AccessTools.FieldRef<RelicModel, Player?> RelicOwner =
        AccessTools.FieldRefAccess<RelicModel, Player?>("_owner");
    private static readonly AccessTools.FieldRef<PotionModel, Player?> PotionOwner =
        AccessTools.FieldRefAccess<PotionModel, Player?>("_owner");

    /// Relics: block, damage, healing, buffs and debuffs.
    private static readonly HashSet<Type> RelicVarTypes = [typeof(DamageVar), typeof(BlockVar), typeof(HealVar)];

    /// Potions: everything that is an amount of something.
    private static readonly HashSet<Type> PotionVarTypes =
    [
        typeof(DamageVar), typeof(BlockVar), typeof(HealVar), typeof(CardsVar), typeof(EnergyVar),
        typeof(ForgeVar), typeof(SummonVar), typeof(StarsVar), typeof(RepeatVar), typeof(OstyDamageVar),
    ];

    /// How one relic or potion variable scales, instead of the default (reward multiplier for the types above).
    internal enum VarRule
    {
        /// Never scaled, e.g. a threshold rather than an amount.
        Constant,
        /// Scaled by the enemy offense multiplier: measured against enemy damage. Works for any variable type.
        EnemyOffense,
        /// Scaled by the enemy defense multiplier: measured against enemy HP or Block. Works for any variable type.
        EnemyDefense,
    }

    /// Per-variable rules, keyed by the relic or potion type and the variable name (checked in the decompiled relics):
    /// Parrying Shield deals damage if you end the turn with at least 10 Block (a threshold); Lizard Tail and Fake
    /// Lee's Waffle heal a percentage of Max HP (already scaled through Max HP); Beating Remnant caps HP lost per
    /// turn at 20, which should keep pace with enemy damage.
    internal static readonly Dictionary<(Type, string), VarRule> VarRules = new()
    {
        [(typeof(ParryingShield), "Block")] = VarRule.Constant,
        [(typeof(LizardTail), "Heal")] = VarRule.Constant,
        [(typeof(FakeLeesWaffle), "Heal")] = VarRule.Constant,
        [(typeof(BeatingRemnant), "MaxHpLoss")] = VarRule.EnemyOffense,
    };

    private static readonly ConcurrentDictionary<Type, bool> IsPowerVar = new();

    internal static Player? GetOwner(AbstractModel? model) => model switch
    {
        RelicModel relic => RelicOwner(relic),
        PotionModel potion => PotionOwner(potion),
        _ => null,
    };

    internal static bool ScalesVar(AbstractModel? model, DynamicVar variable)
    {
        HashSet<Type>? scaledTypes = model switch
        {
            ScalingRelic => null,
            RelicModel => RelicVarTypes,
            PotionModel => PotionVarTypes,
            _ => null,
        };
        if (scaledTypes == null) return false;
        if (VarRules.TryGetValue((model!.GetType(), variable.Name), out VarRule rule)) return rule != VarRule.Constant;
        Type type = variable.GetType();
        return (scaledTypes.Contains(type) || IsPowerVar.GetOrAdd(type,
            t => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(PowerVar<>)));
    }

    /// Scales a var that <see cref="ScalesVar"/> accepted.
    internal static decimal Scale(AbstractModel model, DynamicVar variable, decimal amount, decimal scaling)
    {
        decimal multiplier = VarRules.GetValueOrDefault((model.GetType(), variable.Name), VarRule.Constant) switch
        {
            VarRule.EnemyOffense => ScalingSettings.EnemyOffenseMultiplier(scaling),
            VarRule.EnemyDefense => ScalingSettings.EnemyDefenseMultiplier(scaling),
            _ => ScalingSettings.RewardMultiplier(scaling),
        };
        return Math.Round(amount * multiplier, MidpointRounding.AwayFromZero);
    }

    public static void Postfix(DynamicVar __instance, ref decimal __result)
    {
        if (__result == 0m) return;

        AbstractModel? model = VarOwner(__instance);
        if (!ScalesVar(model, __instance)) return;

        ScalingRelic? scaling = GetOwner(model)?.GetRelic<ScalingRelic>();
        if (scaling == null || scaling.Hundredths <= 0) return;

        __result = Scale(model!, __instance, __result, scaling.X);
    }
}
