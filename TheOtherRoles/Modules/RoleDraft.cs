using BepInEx.Unity.IL2CPP.Utils.Collections;
using MoreLinq;
using TheOtherRoles.Attributes;
using TheOtherRoles.Mode;
using static TheOtherRoles.Patches.RoleManagerSelectRolesPatch;

namespace TheOtherRoles.Modules;

[HarmonyPatch]
internal class RoleDraft
{
    public static bool isEnabled => CustomOptionHolder.isDraftMode.GetBool() && (ModOption.GameMode is CustomGameModes.Classic or CustomGameModes.Anonymous);
    public static bool isRunning;

    public static List<byte> pickOrder = new();
    public static bool picked;
    public static float timer;
    private static List<Component> buttons = new();
    private static TextMeshPro feedText;
    public static List<byte> alreadyPicked = new();
    private static Dictionary<byte, byte> playerRoles = new();
    private static int initialPickCount;

    private static readonly SimpleTable _pickTable = new SimpleTable()
        .AddColumn(alignment: SimpleTable.Alignment.Right)
        .AddColumn(manualWidth: 20);

    private static Sprite CrewmatePick = new ResourceSprite("RoleDraft.Crewmate.png");
    private static Sprite ImpostorPick = new ResourceSprite("RoleDraft.Impostor.png");
    private static Sprite NeutralPick = new ResourceSprite("RoleDraft.Neutral.png");
    private static Sprite RandomPick = new ResourceSprite("RoleDraft.Random.png");

    [HarmonyPatch(typeof(IntroCutscene), nameof(IntroCutscene.ShowTeam))]
    private class ShowRolePatch
    {
        [HarmonyPostfix]
        public static void ShowTeamPostfix(IntroCutscene __instance, ref Il2CppSystem.Collections.IEnumerator __result)
        {
            if (!isEnabled) return;
            var newEnumerator = new PatchedEnumerator()
            {
                enumerator = __result.WrapToManaged(),
                Postfix = CoSelectRoles(__instance)
            };
            __result = newEnumerator.GetEnumerator().WrapToIl2Cpp();
        }
    }

