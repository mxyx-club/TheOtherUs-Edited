namespace TheOtherRoles.Roles.Impostor;

public static class Blackmailer
{
    public static PlayerControl Player;
    public static Color color = Palette.ImpostorRed;
    public static Color blackmailedColor = Palette.White;

    public static bool alreadyShook;
    public static PlayerControl blackmailed;
    public static PlayerControl currentTarget;
    public static float cooldown = 30f;

    public static Sprite LetterSprite = new ResourceSprite("BlackmailerLetter.png", 125);
    public static Sprite blackmailButtonSprite = new ResourceSprite("BlackmailerBlackmailButton.png");
    public static Sprite overlaySprite = new ResourceSprite("BlackmailerOverlay.png", 100);

    public static IEnumerator BlackmailShhh()
    {
        //Helpers.showFlash(new Color32(49, 28, 69, byte.MinValue), 3f, "Blackmail", false, 0.75f);
        yield return HudManager.Instance.CoFadeFullScreen(Color.clear, new Color(0f, 0f, 0f, 0.98f));
        var TempPosition = HudManager.Instance.shhhEmblem.transform.localPosition;
        var TempDuration = HudManager.Instance.shhhEmblem.HoldDuration;
        HudManager.Instance.shhhEmblem.transform.localPosition = new Vector3(
            HudManager.Instance.shhhEmblem.transform.localPosition.x,
            HudManager.Instance.shhhEmblem.transform.localPosition.y,
            HudManager.Instance.FullScreen.transform.position.z + 1f);
        HudManager.Instance.shhhEmblem.TextImage.text = GetString("BlackmailShhhText");
        HudManager.Instance.shhhEmblem.HoldDuration = 3f;
        yield return HudManager.Instance.ShowEmblem(true);
        HudManager.Instance.shhhEmblem.transform.localPosition = TempPosition;
        HudManager.Instance.shhhEmblem.HoldDuration = TempDuration;
        yield return HudManager.Instance.CoFadeFullScreen(new Color(0f, 0f, 0f, 0.98f), Color.clear);
        yield return null;
    }

    public static void clearAndReload()
    {
        Player = null;
        currentTarget = null;
        blackmailed = null;
        alreadyShook = false;
        cooldown = CustomOptionHolder.blackmailerCooldown.GetFloat();
    }

    [HarmonyPatch]
    public static class Blackmailer_Patch
    {
        private const float LetterScale = 0.75f;
        private static bool alreadyShookThisMeeting;
        private static SpriteRenderer letterIcon;
        private static SpriteRenderer overlayIcon;

        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Start)), HarmonyPostfix]
        private static void MeetingStartPostfix(MeetingHud __instance)
        {
            letterIcon = null;
            overlayIcon = null;
            alreadyShookThisMeeting = false;

            if (Player.IsAlive() && blackmailed != null && blackmailed.IsAlive())
            {
                if (blackmailed == PlayerControl.LocalPlayer)
                {
                    HudManager.Instance.Chat.AddChat(PlayerControl.LocalPlayer, GetString("Blackmailer.BlackmailChat"));
                    SoundEffectsManager.Play("witchSpell");
                    Coroutines.Start(BlackmailShhh());
                }

                var pva = __instance.playerStates.FirstOrDefault(x => x.TargetPlayerId == blackmailed.PlayerId);
                if (pva != null)
                {
                    letterIcon = CreateIcon(pva, "BlackmailerLetter", LetterSprite, pva.XMark.sprite != null ? pva.XMark.color : Color.white, new Vector3(-0.804f, -0.212f, -2f), new Vector3(LetterScale, LetterScale, LetterScale), pva.XMark.sortingOrder + 1);
                    overlayIcon = CreateIcon(pva, "BlackmailerOverlay", overlaySprite, Color.white, new Vector3(0f, 0f, -1f), new Vector3(0.769f, 1f, 1f), pva.Overlay.sortingOrder);
                }
            }
            else if (Player.IsDead())
            {
                blackmailed = null;
            }

            RefreshIcons();
        }

        private static SpriteRenderer CreateIcon(PlayerVoteArea pva, string name, Sprite sprite, Color color, Vector3 localPos, Vector3 localScale, int sortingOrder)
        {
            var obj = UObject.Instantiate(pva.XMark.gameObject, pva.transform);
            obj.name = name;
            var renderer = obj.GetComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.maskInteraction = SpriteMaskInteraction.None;
            renderer.sortingOrder = sortingOrder;
            obj.transform.localPosition = localPos;
            obj.transform.localScale = localScale;
            obj.transform.localRotation = Quaternion.identity;
            obj.SetActive(true);
            return renderer;
        }

        private static void RefreshIcons()
        {
            var show = Player.IsAlive() && blackmailed != null && blackmailed.IsAlive() && MeetingHud.Instance != null;
            if (letterIcon != null) letterIcon.gameObject.SetActive(show);
            if (overlayIcon != null) overlayIcon.gameObject.SetActive(show);
        }

        [HarmonyPatch(typeof(MeetingHud), nameof(MeetingHud.Update)), HarmonyPostfix]
        private static void MeetingUpdatePostfix(MeetingHud __instance)
        {
            RefreshIcons();
            if (!Player.IsAlive() || blackmailed == null || !blackmailed.IsAlive() || alreadyShookThisMeeting) return;
            if (__instance.state != MeetingHud.VoteStates.Animating && overlayIcon != null)
            {
                alreadyShookThisMeeting = true;
                __instance.StartCoroutine(Effects.SwayX(overlayIcon.transform));
            }
        }

        [HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.Die)), HarmonyPostfix]
        private static void PlayerControlDiePostfix(PlayerControl __instance)
        {
            if (!InMeeting) return;
            if (__instance == Player || __instance == blackmailed)
            {
                if (Player.IsDead() || __instance == blackmailed) RefreshIcons();
            }
        }
    }
}
