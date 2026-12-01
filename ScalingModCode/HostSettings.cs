using BaseLib.Abstracts;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Runs;
using ScalingMod.ScalingModCode.Relics;

namespace ScalingMod.ScalingModCode;

/// <summary>
/// In co-op, the host's Mod Config settings apply to everyone: the host sends them when it sets up a run, and clients
/// use them instead of their own. Single player and the host always use the local config.
/// </summary>
public static class HostSettings
{
    public readonly record struct Values(int Starting, int Normal, int Elite, int Boss, int DefenseExponent, int OffenseExponent);

    private static Values? _fromHost;

    /// The settings in effect for the current run, in hundredths.
    public static Values Current => _fromHost ?? Local;

    private static Values Local => new(
        ScalingConfig.ToHundredths(ScalingConfig.StartingScaling),
        ScalingConfig.ToHundredths(ScalingConfig.NormalFightReward),
        ScalingConfig.ToHundredths(ScalingConfig.EliteFightReward),
        ScalingConfig.ToHundredths(ScalingConfig.BossFightReward),
        ScalingConfig.ToHundredths(ScalingConfig.EnemyDefenseExponent),
        ScalingConfig.ToHundredths(ScalingConfig.EnemyOffenseExponent));

    /// Gives every player the Scaling relic at the starting value. Used for single player at run creation, and in
    /// co-op by the host and by clients (with the host's value) so every machine ends up with the same relics.
    public static void ApplyStarting(IEnumerable<Player> players, int starting)
    {
        foreach (Player player in players)
        {
            ScalingRelic? relic = player.GetRelic<ScalingRelic>();
            if (relic == null && starting > 0)
            {
                relic = (ScalingRelic)ModelDb.Relic<ScalingRelic>().ToMutable();
                player.AddRelicInternal(relic, silent: true);
            }
            if (relic != null) relic.Hundredths = starting;
        }
    }

    private static void SendIfHost(INetGameService netService, bool newRun)
    {
        if (netService.Type != NetGameType.Host) return;
        _fromHost = null; // the host always uses its own config, even if it joined someone else's game before
        Values v = Local;
        RunState? state = RunManager.Instance?.DebugOnlyGetState();
        if (newRun && state != null) ApplyStarting(state.Players, v.Starting);
        CustomMessageWrapper.Send(new HostSettingsMessage
        {
            starting = v.Starting, normal = v.Normal, elite = v.Elite, boss = v.Boss,
            defenseExponent = v.DefenseExponent, offenseExponent = v.OffenseExponent, newRun = newRun,
        }, netService);
    }

    public class HostSettingsMessage : ICustomMessage
    {
        public int starting, normal, elite, boss, defenseExponent, offenseExponent;
        public bool newRun;

        public bool ShouldBroadcast => true;

        public void Serialize(PacketWriter writer)
        {
            writer.WriteInt(starting, 32);
            writer.WriteInt(normal, 32);
            writer.WriteInt(elite, 32);
            writer.WriteInt(boss, 32);
            writer.WriteInt(defenseExponent, 32);
            writer.WriteInt(offenseExponent, 32);
            writer.WriteInt(newRun ? 1 : 0, 8);
        }

        public void Deserialize(PacketReader reader)
        {
            starting = reader.ReadInt(32);
            normal = reader.ReadInt(32);
            elite = reader.ReadInt(32);
            boss = reader.ReadInt(32);
            defenseExponent = reader.ReadInt(32);
            offenseExponent = reader.ReadInt(32);
            newRun = reader.ReadInt(8) != 0;
        }

        public void HandleMessage(ulong senderId)
        {
            _fromHost = new Values(starting, normal, elite, boss, defenseExponent, offenseExponent);
            MainFile.Logger.Info($"Using host's Scaling settings: start {starting}, rewards {normal}/{elite}/{boss}, enemy exponents {defenseExponent}/{offenseExponent} (hundredths)");

            // Messages are held until the run has finished setting up, so no fight has happened yet on a new run.
            RunState? state = RunManager.Instance?.DebugOnlyGetState();
            if (newRun && state != null) ApplyStarting(state.Players, starting);
        }
    }

    /// Single-player runs use the local config; forget settings received from a host in an earlier co-op session.
    [HarmonyPatch]
    public static class ClearOnSinglePlayer
    {
        public static IEnumerable<MethodBase> TargetMethods() =>
        [
            AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer)),
            AccessTools.Method(typeof(RunManager), nameof(RunManager.SetUpSavedSingleplayer)),
        ];

        public static void Prefix() => _fromHost = null;
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewMultiplayer))]
    public static class SendOnNewRun
    {
        public static void Postfix(StartRunLobby lobby) => SendIfHost(lobby.NetService, newRun: true);
    }

    [HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedMultiplayer))]
    public static class SendOnLoadedRun
    {
        public static void Postfix(LoadRunLobby lobby, ref Task __result) => __result = SendAfter(__result, lobby.NetService);

        private static async Task SendAfter(Task setup, INetGameService netService)
        {
            await setup;
            SendIfHost(netService, newRun: false);
        }
    }
}