    public static IEnumerator CoSelectRoles(IntroCutscene __instance)
    {
        isRunning = true;

        // SoundEffectsManager.play("draft",  volume: 1f, true, true);
        bool playedAlert = false;
        feedText = UObject.Instantiate(__instance.TeamTitle, __instance.transform);
        var aspectPosition = feedText.gameObject.AddComponent<AspectPosition>();
        aspectPosition.Alignment = AspectPosition.EdgeAlignments.LeftTop;
        aspectPosition.DistanceFromEdge = new Vector2(1.62f, 1.2f);
        aspectPosition.AdjustPosition();
        feedText.transform.localScale = new Vector3(0.6f, 0.6f, 1);
        feedText.name = "FeedText";
        feedText.transform.position += new Vector3(0f, 0.6f);
        feedText.text = GetString("RoleDraft.FeedText");
        feedText.alignment = TextAlignmentOptions.TopLeft;
        feedText.autoSizeTextContainer = true;
        feedText.fontSize = 3f;
        feedText.enableAutoSizing = false;
        __instance.TeamTitle.transform.localPosition = __instance.TeamTitle.transform.localPosition + new Vector3(1f, 0f);
        __instance.TeamTitle.text = "Currently Picking:";
        __instance.BackgroundBar.enabled = false;
        __instance.TeamTitle.transform.localScale = new Vector3(0.25f, 0.25f, 1f);
        __instance.TeamTitle.autoSizeTextContainer = true;
        __instance.TeamTitle.enableAutoSizing = false;
        __instance.TeamTitle.fontSize = 5;
        __instance.TeamTitle.alignment = TextAlignmentOptions.Top;
        __instance.ImpostorText.gameObject.SetActive(false);
        GameObject.Find("BackgroundLayer")?.SetActive(false);
        foreach (var player in UObject.FindObjectsOfType<PoolablePlayer>())
        {
            if (player.name.Contains("Dummy"))
            {
                player.gameObject.SetActive(false);
            }
        }
        __instance.FrontMost.gameObject.SetActive(false);

        var chat = HudManager.Instance.Chat;
        if (chat != null)
        {
            var pos = chat.transform.localPosition;
            chat.transform.localPosition = new Vector3(pos.x, pos.y, -330f);
        }

        bool scrollEnabled = PlayerControl.AllPlayerControls.Count >= 14;
        int extraPlayers = Mathf.Max(0, PlayerControl.AllPlayerControls.Count - 14);
        float baseFeedY = feedText.transform.localPosition.y;
        float scrollOffsetY = 0f;
        const float scrollSpeed = 8f;

        if (AmongUsClient.Instance.AmHost)
        {
            sendPickOrder();
        }

        while (pickOrder.Count == 0)
        {
            yield return null;
        }

        var roleData = getRoleAssignmentData();
        roleData.crewSettings.Add((byte)RoleId.Sheriff, CustomOptionHolder.sheriffSpawnRate.GetSelection());
        if (CustomOptionHolder.sheriffSpawnRate.GetSelection() > 0)
            roleData.crewSettings.Add((byte)RoleId.Deputy, CustomOptionHolder.deputySpawnRate.GetSelection());

        while (pickOrder.Count > 0 && isRunning)
        {
            UpdateBlockedRoleIds();
            picked = false;
            timer = 0;
            float maxTimer = CustomOptionHolder.draftModeTimeToChoose.GetFloat();
            string playerText = "";
            List<RoleInfo> availablePool = new();

            while (!picked && isRunning)
            {
                if (pickOrder.Count == 0) break;

                timer += Time.deltaTime;
                bool isMyTurn = PlayerControl.LocalPlayer.PlayerId == pickOrder[0];
                if (isMyTurn)
                {
                    if (!playedAlert)
                    {
                        playedAlert = true;
                        SoundManager.Instance.PlaySound(ShipStatus.Instance.SabotageSound, false, 1f, null);
                    }

                    HudManager.Instance.FullScreen.color = GetAlertFlashColor(timer);
                    GameObject.Find("BackgroundLayer")?.SetActive(false);
                    playerText = Cs(timer % 1f > 0.5f ? Color.red : Color.yellow, "RoleDraft.You".Translate());

                    if (buttons.Count == 0)
                    {
                        CreatePickButtons(__instance, GetAvailableRoles(roleData), out availablePool);
                    }

                    if (timer >= maxTimer)
                        sendPick((byte)availablePool.Random().roleId, SelectFlags.Random);
                }
                else
                {
                    destroyPickButtons();
                    HudManager.Instance.FullScreen.color = Color.black;
                    int currentPick = Mathf.Clamp(initialPickCount - pickOrder.Count + 1, 1, Mathf.Max(1, initialPickCount));
                    playerText = string.Format(GetString("RoleDraft.PlayerText"), currentPick);
                }

                __instance.TeamTitle.text = string.Format(GetString("RoleDraft.TeamTitle1"), playerText);
                int waitMore = pickOrder.IndexOf(PlayerControl.LocalPlayer.PlayerId);

                if (waitMore > 0)
                    __instance.TeamTitle.text += string.Format(GetString("RoleDraft.TeamTitle2"), waitMore);

                __instance.TeamTitle.text += string.Format(GetString("RoleDraft.TeamTitle3"), (int)(maxTimer + 1 - timer));

                if (scrollEnabled)
                {
                    float scroll = -Input.mouseScrollDelta.y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        float offset = scroll * scrollSpeed * Time.deltaTime;
                        scrollOffsetY = Mathf.Clamp(scrollOffsetY + offset, 0f, extraPlayers * 0.66f);
                        var fp = feedText.transform.localPosition;
                        feedText.transform.localPosition = new Vector3(fp.x, baseFeedY + scrollOffsetY, fp.z);
                    }
                }

                yield return null;
            }

            if (!isRunning) break;
            destroyPickButtons();
        }

        HudManager.Instance.FullScreen.color = Color.black;
        __instance.FrontMost.gameObject.SetActive(true);
        GameObject.Find("BackgroundLayer")?.SetActive(true);
        if (AmongUsClient.Instance.AmHost)
        {
            assignRoleTargets(null);
            if (GuesserGM.Enabled) assignGuesserGamemode();
            assignModifiers();
        }

        float myTimer = 0f;
        while (myTimer < 3f)
        {
            myTimer += Time.deltaTime;
            __instance.FrontMost.color = new Color(0, 0, 0, myTimer / 3.0f);
            yield return null;
        }

