using TheOtherRoles.Attributes;

namespace TheOtherRoles.Modules;

public class PlayerData
{
    public static PlayerData LocalData { get => field ??= GetPlayerData(LocalPlayer); private set; }
    public static PlayerControl LocalPlayer { get; private set; }
    public static Dictionary<byte, PlayerData> AllPlayerData { get; private set; } = new();

    public PlayerControl Player { get; private set; }
    public byte PlayerId { get; private set; }
    public bool IsDead => Player.IsDead();
    public int KillCount => GetKillCount(Player);
    public bool IsWinner;
    public bool IsDisconnected;

    public RoleInfo RoleInfo;
    public RoleType RoleType = RoleType.Error;
    public List<RoleId> RoleHistory = new();
    public RoleId MainRole = RoleId.DefaultRole;
    public RoleId OriginRole = RoleId.DefaultRole;
    public List<RoleId> Modifiers = new();
    public RoleId? GhostRole;
    public Tuple<int, int> TaskCount;

    public string PlayerName { get; }
    public string FriendCode { get; set; }
    public string ColorName { get; set; }

    public CustomDeathReason DeathReason { get; private set; } = CustomDeathReason.Null;
    public DateTime DeathTimer { get; private set; } = DateTime.MinValue;
    public PlayerControl KilledBy { get; private set; }

    public readonly List<DeathRecord> DeathHistory = new();

    public int ColorId => Player.CurrentOutfit.ColorId;
    public string HatId => Player.CurrentOutfit.HatId;
    public string SkinId => Player.CurrentOutfit.SkinId;
    public string VisorId => Player.CurrentOutfit.VisorId;
    public string NamePlateId => Player.CurrentOutfit.NamePlateId;
    public string PetId => Player.CurrentOutfit.PetId;

    public PlayerData(PlayerControl player)
    {
        Player = player;
        PlayerId = player.PlayerId;
        PlayerName = player.Data.PlayerName;
        FriendCode = player.Data.FriendCode;
        ColorName = player.Data.ColorName;
        AllPlayerData[player.PlayerId] = this;
    }

    public static PlayerData GetPlayerData(PlayerControl player)
    {
        if (player?.Data == null) return null;
        if (!AllPlayerData.TryGetValue(player.PlayerId, out var data))
        {
            data = new PlayerData(player);
        }
        return data;
    }

    public static PlayerData GetPlayerData(string name)
    {
        if (name.IsNullOrWhiteSpace()) return null;
        return AllPlayerData.Values.FirstOrDefault(data => data.PlayerName.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    [OnGameStart(-40)]
    public static void Init()
    {
        AllPlayerData.Clear();

        var code = EOSManager.Instance?.FriendCode ?? "";

        foreach (var player in PlayerControl.AllPlayerControls.GetFastEnumerator())
        {
            var data = new PlayerData(player);
        }

        LocalData = AllPlayerData[PlayerControl.LocalPlayer.PlayerId];
        LocalPlayer = PlayerControl.LocalPlayer;

        _ = new LateTask(() =>
        {
            if (ModOption.uploadGameData)
            {
                var writer = StartRPC(CustomRPC.ShareFriendCode);
                writer.Write(PlayerControl.LocalPlayer.PlayerId);
                writer.Write(code);
                writer.EndRPC();
                GameDataManager.Instance.ShareFriendCode(PlayerControl.LocalPlayer.PlayerId, code);
            }
        }, 1f, "ShareFriendCode");

    }

    public static int GetKillCount(PlayerControl killer)
    {
        if (killer == null) return 0;

        return AllPlayerData.Values.Sum(data =>
            data.DeathHistory.Count(r => r.Killer == killer && r.Killer != data.Player));
    }

    public static PlayerControl GetLastKiller()
    {
        var data = AllPlayerData.Values
            .Where(x => x.IsDead && x.Player != x.KilledBy && x.KilledBy.IsAlive())?
            .OrderByDescending(dp => dp.DeathTimer)?
            .FirstOrDefault();
        return data?.KilledBy;
    }

    public static void SetDeathReason(PlayerControl player, CustomDeathReason deathReason, PlayerControl killer = null)
    {
        if (player.IsAlive()) return;
        if (!AllPlayerData.TryGetValue(player.PlayerId, out var data)) return;

        var timestamp = DateTime.UtcNow;

        var record = new DeathRecord(data.Player, deathReason, timestamp, killer);

        // MurderPlayer's Harmony postfix records the death before callers can
        // replace the generic reason with a role-specific one. Treat that
        // second call as an update to the same death instead of another kill.
        // ClearDeathReason resets DeathReason on revive, so a later death still
        // appends a new history entry.
        var isNewDeath = data.DeathReason == CustomDeathReason.Null || data.DeathHistory.Count == 0;
        if (isNewDeath)
            data.DeathHistory.Add(record);
        else
            data.DeathHistory[^1] = record;

        data.DeathReason = deathReason;
        data.DeathTimer = timestamp;
        data.KilledBy = killer;

        if (AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost)
        {
            var killerId = killer == null || killer == player ? (byte?)null : killer.PlayerId;
            if (isNewDeath)
            {
                GameDataManager.RecordEvent("PlayerDied", player.PlayerId, killerId);
            }
            else if (killerId.HasValue && (DateTime.UtcNow - data.DeathHistory[^1].Timestamp).TotalSeconds < 2)
            {
                // Second SetDeathReason right after the first refines the same death's killer
                // instead of appending a duplicate PlayerDied.
                var eventLog = GameDataManager.Instance.EventLog;
                for (var i = eventLog.Count - 1; i >= 0; i--)
                {
                    var ev = eventLog[i];
                    if (ev.EventType == "PlayerDied" && ev.SourcePlayerId == player.PlayerId)
                    {
                        ev.TargetPlayerId = killerId;
                        break;
                    }
                }
            }
        }
    }

    public static void ClearDeathReason(PlayerControl player)
    {
        if (!AllPlayerData.TryGetValue(player.PlayerId, out var data)) return;
        data.DeathReason = CustomDeathReason.Null;
        data.DeathTimer = DateTime.MinValue;
        data.KilledBy = null;
    }

    public static void RpcSetDeathReason(PlayerControl player, CustomDeathReason deathReason, PlayerControl killer)
    {
        var killerId = killer == null ? byte.MaxValue : killer.PlayerId;
        var writer = StartRPC(CustomRPC.ShareDeathReasonAndKiller);
        writer.Write(player.PlayerId);
        writer.Write((byte)deathReason);
        writer.Write(killerId);
        writer.EndRPC();
        SetDeathReason(player, deathReason, killer);
    }

}

public enum CustomDeathReason
{
    Null,

    HostKill,
    Exile,
    Kill,
    Disconnect,
    GuessFail,
    GuessSuccess,
    Shift,
    LawyerSuicide,
    LoverSuicide,
    WitchExile,
    Bomb,
    Veteran,
    LoveStolen,
    Loneliness,
    Arson,
    FakeSK,
    SheriffKill,
    SheriffSuicide,
    SheriffMisfire,
    Suicide,
    BombVictim,
    Eaten,
    Jailed,
    AvengerFail,
    Poverty,
    Dreamcrush,
    Dreamlink
}

public readonly struct DeathRecord
{
    public PlayerControl Victim { get; }
    public CustomDeathReason Reason { get; }
    public DateTime Timestamp { get; }
    public PlayerControl Killer { get; }

    public DeathRecord(PlayerControl victim, CustomDeathReason reason, DateTime timestamp, PlayerControl killer)
    {
        Victim = victim;
        Reason = reason;
        Timestamp = timestamp;
        Killer = killer;
    }
}
