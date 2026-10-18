using BaseLib.Abstracts;
using BaseLib.Patches.Content;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Saves.Runs;
using ScalingMod.ScalingModCode.Extensions;
using ScalingMod.ScalingModCode.Relics;
using ScalingMod.ScalingModCode.Ui;

namespace ScalingMod.ScalingModCode.Rewards;

/// <summary>
/// Optional combat reward. Taking it raises the party's scaling (see <see cref="ScalingParty"/>).
/// </summary>
public sealed class ScalingReward : CustomReward
{
    [CustomEnum]
    public static RewardType Scaling;

    /// How much x this reward adds, in hundredths.
    public int Hundredths { get; }

    public ScalingReward(Player player, int hundredths) : base(player)
    {
        Hundredths = hundredths;
    }

    protected override RewardType RewardType => Scaling;

    public override LocString Description
    {
        get
        {
            LocString loc = GetLoc();
            loc.Add("amount", Hundredths / 100m);
            return loc;
        }
    }

    public override bool IsPopulated => true;

    // Hover preview: what taking this pickup changes. Recomputed on each hover, so it stays right after taking another.
    protected override IEnumerable<IHoverTip> ExtraHoverTips => ScalingConfig.ShowRewardPreview
        ? [ScalingTips.RewardPreview(ScalingParty.Hundredths(Player.RunState), Hundredths)]
        : [];

    protected override string IconPath => "scaling_relic.png".RelicImagePath();

    public override CreateRewardFromSave<CustomReward> DeserializeMethod => CreateFromSerializable;

    // The amount is stored in the vanilla GoldAmount field, like BaseLib's own custom rewards do.
    public override SerializableReward ToSerializable() => new()
    {
        RewardType = Scaling,
        GoldAmount = Hundredths,
    };

    public static ScalingReward CreateFromSerializable(SerializableReward save, Player player) => new(player, save.GoldAmount);

    public override void Populate()
    {
    }

    protected override async Task<bool> OnSelect()
    {
        await ScalingParty.Gain(Player.RunState, Hundredths);
        MainFile.Logger.Info($"Player {Player.NetId} took Scaling, party scaling is now {ScalingParty.X(Player.RunState)}");
        return true;
    }

    public override void MarkContentAsSeen()
    {
    }
}
