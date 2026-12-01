using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes;

namespace ScalingMod.ScalingModCode.Ui;

internal static class ScalingGainFeedback
{
    private const double Duration = 4.5;
    private const double FadeDuration = 0.3;

    private sealed class Popup
    {
        public Label? Label;
        public Tween? Tween;
        public int Bonus;
    }

    private static readonly ConditionalWeakTable<Control, Popup> Popups = new();

    internal static void ShowGold(int bonus) => Show(NRun.Instance?.GlobalUi?.TopBar?.Gold, "%GoldLabel", StsColors.gold, bonus, 32);

    internal static void ShowMaxHp(int bonus) => Show(NRun.Instance?.GlobalUi?.TopBar?.Hp, "%HpLabel", StsColors.red, bonus, 4);

    private static void Show(Control? counter, string labelPath, Color color, int bonus, float gap)
    {
        if (bonus <= 0 || counter == null || !counter.IsVisibleInTree()) return;
        Label? anchor = counter.GetNodeOrNull<Label>(labelPath);
        if (anchor == null) return;

        Popup popup = Popups.GetOrCreateValue(anchor);
        if (popup.Label == null || !GodotObject.IsInstanceValid(popup.Label))
        {
            popup.Bonus = 0;
            popup.Label = new Label { Name = "ScalingGainBonus", MouseFilter = Control.MouseFilterEnum.Ignore };
            popup.Label.AddThemeColorOverride("font_color", color);
            popup.Label.AddThemeColorOverride("font_outline_color", Colors.Black);
            popup.Label.AddThemeConstantOverride("outline_size", 5);
            popup.Label.AddThemeFontOverride("font", anchor.GetThemeFont("font"));
            popup.Label.AddThemeFontSizeOverride("font_size", 20);
            anchor.AddChild(popup.Label);
        }

        popup.Tween?.Kill();
        popup.Bonus += bonus;
        LocString text = new("gameplay_ui", "SCALINGMOD-GAIN_BONUS");
        text.Add("amount", popup.Bonus);
        Label label = popup.Label;
        label.Text = text.GetFormattedText();
        label.ResetSize();
        label.Position = new Vector2((anchor.Size.X - label.Size.X) / 2f, anchor.Size.Y + gap);
        label.Modulate = Colors.White;

        Tween tween = label.CreateTween();
        popup.Tween = tween;
        tween.TweenInterval(Duration - FadeDuration);
        tween.TweenProperty(label, "modulate:a", 0f, FadeDuration);
        tween.Parallel().TweenProperty(label, "position:y", label.Position.Y - 7f, FadeDuration);
        tween.TweenCallback(Callable.From(() =>
        {
            popup.Label = null;
            popup.Tween = null;
            label.QueueFree();
        }));
    }
}
