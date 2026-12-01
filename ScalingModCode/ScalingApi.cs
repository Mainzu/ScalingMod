using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using ScalingMod.ScalingModCode;
using ScalingMod.ScalingModCode.Patches;

namespace ScalingMod;

/// <summary>
/// Public API for other mods. Every method takes and returns only game or system types, so a mod can call it
/// through a direct reference or through reflection (as a soft dependency, without requiring Scaling).
/// Register things once, in your mod's initializer. In co-op every player runs the same mods, so registrations
/// are the same on every machine.
/// </summary>
public static class ScalingApi
{
    /// Version of this API. Raised when methods are added; existing ones keep working.
    public const int Version = 1;

    // ---- Reading scaling ----

    /// The party's scaling (x) in this run, e.g. 1.25. 0 when Scaling isn't active.
    public static decimal GetScaling(IRunState runState) => ScalingParty.X(runState);

    /// What enemy damage and offensive statuses are multiplied by right now: 2^(k·x/2).
    public static decimal EnemyOffenseMultiplier(IRunState runState) =>
        ScalingSettings.EnemyOffenseMultiplier(ScalingSettings.EnemyX(runState));

    /// What enemy HP, Block and defensive statuses are multiplied by right now: e^(k·x).
    public static decimal EnemyDefenseMultiplier(IRunState runState) =>
        ScalingSettings.EnemyDefenseMultiplier(ScalingSettings.EnemyX(runState));

    /// What player rewards (gold, max HP gains, relic and potion numbers) are multiplied by right now: 1 + x.
    public static decimal RewardMultiplier(IRunState runState) =>
        ScalingSettings.RewardMultiplier(ScalingParty.X(runState));

    // ---- Powers ----

    /// Amounts of this power that enemies gain are scaled like Strength (enemy offense multiplier).
    /// Use for powers that add to their owner's damage. Don't register generators (like Ritual) whose
    /// generated power is already scaled.
    public static void RegisterOffensivePower(Type powerType)
    {
        RequireSubclass(powerType, typeof(PowerModel));
        EnemyScalingPatches.OffensivePowers.Add(powerType);
    }

    /// Amounts of this power that enemies gain are scaled like Plating (enemy defense multiplier).
    /// Use for powers that keep their owner alive. If a power is registered as both, defensive wins.
    public static void RegisterDefensivePower(Type powerType)
    {
        RequireSubclass(powerType, typeof(PowerModel));
        EnemyScalingPatches.DefensivePowers.Add(powerType);
    }

    /// A power that adds a stat for a while and takes it away again later, like the game's TemporaryStrengthPower.
    /// Whatever its methods apply is left unscaled, so the adding and the taking away always cancel. The power's own
    /// amount is still scaled when it's applied. Without this, the scaled half can leave a permanent remainder.
    /// By default covers BeforeApplied, AfterPowerAmountChanged, AfterSideTurnEnd and AfterCardPlayed, including
    /// overrides on its base classes; pass other method names of the power if it adds or removes elsewhere.
    public static void RegisterTemporaryPower(Type powerType, params string[] methodNames)
    {
        RequireSubclass(powerType, typeof(PowerModel));
        EnemyScalingPatches.TemporaryEffects.Register(powerType,
            methodNames.Length > 0 ? methodNames : EnemyScalingPatches.TemporaryEffects.DefaultMethods);
    }

    // ---- Relic and potion numbers ----
    // The player's relics have their damage, Block and buff/debuff numbers (DamageVar, BlockVar, PowerVar<T>)
    // multiplied by the reward multiplier, and potions nearly every amount. These change that for one variable
    // (by its name, e.g. "Block" or "MaxHpLoss") of one relic or potion type. Tooltips follow. The last call wins.

    /// Never scale this variable: it doesn't depend on scaling, e.g. a threshold like Parrying Shield's
    /// "at least 10 Block".
    public static void RegisterConstantVar(Type relicOrPotionType, string varName) =>
        SetRule(relicOrPotionType, varName, RelicPotionScalingPatch.VarRule.Constant);

    /// Scale this variable by the enemy offense multiplier instead of the reward multiplier, because it's measured
    /// against enemy damage (e.g. Beating Remnant's 20 HP-per-turn cap). Works for any variable type.
    public static void RegisterEnemyOffenseVar(Type relicOrPotionType, string varName) =>
        SetRule(relicOrPotionType, varName, RelicPotionScalingPatch.VarRule.EnemyOffense);

    /// Scale this variable by the enemy defense multiplier instead of the reward multiplier, because it's measured
    /// against enemy HP or Block (e.g. damage to all enemies at the start of combat that should stay the same share
    /// of their HP). Works for any variable type.
    public static void RegisterEnemyDefenseVar(Type relicOrPotionType, string varName) =>
        SetRule(relicOrPotionType, varName, RelicPotionScalingPatch.VarRule.EnemyDefense);

    private static void SetRule(Type type, string varName, RelicPotionScalingPatch.VarRule rule)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(varName);
        if (!type.IsSubclassOf(typeof(RelicModel)) && !type.IsSubclassOf(typeof(PotionModel)))
        {
            throw new ArgumentException($"{type.FullName} is not a RelicModel or PotionModel", nameof(type));
        }
        RelicPotionScalingPatch.VarRules[(type, varName)] = rule;
    }

    private static void RequireSubclass(Type type, Type baseType)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (!type.IsSubclassOf(baseType))
        {
            throw new ArgumentException($"{type.FullName} is not a {baseType.Name}", nameof(type));
        }
    }
}