        isRunning = false;
        yield break;
    }
    private static readonly HashSet<RoleId> blockedRoleIds = new();

    private static void UpdateBlockedRoleIds()
    {
        blockedRoleIds.Clear();
        foreach (var group in blockedRolePairings)
        {
            if (!group.Any(rid => alreadyPicked.Contains((byte)rid))) continue;
            foreach (var rid in group)
            {
                if (!alreadyPicked.Contains((byte)rid)) blockedRoleIds.Add(rid);
            }
        }
    }

    private static int CountRemainingFullRate(Dictionary<byte, int> settings)
        => settings.Count(kv => kv.Value == 10 && !alreadyPicked.Contains(kv.Key) && !blockedRoleIds.Contains((RoleId)kv.Key));

    private static Color GetAlertFlashColor(float time)
    {
        const float min = 50 / 255f, max = 200 / 255f;
        if (time >= 1f) return new Color(min, min, min, 1f);
        float p = time < 0.5f ? time / 0.5f : (1f - time) / 0.5f;
        float value = p * p * (max - min) + min;
        return new Color(value, value, value, 1f);
    }

    // 获取当前玩家可选择的职业列表
    private static List<RoleInfo> GetAvailableRoles(RoleAssignmentData roleData)
    {
        var local = PlayerControl.LocalPlayer;
        bool isImpostor = local.IsImpostor();
        var result = new List<RoleInfo>();

        foreach (var info in RoleInfo.allRoleInfos)
        {
            if (info.roleType is not (RoleType.Impostor or RoleType.Neutral or RoleType.Crewmate)) continue;
            if (isImpostor != (info.roleType == RoleType.Impostor)) continue;
            if (info.roleId is RoleId.Poucher && Poucher.spawnModifier) continue;
            if (info.roleId is RoleId.Professional && Professional.spawnModifier) continue;
            if (alreadyPicked.Contains((byte)info.roleId) || blockedRoleIds.Contains(info.roleId)) continue;

            bool inNeutral = roleData.neutralSettings.TryGetValue((byte)info.roleId, out int neutralRate);
            bool inKillerNeutral = roleData.killerNeutralSettings.TryGetValue((byte)info.roleId, out int killerNeutralRate);
            bool inCrewmate = roleData.crewSettings.TryGetValue((byte)info.roleId, out int crewRate);
            bool inImpostor = roleData.impSettings.TryGetValue((byte)info.roleId, out int impostorRate);
            if (!inNeutral && !inKillerNeutral && !inCrewmate && !inImpostor) continue;

            if (info.roleId is RoleId.Sidekick or RoleId.Pavlovsdogs or RoleId.Pursuer) continue;
            if (info.roleId is RoleId.Crewmate or RoleId.Impostor or RoleId.Spy) continue;
            if (GuesserGM.Enabled && info.roleId == RoleId.Vigilante) continue;

            if (isImpostor)
            {
                int impsLeft = pickOrder.Count(x => PlayerById(x)?.Data?.Role?.IsImpostor == true);
                int impsPicked = alreadyPicked.Count(x => RoleInfo.RoleInfoById[(RoleId)x].roleType == RoleType.Impostor);
                bool mustFullRate = impsLeft <= CountRemainingFullRate(roleData.impSettings);
                if (mustFullRate ? impostorRate != 10 : impsPicked >= roleData.maxImpostorRoles) continue;
            }
            else
            {
                int neutralsLeft = roleData.maxNeutralRoles - alreadyPicked.Count(roleData.neutralSettings.ContainsKey);
                int killersLeft = roleData.maxKillerNeutralRoles - alreadyPicked.Count(roleData.killerNeutralSettings.ContainsKey);
                int crewLeft = roleData.maxCrewmateRoles - alreadyPicked.Count(roleData.crewSettings.ContainsKey);

                if (inNeutral && (neutralsLeft <= 0 || (neutralsLeft <= CountRemainingFullRate(roleData.neutralSettings) && neutralRate < 10))) continue;
                if (inKillerNeutral && (killersLeft <= 0 || (killersLeft <= CountRemainingFullRate(roleData.killerNeutralSettings) && killerNeutralRate < 10))) continue;
                if (inCrewmate && (crewLeft <= 0 || (crewLeft <= CountRemainingFullRate(roleData.crewSettings) && crewRate < 10))) continue;
            }

            result.Add(info);
        }

        if (result.Count == 0) result.Add(isImpostor ? RoleInfo.impostor : RoleInfo.crewmate);
        return result;
    }


    private static void CreatePickButtons(IntroCutscene __instance, List<RoleInfo> pool, out List<RoleInfo> randomPool)
    {
        var fullPool = pool.Shuffle().ToList();
        randomPool = fullPool;
        var shown = fullPool.Take((int)CustomOptionHolder.draftModeAmountOfChoices.GetFloat()).ToList();

        SoundEffectsManager.Play("timemasterShield");
        int totalButtons = shown.Count + 1;
        const int buttonsPerRow = 4;
        int lastRow = totalButtons / buttonsPerRow;
        int buttonsInLastRow = totalButtons % buttonsPerRow;

        for (int t = 0; t < totalButtons; t++)
        {
            float row = t / buttonsPerRow;
            float col = t % buttonsPerRow;
            if (buttonsInLastRow != 0 && row == lastRow) col += (buttonsPerRow - buttonsInLastRow) / 2f;
            row += (4 - lastRow - 1) / 2f;

            var pos = new Vector2(-8.4f + col * 5.5f, -6.8f - row * 5.33f);
            var renderer = UnityHelper.CreateObject<SpriteRenderer>("RoleButton", __instance.TeamTitle.transform, pos);
            renderer.transform.localScale = new Vector3(1.85f, 1.85f);
            renderer.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(1.7f, 2.5f);

            var textHolder = new GameObject("textHolder");
            var text = textHolder.AddComponent<TextMeshPro>();
            text.horizontalAlignment = HorizontalAlignmentOptions.Center;
            text.fontSize = 3.5f;
            text.fontStyle = FontStyles.Bold;
            text.outlineWidth = 0.1f;
            text.outlineColor = Color.black;
            textHolder.layer = renderer.gameObject.layer;
            textHolder.transform.SetParent(renderer.transform, false);

            if (t == shown.Count)
            {
                renderer.sprite = RandomPick;
                text.text = GetString("RoleDraft.Random");
                text.color = Color.green;
            }
            else
            {
                var info = shown[t];
                renderer.sprite = info.roleType switch
                {
                    RoleType.Crewmate => CrewmatePick,
                    RoleType.Impostor => ImpostorPick,
                    RoleType.Neutral => NeutralPick,
                    _ => RandomPick,
                };
                text.text = info.Name.Replace(" ", "\n");
                text.color = info.color;
            }

            textHolder.transform.localPosition = new Vector3(0, text.text.Contains('\n') ? -1.975f : -3.16f, -1);
            var button = renderer.gameObject.SetUpButton();
            if (t == shown.Count)
            {
                button.OnClick.AddListener(() => sendPick((byte)fullPool.Random().roleId, SelectFlags.Random));
            }
            else
            {
                var info = shown[t];
                button.OnClick.AddListener(() => sendPick((byte)info.roleId));
            }

            buttons.Add(renderer);
        }
    }

    public static void receivePick(byte playerId, byte roleId, byte flag = 0)
    {
        if (!isEnabled || !pickOrder.Contains(playerId)) return;

        UpdateBlockedRoleIds();
        var picker = PlayerById(playerId);
        bool isPickerImpostor = picker?.Data?.Role?.IsImpostor == true;
        bool valid = RoleInfo.RoleInfoById.TryGetValue((RoleId)roleId, out var pickedInfo)
                     && (pickedInfo.roleType == RoleType.Impostor) == isPickerImpostor
                     && !alreadyPicked.Contains(roleId)
                     && !blockedRoleIds.Contains((RoleId)roleId);
        if (!valid) roleId = isPickerImpostor ? (byte)RoleId.Impostor : (byte)RoleId.Crewmate;

        pickOrder.Remove(playerId);
        timer = 0;
        picked = true;
        if (!alreadyPicked.Contains(roleId)) alreadyPicked.Add(roleId);
        playerRoles.TryAdd(playerId, roleId);

        try
        {
            if (PlayerById(playerId) != null)
                RPCProcedure.setRole(playerId, roleId);
        }
        catch (Exception e) { Error(e); }

        var isRandom = flag > 0;
        var reasons = ((SelectFlags)flag).ToString();

        try
        {
            var roleInfo = RoleInfo.allRoleInfos?.First(x => (byte)x.roleId == roleId) ?? RoleInfo.crewmate;
            var isLocalPlayer = PlayerControl.LocalPlayer != null && playerId == PlayerControl.LocalPlayer.PlayerId;
            var reasonString = isRandom ? $" ({"RoleDraft.Random".Translate()})" : "";
            var roleString = isLocalPlayer
                ? isRandom ? $"{Cs(roleInfo.color, roleInfo.Name + reasonString)}" : $"{Cs(roleInfo.color, roleInfo.Name)}"
                : BuildRoleString(roleInfo, isRandom, reasons);

            string prefix = isLocalPlayer ? "RoleDraft.You".Translate() : alreadyPicked.Count.ToString();

            _pickTable.AddRow(prefix, roleString);

            feedText?.text = GetString("RoleDraft.FeedText") + _pickTable.ToString();

            SoundEffectsManager.Play("select");
        }
        catch (Exception e) { Error(e); }

        static string BuildRoleString(RoleInfo roleInfo, bool isRandom, string reason)
        {
            if (isRandom) return Cs(Color.green, $"RoleDraft.{reason}".Translate());

            if (!CustomOptionHolder.draftModeShowRoles.GetBool())
                return "RoleDraft.UnknownRole".Translate();

            return roleInfo.roleType switch
            {
                RoleType.Impostor when CustomOptionHolder.draftModeHideImpRoles.GetBool() =>
                    Cs(Palette.ImpostorRed, "RoleDraft.ImpostorRole".Translate()),
                RoleType.Neutral when CustomOptionHolder.draftModeHideNeutralRoles.GetBool() =>
                    Cs(Color.white, "RoleDraft.NeutralRole".Translate()),
                RoleType.Crewmate when CustomOptionHolder.draftModeHideCrewmateRoles.GetBool() =>
                    Cs(Palette.CrewmateBlue, "RoleDraft.CrewmateRole".Translate()),
                _ => Cs(roleInfo.color, roleInfo.Name)
            };
        }
    }

    public static void sendPick(byte roleId, SelectFlags flag = SelectFlags.Normal)
    {
        if (PlayerControl.LocalPlayer == null) return;
        var localId = PlayerControl.LocalPlayer.PlayerId;
        if (!pickOrder.Contains(localId) || playerRoles.ContainsKey(localId)) return;

        destroyPickButtons();
        SoundEffectsManager.Stop("timeMasterShield");
        var writer = StartRPC(PlayerControl.LocalPlayer, CustomRPC.DraftModePick);
        writer.Write(localId);
        writer.Write(roleId);
        writer.Write((byte)flag);
        writer.EndRPC();
        receivePick(localId, roleId, (byte)flag);
    }

    private static void destroyPickButtons()
    {
        try
        {
            foreach (var button in buttons)
            {
                if (button?.gameObject != null) button.gameObject.Destroy();
            }
        }
        catch (Exception e) { Message(e); }
        buttons = new List<Component>();
    }

    public static void sendPickOrder()
    {
        pickOrder = PlayerControl.AllPlayerControls.ToArray().Select(x => x.PlayerId).OrderBy(_ => Guid.NewGuid()).ToList().ToList();
        initialPickCount = pickOrder.Count;
        var writer = StartRPC(PlayerControl.LocalPlayer, CustomRPC.DraftModePickOrder);
        writer.Write((byte)pickOrder.Count);
        foreach (var item in pickOrder)
        {
            writer.Write(item);
        }
        writer.EndRPC();
    }

    public static void receivePickOrder(int amount, MessageReader reader)
    {
        pickOrder.Clear();
        for (int i = 0; i < amount; i++)
        {
            pickOrder.Add(reader.ReadByte());
        }
        initialPickCount = pickOrder.Count;
    }

    [OnGameStart, OnGameEnd]
    public static void Clear()
    {
        isRunning = false;
        picked = true;
        pickOrder.Clear();
        alreadyPicked = new();
        playerRoles = new();
        initialPickCount = 0;
        destroyPickButtons();
        blockedRoleIds.Clear();
        if (feedText != null)
        {
            UObject.Destroy(feedText.gameObject);
            feedText = null;
        }
        _pickTable.ClearRows();
    }

    private class PatchedEnumerator() : IEnumerable
    {
        public IEnumerator enumerator;
        public IEnumerator Postfix;
        public IEnumerator GetEnumerator()
        {
            while (enumerator.MoveNext())
            {
                yield return enumerator.Current;
            }
            while (Postfix.MoveNext())
                yield return Postfix.Current;
        }
    }

    public enum SelectFlags
    {
        Normal,
        Disconnect,
        Random
    }
}
