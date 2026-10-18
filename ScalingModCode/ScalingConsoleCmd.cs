using System.Globalization;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;

namespace ScalingMod.ScalingModCode;

/// <summary>
/// Dev console command. The game picks up AbstractConsoleCmd subclasses in mods automatically.
/// </summary>
public class ScalingConsoleCmd : AbstractConsoleCmd
{
    private static readonly string[] Actions = ["add", "set", "get"];

    public override string CmdName => "scaling";

    public override string Args => "[add|set|get] <amount:decimal> [delaySeconds:int]";

    public override string Description =>
        "View or change the party's scaling. 'add' works like taking Scaling pickups (milestones trigger), 'set' changes it silently. The optional delay is for testing; in co-op, changes during the delay can land differently per machine.";

    public override bool IsNetworked => true;

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        if (issuingPlayer == null || !RunManager.Instance.IsInProgress)
        {
            return new CmdResult(success: false, "A run does not appear to be in progress");
        }

        string action = args.Length > 0 ? args[0].ToLowerInvariant() : "get";
        if (action == "get")
        {
            return new CmdResult(success: true, $"Party scaling is {ScalingParty.X(issuingPlayer.RunState):0.00}");
        }
        if (action is not ("add" or "set"))
        {
            return new CmdResult(success: false, $"Unknown action '{args[0]}'. Use add, set or get.");
        }
        if (args.Length < 2 || !decimal.TryParse(args[1], NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount))
        {
            return new CmdResult(success: false, "Second argument must be a number, e.g. 'scaling add 0.25'.");
        }

        int hundredths = (int)Math.Round(amount * 100m);
        // Optional delay, e.g. to close the console and hover a reward before the change lands.
        int delay = args.Length >= 3 && int.TryParse(args[2], out int seconds) ? Math.Max(0, seconds) : 0;
        string when = delay > 0 ? $" in {delay}s" : "";
        return new CmdResult(Apply(issuingPlayer, action, hundredths, delay), success: true, $"Scaling {action} {amount}{when}");
    }

    private static async Task Apply(Player player, string action, int hundredths, int delaySeconds)
    {
        if (delaySeconds > 0) await Task.Delay(delaySeconds * 1000);
        // Worked out after the delay, so pickups taken during it aren't lost.
        int current = ScalingParty.Hundredths(player.RunState);
        int target = Math.Max(0, action == "add" ? current + hundredths : hundredths);
        if (action == "add" && target > current) await ScalingParty.Gain(player.RunState, target - current);
        else await ScalingParty.Set(player.RunState, target);
    }

    public override CompletionResult GetArgumentCompletions(Player? player, string[] args)
    {
        if (args.Length <= 1)
        {
            return CompleteArgument(Actions, [], args.Length == 1 ? args[0] : "");
        }
        return base.GetArgumentCompletions(player, args);
    }
}
