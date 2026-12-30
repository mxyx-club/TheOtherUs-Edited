namespace TheOtherRoles.Roles.Neutral;

public class Witness
{
    public static PlayerControl Player;
    public static Color color = new Color32(123, 170, 255, byte.MaxValue);
    public static PlayerControl target;
    public static PlayerControl killerTarget;

    public static int markTimer;
    public static int exileToWin;
    public static bool meetingDie;
    public static bool skipMeeting;

    public static Sprite TargetSprite = new ResourceSprite("TargetIcon.png", 150);

    public static int exiledCount;
    public static DateTime startTime;
    public static float timeLeft;
    public static bool endTime;
    public static bool triggerWitnessWin;

    public static void ClearAndReload()
    {
        Player = null;
        target = null;
        killerTarget = null;
        endTime = false;
        triggerWitnessWin = false;
        exiledCount = 0;
        markTimer = CustomOptionHolder.witnessMarkTimer.GetInt() + 8;
        exileToWin = CustomOptionHolder.witnessWinCount.GetInt();
        meetingDie = CustomOptionHolder.witnessMeetingDie.GetBool();
        skipMeeting = CustomOptionHolder.witnessSkipMeeting.GetBool();
    }

    internal static void WitnessReport(byte targetId)
    {
        var target = PlayerById(targetId);
        killerTarget = target;
        if (AmongUsClient.Instance.AmHost)
            GameDataManager.RecordEvent("WitnessAccuse", Player?.PlayerId, targetId == byte.MaxValue ? (byte?)null : targetId, killerTarget?.PlayerId);
    }

    public static PlayerControl DetermineKillerTarget(PlayerControl target)
    {
        if (target.IsDead())
        {
            return PlayerData.GetLastKiller();
        }

        var deadPlayer = PlayerData.AllPlayerData.Values?
            .Where(dp => dp.PlayerId == target.PlayerId && dp.IsDead && dp.KilledBy != null && dp.KilledBy.IsAlive())
            .OrderByDescending(dp => dp.DeathTimer)
            .FirstOrDefault();

        return deadPlayer?.KilledBy ?? PlayerData.GetLastKiller();
    }

    [HarmonyPatch]
    private class Witness_Patch
    {
        private static void MeetingOnClick(PlayerVoteArea pva, MeetingHud __instance)
        {
            if (Gaoler.IsPrisoner(PlayerControl.LocalPlayer))
            {
                foreach (var playerState in __instance.playerStates)
                {
                    var icon = playerState.transform.FindChild("WitnessIcon");
                    if (icon != null) UObject.Destroy(icon.gameObject);
                }
                FastDestroyableSingleton<HudManager>.Instance.Chat.AddChat(PlayerControl.LocalPlayer, "您已被狱卒关押 \n--现在想检举某人可不是时候");
                return;
            }

            if (Player == null) return;
            var Target = PlayerById(pva.TargetPlayerId);

            var writer = StartRPC(PlayerControl.LocalPlayer, CustomRPC.WitnessSetTarget);
            writer.Write(Target.PlayerId);
            writer.EndRPC();
            target = Target;

            foreach (var playerState in __instance.playerStates)
            {
                var icon = playerState.transform.FindChild("WitnessIcon");
                if (icon != null) UObject.Destroy(icon.gameObject);
            }
        }

        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start))]
        [HarmonyPostfix]
        private static void MeetingHudStartPostfix(MeetingHud __instance)
        {
            if (!PlayerControl.LocalPlayer.CanUseMeetingAbility()) return;
            if (PlayerControl.LocalPlayer == Player && PlayerControl.LocalPlayer.IsAlive())
            {
                foreach (var pva in __instance.playerStates)
                {
                    var player = PlayerById(pva.TargetPlayerId);
                    if (player.IsAlive())
                    {
                        GameObject template = pva.Buttons.transform.Find("CancelButton").gameObject;
                        GameObject targetBox = UObject.Instantiate(template, pva.transform);
                        targetBox.name = "WitnessIcon";
                        targetBox.transform.localPosition = new Vector3(1f, 0.03f, -1f);
                        SpriteRenderer renderer = targetBox.GetComponent<SpriteRenderer>();
                        renderer.sprite = TargetSprite;
                        renderer.color = Color.red;
                        PassiveButton button = targetBox.GetComponent<PassiveButton>();
                        button.OnClick.RemoveAllListeners();
                        button.OnClick.AddListener(() => MeetingOnClick(pva, __instance));
                    }
                }
                endTime = false;
                startTime = DateTime.UtcNow;
            }
        }

        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update))]
        [HarmonyPostfix]
        private static void TimeUpdatePostfix(MeetingHud __instance)
        {
            if (Player.IsDead() || endTime || target != null) return;
            timeLeft = markTimer - (float)(DateTime.UtcNow - startTime).TotalSeconds;
            if (timeLeft <= 0)
            {
                foreach (var playerState in __instance.playerStates)
                {
                    var icon = playerState.transform.FindChild("WitnessIcon");
                    if (icon != null) UObject.Destroy(icon.gameObject);
                }
                endTime = true;
            }
        }
    }
}
