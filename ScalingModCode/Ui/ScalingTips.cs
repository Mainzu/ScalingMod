using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using ScalingMod.ScalingModCode.Rewards;
using ScalingMod.ScalingModCode.Extensions;

namespace ScalingMod.ScalingModCode.Ui;

/// <summary>
/// Hover tooltips that show what Scaling does where it matters: on each scaled enemy, and on the reward before
/// picking it up. Purely visual; nothing here changes gameplay.
/// </summary>
public static class ScalingTips
{
    private const string Table = "gameplay_ui";

    // Fetched through the game's asset cache every time, never cached here: the game frees textures between scenes,
    // and handing a freed texture to a tooltip throws mid-layout (tooltips then render in the top-left corner).
    private static Texture2D Icon => PreloadManager.Cache.GetCompressedTexture2D("scaling_relic.png".RelicImagePath());

    /// Tooltip for an enemy scaled by x.
    public static IHoverTip Enemy(decimal x)
    {
        LocString title = Loc("ENEMY_TIP.title");
        LocString description = Loc("ENEMY_TIP.description");
        AddValues(title, x, "");
        AddValues(description, x, "");
        return new HoverTip(title, description, Icon);
    }

    /// Tooltip on the Scaling reward: current values and the values after taking it.
    public static IHoverTip RewardPreview(int beforeHundredths, int gainHundredths)
    {
        decimal before = beforeHundredths / 100m;
        decimal after = (beforeHundredths + gainHundredths) / 100m;

        LocString description = Loc("REWARD_TIP.description");
        AddValues(description, before, "Before");
        AddValues(description, after, "After");

        int milestone = (beforeHundredths + gainHundredths) / 100;
        string milestoneText = "";
        if (milestone > beforeHundredths / 100)
        {
            LocString note = Loc("REWARD_TIP.milestone");
            note.Add("level", milestone);
            milestoneText = "\n\n" + note.GetFormattedText();
        }
        description.Add("Milestone", milestoneText);

        return new HoverTip(Loc("REWARD_TIP.title"), description, Icon);
    }

    private static void AddValues(LocString loc, decimal x, string suffix)
    {
        foreach ((string name, string value) in ScalingSettings.DescriptionValues(x))
        {
            loc.Add(name + suffix, value);
        }
    }

    private static LocString Loc(string key) => new(Table, $"{MainFile.ModId.ToUpperInvariant()}-{key}");

    /// The Scaling reward button currently hovered, so its preview can be rebuilt when the party total changes
    /// (e.g. a teammate takes a boss pickup while you're still hovering yours).
    private static NRewardButton? _hoveredReward;

    /// Rebuilds the hovered Scaling reward's preview the same way NRewardButton.OnFocus shows it.
    public static void RefreshRewardPreview()
    {
        NRewardButton? button = _hoveredReward;
        if (button == null || !GodotObject.IsInstanceValid(button) || !button.IsInsideTree() || button.Reward == null) return;

        NHoverTipSet.Remove(button);
        NHoverTipSet? tips = NHoverTipSet.CreateAndShow(button, button.Reward.HoverTips);
        tips?.SetGlobalPosition(button.GlobalPosition + Vector2.Left * 45f);
        tips?.SetAlignment(button, HoverTipAlignment.Left);
    }

    [HarmonyPatch(typeof(NRewardButton), "OnFocus")]
    public static class TrackHover
    {
        public static void Postfix(NRewardButton __instance)
        {
            if (__instance.Reward is ScalingReward) _hoveredReward = __instance;
        }
    }

    [HarmonyPatch(typeof(NRewardButton), "OnUnfocus")]
    public static class TrackUnhover
    {
        public static void Postfix(NRewardButton __instance)
        {
            if (_hoveredReward == __instance) _hoveredReward = null;
        }
    }

    /// Adds the Scaling tooltip to enemies' hover tips (shown with their intents and statuses).
    [HarmonyPatch(typeof(Creature), nameof(Creature.HoverTips), MethodType.Getter)]
    public static class EnemyHoverTips
    {
        public static void Postfix(Creature __instance, ref IEnumerable<IHoverTip> __result)
        {
            if (!ScalingConfig.ShowEnemyTooltip || __instance.Side != CombatSide.Enemy || __instance.CombatState == null) return;

            decimal x = ScalingSettings.EnemyX(__instance.CombatState.RunState);
            if (x <= 0m) return;
            __result = __result.Append(Enemy(x)).ToList();
        }
    }
}
