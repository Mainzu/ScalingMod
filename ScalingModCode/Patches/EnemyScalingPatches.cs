using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.ValueProps;
using static ScalingMod.ScalingModCode.ScalingSettings;

namespace ScalingMod.ScalingModCode.Patches;

/// <summary>
/// Scales enemy combat stats at their source, so each effect is scaled exactly once:
/// base move damage before Strength etc. is added, move block (not block granted by buffs, which are scaled
/// through the buff amount instead), and status amounts as they are applied.
/// Enemy HP is scaled in <see cref="ScaleEnemyHpPatch"/>.
/// </summary>
public static class EnemyScalingPatches
{
    /// Survival statuses on enemies, scaled by e^x. Starts from the powers the game itself scales in multiplayer
    /// (ShouldScaleInMultiplayer), plus damage caps and powers that reduce damage taken by their owner.
    internal static readonly HashSet<Type> DefensivePowers =
    [
        typeof(HardToKillPower), typeof(ColossusPower), typeof(CoveredPower), typeof(GuardedPower),
        typeof(InterceptPower), typeof(SoarPower), typeof(TankPower),
    ];

    /// Offensive statuses on enemies, scaled by 2^(x/2). Powers that add to their owner's damage.
    /// Generators like Ritual are left out: the Strength they grant is scaled when applied.
    internal static readonly HashSet<Type> OffensivePowers =
    [
        typeof(StrengthPower), typeof(VigorPower), typeof(AccuracyPower), typeof(DoubleDamagePower),
        typeof(LethalityPower), typeof(TrackingPower), typeof(ThornsPower),
    ];

    private static bool IsDefensive(PowerModel power) => power.ShouldScaleInMultiplayer || DefensivePowers.Contains(power.GetType());

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
    public static class BaseDamage
    {
        public static void Prefix(IRunState runState, Creature? dealer, ref decimal damage, ValueProp props)
        {
            if (dealer?.Side != CombatSide.Enemy || !props.HasFlag(ValueProp.Move)) return;
            decimal x = EnemyX(runState);
            if (x > 0m) damage *= EnemyOffenseMultiplier(x);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyBlock))]
    public static class MoveBlock
    {
        public static void Prefix(ICombatState combatState, Creature target, ref decimal block, ValueProp props)
        {
            if (target.Side != CombatSide.Enemy || !props.IsPoweredCardOrMonsterMoveBlock()) return;
            decimal x = EnemyX(combatState.RunState);
            if (x > 0m) block *= EnemyDefenseMultiplier(x);
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyPowerAmountReceived))]
    public static class StatusAmount
    {
        public static void Postfix(ICombatState combatState, PowerModel canonicalPower, Creature target, Creature? giver, ref decimal __result)
        {
            decimal x = EnemyX(combatState.RunState);
            if (x <= 0m) return;

            if (TemporaryEffects.Running is { } running)
            {
                // Tender takes 1 Strength and Dexterity per card and gives back the count at end of turn. Scaling
                // both by the same whole number keeps them even; a fractional one would round each card separately.
                if (running == typeof(TenderPower))
                {
                    __result *= Math.Round(EnemyOffenseMultiplier(x), MidpointRounding.AwayFromZero);
                }
                return;
            }

            decimal multiplier = MultiplierFor(canonicalPower, target, giver, __result);
            if (multiplier == 1m) return;
            __result = Math.Round(__result * multiplier, MidpointRounding.AwayFromZero);

            decimal MultiplierFor(PowerModel power, Creature to, Creature? from, decimal amount)
            {
                // Enemies gaining buffs, and enemies taking their own buffs away again (Spiny Toad adds 5 Thorns,
                // then removes 5): scaling both sides keeps the pair even. Negative amounts from anyone else
                // (e.g. the player removing Strength) are left alone.
                if (to.Side == CombatSide.Enemy && (amount > 0m || from == to))
                {
                    if (IsDefensive(power)) return EnemyDefenseMultiplier(x);
                    if (OffensivePowers.Contains(power.GetType())) return EnemyOffenseMultiplier(x);
                    return 1m;
                }
                // Enemies weakening players: debuffs, or negative buffs such as Strength loss.
                if (to.Side == CombatSide.Player && from?.Side == CombatSide.Enemy &&
                    (power.Type == PowerType.Debuff || amount < 0m))
                {
                    return EnemyOffenseMultiplier(x);
                }
                return 1m;
            }
        }
    }

    /// <summary>
    /// Powers that add a stat for a while and take it away again later. The amounts they add and take away are
    /// left unscaled, so the pair always cancels; otherwise the scaled half leaves a permanent remainder (an enemy
    /// gets back more Strength than a Strength-down card took, or Tender takes 2 per card and gives back 1).
    /// The temporary power's own amount is still scaled like any other status. Tender is the exception: it is
    /// scaled by a whole number (see <see cref="StatusAmount"/>).
    /// </summary>
    [HarmonyPatch]
    public static class TemporaryEffects
    {
        // The power whose method is running. Flows into the patched async methods' continuations, so applies made
        // after an await are covered too.
        private static readonly AsyncLocal<Type?> Inside = new();

        internal static Type? Running => Inside.Value;

        /// The power methods where vanilla temporary powers add or take away their stat.
        internal static readonly string[] DefaultMethods =
        [
            nameof(PowerModel.BeforeApplied), nameof(PowerModel.AfterPowerAmountChanged),
            nameof(PowerModel.AfterSideTurnEnd), nameof(PowerModel.AfterCardPlayed),
        ];

        private static readonly HashSet<MethodBase> Patched = [];
        private static readonly Harmony RuntimeHarmony = new($"{MainFile.ModId}.TemporaryEffects");

        private static IEnumerable<MethodBase> TargetMethods()
        {
            Type[] powers =
            [
                typeof(TemporaryStrengthPower), typeof(TemporaryDexterityPower), typeof(TemporaryFocusPower),
                typeof(TemporaryThornsPower), typeof(TenderPower),
            ];
            foreach (MethodBase method in powers.SelectMany(power => MethodsOf(power, DefaultMethods)))
            {
                if (Patched.Add(method)) yield return method;
            }
        }

        /// The overrides of the named methods on the power type and its base classes, up to PowerModel.
        private static IEnumerable<MethodBase> MethodsOf(Type power, IEnumerable<string> names)
        {
            for (Type? type = power; type != null && type != typeof(PowerModel); type = type.BaseType)
            {
                foreach (string name in names)
                {
                    if (AccessTools.DeclaredMethod(type, name) is { } method) yield return method;
                }
            }
        }

        /// Patches another mod's power at runtime (see <see cref="ScalingApi.RegisterTemporaryPower"/>).
        internal static void Register(Type power, IEnumerable<string> methodNames)
        {
            lock (Patched)
            {
                foreach (MethodBase method in MethodsOf(power, methodNames).ToList())
                {
                    if (!Patched.Add(method)) continue;
                    RuntimeHarmony.Patch(method,
                        prefix: new HarmonyMethod(AccessTools.Method(typeof(TemporaryEffects), nameof(Prefix))),
                        finalizer: new HarmonyMethod(AccessTools.Method(typeof(TemporaryEffects), nameof(Finalizer))));
                }
            }
        }

        private static void Prefix(MethodBase __originalMethod, out Type? __state)
        {
            __state = Inside.Value;
            Inside.Value = __originalMethod.DeclaringType;
        }

        private static void Finalizer(Type? __state) => Inside.Value = __state;
    }
}
