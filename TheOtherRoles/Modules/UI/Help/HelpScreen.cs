using UnityEngine.Events;

#nullable enable

namespace TheOtherRoles.Modules.UI.Help;

public static class HelpScreen
{
    private static readonly Vector2 WindowSize = new(7.8f, 5.4f);
    private static float ContentHeight => WindowSize.y - 1.25f;

    private static MetaScreen? currentScreen;
    private static HelpTab? currentTab;
    private static RoleInfo? detailRole;

    public static bool IsOpen => currentScreen != null;

    public static void Initialize()
    {
        HelpTabRegistry.RegisterAll(
            new RoleListTab(),
            new MyRoleTab(),
            new GameOptionsTab()
        );
    }

    public static void Toggle()
    {
        if (IsOpen) Close();
        else Open();
    }

    public static void Open(HelpTab? tab = null)
    {
        Close();
        currentTab = tab ?? DefaultTab();
        Rebuild();
    }

    private static HelpTab? DefaultTab()
    {
        if (HasAssignedRole())
        {
            var myRole = HelpTabRegistry.AvailableTabs.OfType<MyRoleTab>().FirstOrDefault();
            if (myRole is { IsAvailable: true }) return myRole;
        }

        return HelpTabRegistry.AvailableTabs.FirstOrDefault();
    }

    private static bool HasAssignedRole()
    {
        if (!InGame) return false;
        if (PlayerControl.LocalPlayer?.Data == null) return false;

        var main = PlayerControl.LocalPlayer.PlayerData?.MainRole ?? RoleId.DefaultRole;
        return main != RoleId.DefaultRole;
    }

    public static void Close()
    {
        currentScreen?.CloseScreen();
        currentScreen = null;
        detailRole = null;
    }

    public static void ShowRoleDetail(RoleInfo role)
    {
        detailRole = role;
        Rebuild();
    }

    public static void BackToTab()
    {
        detailRole = null;
        Rebuild();
    }

    public static void Update()
    {
        if (!IsOpen) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (detailRole != null) BackToTab();
            else Close();
            return;
        }

        var local = PlayerControl.LocalPlayer;
        if (local?.MyPhysics == null || local.Data == null || local.Data.IsDead) return;
        local.MyPhysics.body.velocity = Vector2.zero;
    }

    private static void Rebuild()
    {
        currentScreen?.CloseScreen();
        currentScreen = null;

        var hud = HudManager.Instance;
        if (hud == null) return;

        currentScreen = MetaScreen.GenerateWindow(
            WindowSize, hud.transform, new Vector3(0f, 0f, -400f), true);
        currentScreen.ApplyFitScale();

        var designer = new MetaScreen.MSDesigner(currentScreen, WindowSize, 0f);

        BuildTabBar(designer);
        designer.CustomUse(0.5f);

        designer.AddTopic(new MSString(WindowSize.x, currentTab?.Title ?? "help.title".Translate(),
            2.4f, 1.8f, TextAlignmentOptions.Center, FontStyles.Bold));
        designer.CustomUse(0.05f);

        var closeObj = UnityHelper.CreateObject("HelpClose", currentScreen.screen.transform,
            new Vector3(-WindowSize.x * 0.5f + 0.35f, WindowSize.y * 0.5f - 0.35f, -10f));
        closeObj.layer = LayerExpansion.GetUILayer();
        var closeButton = MetaScreen.SetUpButton(closeObj, new Vector2(0.45f, 0.45f), "×", Color.white);
        closeButton.OnClick.AddListener((UnityAction)Close);

        if (detailRole != null)
        {
            var backObj = UnityHelper.CreateObject("HelpBack", currentScreen.screen.transform,
                new Vector3(-WindowSize.x * 0.5f + 0.62f, WindowSize.y * 0.5f - 0.95f, -10f));
            backObj.layer = LayerExpansion.GetUILayer();
            var backButton = MetaScreen.SetUpButton(backObj, new Vector2(0.95f, 0.38f),
                "help.detail.back".Translate(), Color.white);
            backButton.OnClick.AddListener((UnityAction)BackToTab);
        }

        var tab = currentTab;
        if (tab == null)
        {
            designer.AddTopic(new MSString(WindowSize.x, "help.noTab".Translate(),
                TextAlignmentOptions.Center, FontStyles.Normal));
            return;
        }

        if (detailRole != null)
        {
            var scrollDesigner = currentScreen.CreateScrollArea(
                new Vector2(WindowSize.x - 0.4f, ContentHeight),
                new Vector3(0f, 1.5f - ContentHeight * 0.5f, -10f));
            scrollDesigner.CustomUse(0.12f);
            BuildRoleDetail(scrollDesigner, detailRole);
            currentScreen.FinishScroll(scrollDesigner);
            return;
        }

        if (tab.UseScroll)
        {
            var headerHeight = tab.HeaderAreaHeight;

            if (headerHeight > 0f)
            {
                var header = currentScreen.CreateSubScreen(
                    new Vector2(WindowSize.x - 0.2f, headerHeight),
                    new Vector3(0f, 1.5f - headerHeight * 0.5f, -10f)).CreateDesigner();
                tab.BuildHeader(header);
            }

            var scrollHeight = ContentHeight - headerHeight;
            var scroll = currentScreen.CreateScrollArea(
                new Vector2(WindowSize.x - 0.4f, scrollHeight),
                new Vector3(0f, 1.5f - headerHeight - scrollHeight * 0.5f, -10f));
            scroll.CustomUse(0.08f);
            tab.Build(scroll);
            currentScreen.FinishScroll(scroll);
            return;
        }

        var sub = currentScreen.CreateSubScreen(
            new Vector2(WindowSize.x - 0.2f, ContentHeight),
            new Vector3(0f, 1.7f - ContentHeight * 0.5f, -10f));
        tab.Build(sub.CreateDesigner());
    }

    private static void BuildRoleDetail(MetaScreen.MSDesigner designer, RoleInfo role)
    {
        var title = Cs(role.color, role.Name)
            + "   "
            + Cs(TeamColorOf(role.roleType), "<size=62%>" + TeamLabelOf(role.roleType) + "</size>");

        designer.AddTopic(new MSString(WindowSize.x - 0.6f, title,
            2.4f, 1.8f, TextAlignmentOptions.Left, FontStyles.Bold));
        designer.CustomUse(0.06f);

        AppendDetailBody(designer, "help.roles.detail.short", role.ShortDescription);
        AppendDetailBody(designer, "help.roles.detail.full", role.FullDescription);
        AppendDetailBody(designer, "help.roles.detail.intro", role.IntroDescription);
        AppendRoleOptions(designer, role);
    }

    public static void AppendRoleOptions(MetaScreen.MSDesigner designer, RoleInfo role)
    {
        var parent = CustomOption.GetRoleOption(role.roleId);
        if (parent == null) return;

        var options = CustomOption.Options
            .Where(o => o.Parent == parent && o != parent)
            .Where(o => !o.IsHeader && o.IsEnbaled())
            .ToArray();

        if (options.Length == 0) return;

        designer.AddTopic(new MSString(WindowSize.x - 0.6f, "help.roles.detail.options".Translate(),
            2.0f, 1.5f, TextAlignmentOptions.Left, FontStyles.Bold));
        designer.CustomUse(0.04f);

        const float rowWidth = 7.0f;
        const float fontSize = 1.5f;

        foreach (var option in options)
        {
            var nameText = option.GetName();
            var valueText = Cs(new Color(0.85f, 0.85f, 0.85f), option.GetString());
            var rowText = $"{nameText}<pos=62%>{valueText}";

            foreach (var line in MSMultiString.WrapText(rowWidth, fontSize, rowText))
                designer.AddTopic(new MSMultiString(rowWidth, fontSize, line,
                    TextAlignmentOptions.Left, FontStyles.Normal));
        }

        designer.CustomUse(0.12f);
    }

    public static string TeamLabelOf(RoleType type) => type switch
    {
        RoleType.Impostor => "help.roles.team.impostor".Translate(),
        RoleType.Neutral => "help.roles.team.neutral".Translate(),
        RoleType.Crewmate => "help.roles.team.crewmate".Translate(),
        RoleType.Modifier => "help.roles.team.modifier".Translate(),
        RoleType.Ghost => "help.roles.team.ghost".Translate(),
        _ => ""
    };

    public static Color TeamColorOf(RoleType type) => type switch
    {
        RoleType.Impostor => Palette.ImpostorRed,
        RoleType.Neutral => new Color(1f, 0.7f, 0f),
        RoleType.Crewmate => Palette.CrewmateBlue,
        RoleType.Modifier => Color.white,
        RoleType.Ghost => new Color(0.65f, 0.65f, 0.65f),
        _ => Color.white
    };

    private static void AppendDetailBody(MetaScreen.MSDesigner designer, string titleKey, string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return;

        designer.AddTopic(new MSString(WindowSize.x - 0.6f, titleKey.Translate(),
            2.0f, 1.5f, TextAlignmentOptions.Left, FontStyles.Bold));
        designer.CustomUse(0.02f);

        const float bodyWidth = 7.0f;
        const float fontSize = 1.6f;
        foreach (var line in MSMultiString.WrapText(bodyWidth, fontSize, body))
        {
            designer.AddTopic(new MSMultiString(bodyWidth, fontSize, line,
                TextAlignmentOptions.Left, FontStyles.Normal));
        }
        designer.CustomUse(0.12f);
    }

    private static void BuildTabBar(MetaScreen.MSDesigner designer)
    {
        var tabs = HelpTabRegistry.AvailableTabs.ToArray();
        if (tabs.Length == 0) return;

        const float tabWidth = 1.45f;
        const float tabHeight = 0.42f;
        const float spacing = 0.08f;

        float total = tabs.Length * tabWidth + (tabs.Length - 1) * spacing;
        float startX = -total * 0.5f + tabWidth * 0.5f;

        var hud = HudManager.Instance;
        if (hud == null) return;

        for (var i = 0; i < tabs.Length; i++)
        {
            var tab = tabs[i];

            var obj = UnityHelper.CreateObject("Tab_" + tab.GetType().Name,
                currentScreen!.screen.transform,
                new Vector3(startX + i * (tabWidth + spacing), WindowSize.y * 0.5f - 0.3f, -10f));
            obj.layer = LayerExpansion.GetUILayer();

            var button = MetaScreen.SetUpButton(obj, new Vector2(tabWidth, tabHeight), tab.Title);

            var captured = tab;
            button.OnClick.AddListener((UnityAction)(() =>
            {
                detailRole = null;
                currentTab = captured;
                Rebuild();
            }));
        }
    }

    [HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
    public static class LobbyHelpButtonPatch
    {
        public static void Postfix(HudManager __instance)
        {
            if (!LobbyBehaviour.Instance || AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started) return;
            try
            {
                if (HudManagerStartPatch.roleSummaryButton?.actionButton == null
                    || HudManagerStartPatch.gameModeButton?.actionButton == null)
                {
                    HudManagerStartPatch.roleSummaryButton?.Destroy();
                    HudManagerStartPatch.gameModeButton?.Destroy();
                    HudManagerStartPatch.createRoleSummaryButton(__instance);
                }

                HudManagerStartPatch.roleSummaryButton?.Update();
                HudManagerStartPatch.gameModeButton?.Update();
            }
            catch (Exception e) { Message(e); }
        }
    }

    public static void Refresh() => Rebuild();
}
