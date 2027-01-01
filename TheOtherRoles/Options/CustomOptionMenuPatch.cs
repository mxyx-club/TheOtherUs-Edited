using AmongUs.GameOptions;
using Il2CppSystem.Linq;
using System.Text;
using TheOtherRoles.Mode;
using UnityEngine.UI;
using static TheOtherRoles.Options.CustomOption;

namespace TheOtherRoles.Options;

[HarmonyPatch(typeof(GameOptionsMenu), nameof(GameOptionsMenu.Start))]
internal class GameOptionsMenuStartPatch
{
    public static void Postfix(GameOptionsMenu __instance)
    {
        switch (ModOption.GameMode)
        {
            case CustomGameModes.Classic or CustomGameModes.Anonymous:
                createClassicTabs(__instance);
                break;
        }
        GameObject.Find("ResetToDefault")?.Destroy();
        GameObject.Find("ConfirmEjects")?.Destroy();
        if (__instance.Children != null)
            __instance.Children = __instance.Children.Where(c => c != null).ToArray();
        if (GameObject.Find("CopyButton") != null) return;
        // create copy to clipboard and paste from clipboard buttons.
        var template = GameObject.Find("CloseButton");
        if (template == null) return;
        var copyButton = UObject.Instantiate(template, template.transform.parent);
        copyButton.transform.localPosition += Vector3.down * 0.8f;
        copyButton.name = "CopyButton";
        var copyButtonPassive = copyButton.GetComponent<PassiveButton>();
        var copyButtonRenderer = copyButton.GetComponent<SpriteRenderer>();
        copyButtonRenderer.sprite = new ResourceSprite("CopyButton.png", 175f);
        copyButtonPassive.OnClick.RemoveAllListeners();
        copyButtonPassive.OnClick = new Button.ButtonClickedEvent();
        copyButtonPassive.OnClick.AddListener((Action)(() =>
        {
            copyToClipboard();
            copyButtonRenderer.color = Color.green;
            __instance.StartCoroutine(Effects.Lerp(1f, new Action<float>(p =>
            {
                if (p > 0.95)
                    copyButtonRenderer.color = Color.white;
            })));
        }));

        var pasteButton = UObject.Instantiate(template, template.transform.parent);
        pasteButton.transform.localPosition += Vector3.down * 1.6f;
        pasteButton.name = "PasteButton";
        var pasteButtonPassive = pasteButton.GetComponent<PassiveButton>();
        var pasteButtonRenderer = pasteButton.GetComponent<SpriteRenderer>();
        pasteButtonRenderer.sprite = new ResourceSprite("PasteButton.png", 175f);
        pasteButtonPassive.OnClick.RemoveAllListeners();
        pasteButtonPassive.OnClick = new Button.ButtonClickedEvent();
        pasteButtonPassive.OnClick.AddListener((Action)(() =>
        {
            pasteButtonRenderer.color = Color.yellow;
            var success = pasteFromClipboard();
            pasteButtonRenderer.color = success ? Color.green : Color.red;
            __instance.StartCoroutine(Effects.Lerp(1f, new Action<float>(p =>
            {
                if (p > 0.95)
                    pasteButtonRenderer.color = Color.white;
            })));
        }));
    }

    private static void createClassicTabs(GameOptionsMenu __instance)
    {
        foreach (var option in __instance.Children)
        {
            switch (option.Title)
            {
                case StringNames.GameVotingTime:
                    option.Cast<NumberOption>().ValidRange = new FloatRange(0, 360);
                    break;
                case StringNames.GameShortTasks:
                    option.Cast<NumberOption>().ValidRange = new FloatRange(0, 23);
                    break;
                case StringNames.GameLongTasks:
                    option.Cast<NumberOption>().ValidRange = new FloatRange(0, 15);
                    break;
                case StringNames.GameCommonTasks:
                    option.Cast<NumberOption>().ValidRange = new FloatRange(0, 4);
                    break;
                case StringNames.GameKillCooldown:
                    option.Cast<NumberOption>().ValidRange = new FloatRange(0, 60);
                    break;
                default:
                    break;
            }
        }

        var template = UObject.FindObjectsOfType<StringOption>().FirstOrDefault();
        if (template == null) return;
        var toggleTemplate = __instance.GetComponentsInChildren<ToggleOption>(true).FirstOrDefault(t => t.Title == StringNames.GameConfirmImpostor)
            ?? __instance.GetComponentsInChildren<ToggleOption>(true).FirstOrDefault();
        var gameSettings = GameObject.Find("Game Settings");
        if (gameSettings == null) return;

        gameSettings.transform.FindChild("GameGroup").GetComponent<Scroller>().ScrollWheelSpeed = 0.7f;
        var gameSettingMenu = UObject.FindObjectsOfType<GameSettingMenu>().FirstOrDefault();
        if (gameSettingMenu == null) return;

        var gameTab = GameObject.Find("GameTab");
        var roleTab = GameObject.Find("RoleTab");
        gameTab.transform.position += Vector3.left * 3f;
        GameObject prevTab = gameTab;

        List<GameObject> tabs = new() { gameTab };
        List<GameObject> menus = new() { gameSettingMenu.RegularGameSettings };
        List<SpriteRenderer> highlights = new() { gameSettingMenu.GameSettingsHightlight };

        foreach (var type in EnumHelper.GetAllValues<CustomOptionType>())
        {
            var obj = gameSettings.transform.parent.Find(type + "Tab");
            if (obj != null)
            {
                var existingText = obj.transform.Find("GameGroup/Text")?.GetComponent<TextMeshPro>();
                if (existingText != null) existingText.text = GetString("TabGroup." + type);
                continue;
            }

            var menuObj = UObject.Instantiate(gameSettings, gameSettings.transform.parent);

            menuObj.name = type + "Tab";
            menuObj.transform.FindChild("BackPanel").transform.localScale =
            menuObj.transform.FindChild("Bottom Gradient").transform.localScale = new Vector3(1.6f, 1f, 1f);
            menuObj.transform.FindChild("BackPanel").transform.localPosition += new Vector3(0.4f, 0f, 0f);
            menuObj.transform.FindChild("Bottom Gradient").transform.localPosition += new Vector3(0.2f, 0f, 0f);
            menuObj.transform.FindChild("Background").transform.localScale = new Vector3(1.8f, 1f, 1f);
            menuObj.transform.FindChild("Background").transform.localPosition += new Vector3(0.2f, 0f, 0f);
            menuObj.transform.FindChild("UI_Scrollbar").transform.localPosition += new Vector3(1.6f, 0f, 0f);
            menuObj.transform.FindChild("UI_ScrollbarTrack").transform.localPosition += new Vector3(1.6f, 0f, 0f);
            menuObj.transform.FindChild("GameGroup/SliderInner").transform.localPosition += new Vector3(-0.1f, 0f, 0f);
            menuObj.transform.Find("GameGroup/Text")?.localPosition += new Vector3(-0.6f, 0f, 0f);

            var menu = menuObj.transform.FindChild("GameGroup/SliderInner").GetComponent<GameOptionsMenu>();

            menu.GetComponentsInChildren<OptionBehaviour>().Do(x => UObject.Destroy(x.gameObject));

            var stringOptions = new List<OptionBehaviour>();
            foreach (var option in CustomOption.Options)
            {
                if (option.Type != type) continue;
                try
                {
                    if (option.OptionBehaviour == null || option.OptionBehaviour.gameObject == null)
                    {
                        option.OptionBehaviour = null;
                        if (option is BooleanOptionItem item && !option.IsHeader && toggleTemplate != null)
                        {
                            toggleTemplate.gameObject.SetActive(false);
                            var toggleOption = UObject.Instantiate(toggleTemplate, menu.transform);
                            toggleTemplate.gameObject.SetActive(true);
                            stringOptions.Add(toggleOption);
                            toggleOption.name = "Option_" + option.Id.ToString();
                            toggleOption.OnValueChanged = new Action<OptionBehaviour>(o => { });
                            option.OptionBehaviour = toggleOption;

                            if (toggleOption.TitleText != null) toggleOption.TitleText.text = option.GetName();
                            if (toggleOption.CheckMark != null) toggleOption.CheckMark.enabled = item.Value;

                            var rowPos = toggleOption.transform.localPosition;
                            rowPos.x = template.transform.localPosition.x;
                            toggleOption.transform.localPosition = rowPos;
                            toggleOption.transform.localScale = template.transform.localScale;

                            var bgT = toggleOption.transform.Find("Background");
                            if (bgT != null) bgT.localScale = new Vector3(1.6f, 1f, 1f);

                            var tplTitle = template.transform.Find("Title_TMP");
                            var tplVal = template.transform.Find("Value_TMP");
                            float refTitleX = (tplTitle != null ? tplTitle.localPosition.x : -1.1f) + 0.1f;
                            float refValX = (tplVal != null ? tplVal.localPosition.x : 0f) + 1.2f;

                            if (toggleOption.TitleText != null)
                            {
                                var rect = toggleOption.TitleText.GetComponent<RectTransform>();
                                var srcRect = tplTitle != null ? tplTitle.GetComponent<RectTransform>() : null;
                                if (rect != null && srcRect != null)
                                {
                                    rect.anchorMin = srcRect.anchorMin;
                                    rect.anchorMax = srcRect.anchorMax;
                                    rect.pivot = srcRect.pivot;
                                    rect.localPosition = new Vector3(tplTitle.localPosition.x + 0.1f, toggleOption.TitleText.transform.localPosition.y, toggleOption.TitleText.transform.localPosition.z);
                                    rect.sizeDelta = new Vector2(5.5f, 0.37f);
                                }
                                if (tplTitle != null && tplTitle.GetComponent<TextMeshPro>() is TextMeshPro tplTmp)
                                {
                                    toggleOption.TitleText.enableAutoSizing = tplTmp.enableAutoSizing;
                                    toggleOption.TitleText.fontSize = tplTmp.fontSize;
                                    toggleOption.TitleText.fontSizeMin = tplTmp.fontSizeMin;
                                    toggleOption.TitleText.fontSizeMax = tplTmp.fontSizeMax;
                                    toggleOption.TitleText.alignment = tplTmp.alignment;
                                }
                                else
                                {
                                    toggleOption.TitleText.enableAutoSizing = false;
                                    toggleOption.TitleText.fontSize = 2f;
                                    toggleOption.TitleText.alignment = TextAlignmentOptions.Left;
                                }
                            }

                            // 勾选框按钮 CheckBox 对齐到右侧数值列，触发盒挂在 CheckBox 下随它一起移动
                            var checkboxGo = toggleOption.transform.Find("CheckBox");
                            if (checkboxGo != null)
                                checkboxGo.localPosition = new Vector3(refValX, checkboxGo.localPosition.y, checkboxGo.localPosition.z);

                            foreach (var col in toggleOption.GetComponentsInChildren<Collider2D>(true))
                                if (col != null) col.enabled = false;

                            var mainBtn = checkboxGo != null ? checkboxGo.GetComponent<PassiveButton>() : null;
                            if (mainBtn == null) mainBtn = toggleOption.GetComponentInChildren<PassiveButton>(true);
                            foreach (var b in toggleOption.GetComponentsInChildren<PassiveButton>(true))
                            {
                                if (b == null) continue;
                                b.OnClick.RemoveAllListeners();
                                b.OnClick = new Button.ButtonClickedEvent();
                                if (b != mainBtn) b.gameObject.SetActive(false);
                            }

                            if (mainBtn != null && toggleOption.CheckMark != null)
                            {
                                mainBtn.gameObject.SetActive(true);
                                mainBtn.enabled = true;
                                mainBtn.ClickMask = null;
                                mainBtn.OnClick.AddListener((Action)(() => option.updateSelection(option.GetSelection() + 1)));

                                // 挂在 CheckMark 下与勾选图标严格重合（若图标为隐藏开启状态也不影响碰撞盒位置）
                                var hitGo = toggleOption.CheckMark.transform.Find("ModToggleHitbox")?.gameObject;
                                if (hitGo == null)
                                {
                                    hitGo = new GameObject("ModToggleHitbox");
                                    hitGo.transform.SetParent(toggleOption.CheckMark.transform, false);
                                }
                                hitGo.transform.localPosition = Vector3.zero;
                                hitGo.transform.localRotation = Quaternion.identity;
                                var lossy = hitGo.transform.lossyScale;
                                float sx = Math.Abs(lossy.x) > 0.001f ? lossy.x : 1f;
                                float sy = Math.Abs(lossy.y) > 0.001f ? lossy.y : 1f;
                                var hitCol = hitGo.GetComponent<BoxCollider2D>() ?? hitGo.AddComponent<BoxCollider2D>();
                                hitCol.size = new Vector2(0.5f / sx, 0.5f / sy);
                                hitCol.offset = Vector2.zero;
                                hitCol.enabled = true;
                                mainBtn.Colliders = new Collider2D[] { hitCol };
                            }
                            // 确保 OnValueChanged 非空且不会触发原版 ValueChanged（Toggle() 会调用它）
                            toggleOption.OnValueChanged = new Action<OptionBehaviour>(o => { });
                        }
                        else
                        {
                            var stringOption = UObject.Instantiate(template, menu.transform);
                            stringOptions.Add(stringOption);
                            option.OptionBehaviour = stringOption;
                            stringOption.OnValueChanged = new Action<OptionBehaviour>(o => { });
                            if (stringOption.TitleText != null) stringOption.TitleText.text = option.GetName();
                            stringOption.Value = stringOption.oldValue = option.GetSelection();
                            if (stringOption.ValueText != null) stringOption.ValueText.text = option.GetString();
                            stringOption.name = "Option_" + option.Id.ToString();

                            float yoffset = option.IsText ? 100f : 0f;
                            var bg = stringOption.transform.Find("Background");
                            if (bg != null) bg.localScale = new Vector3(1.6f, 1f, 1f);
                            var plus = stringOption.transform.Find("Plus_TMP");
                            if (plus != null) plus.localPosition += new Vector3(1.4f, yoffset, 0f);
                            var minus = stringOption.transform.Find("Minus_TMP");
                            if (minus != null) minus.localPosition += new Vector3(1.0f, yoffset, 0f);
                            var valTMP = stringOption.transform.Find("Value_TMP");
                            if (valTMP != null)
                            {
                                valTMP.localPosition += new Vector3(1.2f, yoffset, 0f);
                                valTMP.GetComponent<RectTransform>().sizeDelta = new Vector2(1.6f, 0.26f);
                                if (option.IsText) valTMP.gameObject.SetActive(false);
                            }
                            var titleTMP = stringOption.transform.Find("Title_TMP");
                            if (titleTMP != null)
                            {
                                titleTMP.localPosition += new Vector3(option.IsText ? 0.25f : 0.1f, option.IsText ? -0.1f : 0f, 0f);
                                titleTMP.GetComponent<RectTransform>().sizeDelta = new Vector2(5.5f, 0.37f);
                            }
                            if (option is RolePickOptionItem rolePick)
                                rolePick.SetupRow(stringOption);
                        }
                    }

                    if (option.OptionBehaviour != null && option.OptionBehaviour.gameObject != null)
                    {
                        option.OptionBehaviour.gameObject.SetActive(true);
                        option.RefreshDisplay();
                    }
                }
                catch (Exception e)
                {
                    Warn($"创建选项行失败 ({option.Id} {option.Name}): {e.Message}");
                }
            }
            menu.Children = stringOptions.ToArray();
            menuObj.gameObject.SetActive(false);

            menus.Add(menuObj);

            var newTab = UObject.Instantiate(roleTab, gameTab.transform.parent);
            newTab.transform.position = prevTab.transform.position + (Vector3.right * 0.85f);
            newTab.name = type + "TabIcon";

            var highlight = newTab.transform.FindChild("Hat Button").FindChild("Tab Background").GetComponent<SpriteRenderer>();
            newTab.transform.FindChild("Hat Button").FindChild("Icon").GetComponent<SpriteRenderer>().sprite =
                new ResourceSprite($"TabIcon.{type}.png", 100f);

            tabs.Add(newTab);
            highlights.Add(highlight);
            prevTab = newTab;
        }

        var settingsHighlightMap = new Dictionary<GameObject, SpriteRenderer>
        {
            [gameSettingMenu.RegularGameSettings] = gameSettingMenu.GameSettingsHightlight,
        };

        for (var i = 0; i < menus.Count; i++)
        {
            settingsHighlightMap[menus[i].gameObject] = highlights[i];
        }

        for (var i = 0; i < tabs.Count; i++)
        {
            var button = tabs[i].GetComponentInChildren<PassiveButton>();
            if (button == null) continue;
            var copiedIndex = i;
            button.OnClick = new Button.ButtonClickedEvent();
            button.OnClick.AddListener((Action)(() =>
            {
                setListener(settingsHighlightMap, copiedIndex);
                GameOptionsMenuUpdatePatch.update = true;
            }));
        }

        roleTab.active = false;
    }

    private static void setListener(Dictionary<GameObject, SpriteRenderer> settingsHighlightMap, int index)
    {
        RolePickOptionItem.ClosePicker();
        foreach (var entry in settingsHighlightMap)
        {
            entry.Key.SetActive(false);
            entry.Value.enabled = false;
        }

        settingsHighlightMap.ElementAt(index).Key.SetActive(true);
        settingsHighlightMap.ElementAt(index).Value.enabled = true;
    }
}

[HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.OnEnable))]
public class ToggleOptionEnablePatch
{
    public static bool Prefix(ToggleOption __instance)
    {
        var option = CustomOption.Options.FirstOrDefault(o => o.OptionBehaviour == __instance);
        if (option == null) return true;
        __instance.TitleText.text = option.GetName();
        if (option is BooleanOptionItem b && __instance.CheckMark != null)
            __instance.CheckMark.enabled = b.Value;
        return false;
    }
}

[HarmonyPatch(typeof(ToggleOption), nameof(ToggleOption.Toggle))]
public class ToggleOptionTogglePatch
{
    public static bool Prefix(ToggleOption __instance)
    {
        var option = CustomOption.Options.FirstOrDefault(o => o.OptionBehaviour == __instance);
        if (option == null) return true;
        option.updateSelection(option.GetSelection() + 1);
        return false;
    }
}

[HarmonyPatch(typeof(StringOption), nameof(StringOption.OnEnable))]
public class StringOptionEnablePatch
{
    public static bool Prefix(StringOption __instance)
    {
        var option = CustomOption.Options.FirstOrDefault(option => option.OptionBehaviour == __instance);
        if (option == null) return true;

        __instance.OnValueChanged = new Action<OptionBehaviour>(o => { });
        __instance.TitleText.text = option.GetName();
        if (option is RolePickOptionItem rolePick)
        {
            __instance.Value = __instance.oldValue = 0;
            __instance.ValueText.text = rolePick.GetShortString();
            return false;
        }
        __instance.Value = __instance.oldValue = option.GetSelection();
        __instance.ValueText.text = option.GetString();
        if (option.IsText) __instance.ValueText.gameObject.SetActive(false);

        return false;
    }
}

[HarmonyPatch(typeof(StringOption), nameof(StringOption.Increase))]
public class StringOptionIncreasePatch
{
    public static bool Prefix(StringOption __instance)
    {
        var option = CustomOption.Options.FirstOrDefault(option => option.OptionBehaviour == __instance);
        if (option == null) return true;
        if (option is TextOptionItem) return false;
        if (option is RolePickOptionItem rolePick)
        {
            if (rolePick.CanEditLocal()) RolePickPickerScreen.Open(rolePick);
            return false;
        }
        option.updateSelection(option.GetSelection() + 1);
        return false;
    }
}

[HarmonyPatch(typeof(StringOption), nameof(StringOption.Decrease))]
public class StringOptionDecreasePatch
{
    public static bool Prefix(StringOption __instance)
    {
        var option = CustomOption.Options.FirstOrDefault(option => option.OptionBehaviour == __instance);
        if (option == null) return true;
        if (option is TextOptionItem) return false;
        if (option is RolePickOptionItem rolePick)
        {
            if (rolePick.CanEditLocal()) RolePickPickerScreen.Open(rolePick);
            return false;
        }
        option.updateSelection(option.GetSelection() - 1);
        return false;
    }
}

[HarmonyPatch(typeof(StringOption), nameof(StringOption.FixedUpdate))]
public class StringOptionFixedUpdate
{
    public static bool Prefix(StringOption __instance)
    {
        var option = CustomOption.Options.FirstOrDefault(option => option.OptionBehaviour == __instance);
        if (option == null) return true;
        if (__instance.ValueText == null) return false;
        __instance.Value = option.GetSelection();
        __instance.oldValue = __instance.Value;
        if (option is RolePickOptionItem rolePick)
        {
            __instance.Value = __instance.oldValue = 0;
            __instance.ValueText.text = rolePick.GetShortString();
        }
        else if (GameOptionsManager.Instance.CurrentGameOptions.MapId == 6)
        {
            __instance.ValueText.text = option.GetRawDisplayText();
        }
        else
        {
            __instance.ValueText.text = option.GetString();
        }
        return false;
    }
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnBecomeHost))]
public static class CustomOptionHostMigrationPatch
{
    public static void Postfix() => OnHostMigratedToLocal();
}

[HarmonyPatch(typeof(InnerNetClient), nameof(InnerNetClient.HostGame))]
public static class CustomOptionHostGameResetPatch
{
    public static void Prefix() => ResetFromTemporaryIfNeeded();
}

[HarmonyPatch(typeof(AmongUsClient), nameof(AmongUsClient.OnDisconnected))]
public static class CustomOptionDisconnectedResetPresetPatch
{
    public static void Postfix()
    {
        ResetFromTemporaryIfNeeded();
        CustomOptionsLoadInitialOnMenuOpenPatch.loadedThisRoom = false;
    }
}

[HarmonyPatch(typeof(GameSettingMenu), nameof(GameSettingMenu.Start))]
public static class CustomOptionsLoadInitialOnMenuOpenPatch
{
    public static bool loadedThisRoom;

    public static void Prefix()
    {
        if (loadedThisRoom || AmongUsClient.Instance?.AmHost != true) return;
        if (GameManager.Instance != null && AmongUsClient.Instance.GameState == InnerNetClient.GameStates.Started) return;
        loadedThisRoom = true;
        LoadInitialOptions();
    }
}

[HarmonyPatch(typeof(GameSettingMenu), nameof(GameSettingMenu.Close))]
public static class CustomOptionsSaveOnMenuClosePatch
{
    public static void Postfix()
    {
        if (AmongUsClient.Instance?.AmHost == true) saveVanillaOptions();
        SaveAll();
    }
}

[HarmonyPatch(typeof(PlayerControl), nameof(PlayerControl.RpcSyncSettings))]
public class RpcSyncSettingsPatch
{
    public static void Postfix()
    {
        ShareOptionSelections();
        saveVanillaOptions();
    }
}

    [HarmonyPatch(typeof(PlayerPhysics), nameof(PlayerPhysics.CoSpawnPlayer))]
public class AmongUsClientOnPlayerJoinedPatch
{
    public static void Postfix()
    {
        if (PlayerControl.LocalPlayer != null && AmongUsClient.Instance.AmHost)
        {
            GameManager.Instance.LogicOptions.SyncOptions();
            ShareOptionSelections();
        }
    }
}

[HarmonyPatch(typeof(GameOptionsMenu), nameof(GameOptionsMenu.Update))]
internal class GameOptionsMenuUpdatePatch
{
    public static bool update;
    public static void Postfix(GameOptionsMenu __instance)
    {
        if (!update) return;

        // Return Menu Update if in normal among us settings 
        var gameSettingMenu = UObject.FindObjectsOfType<GameSettingMenu>().FirstOrDefault();
        if (gameSettingMenu.RegularGameSettings.active || gameSettingMenu.RolesSettings.gameObject.active) return;

        foreach (var tab in EnumHelper.GetAllValues<CustomOptionType>())
        {
            if (__instance.transform.parent.parent.name != tab + "Tab") continue;
            __instance.transform.FindChild("../../GameGroup/Text").GetComponent<TextMeshPro>().SetText($"{GetString($"TabGroup.{tab}")}");

            float numItems = __instance.Children.Length;
            var offset = 2.7f;

            foreach (var option in CustomOption.Options)
            {
                if (tab != option.Type)
                {
                    continue;
                }
                if (option?.OptionBehaviour != null && option.OptionBehaviour.gameObject != null)
                {
                    var enabled = option.IsEnbaled();
                    var parent = option.Parent;
                    option.OptionBehaviour.gameObject.SetActive(enabled);

                    var bgTransform = option.OptionBehaviour.transform.Find("Background");
                    var opt = bgTransform != null ? bgTransform.GetComponent<SpriteRenderer>() : null;
                    if (opt != null) opt.size = new(5.0f, 0.45f);
                    Transform titleTransform = option.OptionBehaviour.transform.Find("Title_TMP");
                    if (titleTransform == null && option.OptionBehaviour is ToggleOption to)
                        titleTransform = to.TitleText?.transform;

                    if (option.HideParentIndent)
                    {
                        while (parent != null)
                        {
                            if (!parent.IsEnbaled()) { enabled = false; break; }
                            parent = parent.Parent;
                        }
                    }

                    while (!option.HideParentIndent && !(option.Parent is TextOptionItem) && parent != null && enabled)
                    {
                        enabled = parent.IsEnbaled();
                        parent = parent.Parent;

                        if (opt != null)
                        {
                            opt.color = new(0f, 1f, 0f);
                            opt.size = new(4.8f, 0.45f);
                            opt.transform.localPosition = new Vector3(0.11f, 0f);
                        }
                        if (titleTransform != null)
                        {
                            titleTransform.localPosition = new Vector3(-1.08f, titleTransform.localPosition.y, titleTransform.localPosition.z);
                            var rect = titleTransform.GetComponent<RectTransform>();
                            if (rect != null) rect.sizeDelta = new Vector2(5.1f, 0.28f);
                        }

                        if (option.Parent?.Parent != null)
                        {
                            if (opt != null)
                            {
                                opt.color = new(0f, 0f, 1f);
                                opt.size = new(4.6f, 0.45f);
                                opt.transform.localPosition = new Vector3(0.24f, 0f);
                            }
                            if (titleTransform != null)
                            {
                                titleTransform.localPosition = new Vector3(-0.88f, titleTransform.localPosition.y, titleTransform.localPosition.z);
                                var rect = titleTransform.GetComponent<RectTransform>();
                                if (rect != null) rect.sizeDelta = new Vector2(4.9f, 0.28f);
                            }

                            if (option.Parent?.Parent?.Parent != null)
                            {
                                if (opt != null && option.OptionBehaviour is not ToggleOption)
                                {
                                    opt.color = new(1f, 0f, 0f);
                                    opt.size = new(4.4f, 0.45f);
                                    opt.transform.localPosition = new Vector3(0.37f, 0f);
                                }
                                if (titleTransform != null)
                                {
                                    titleTransform.localPosition = new Vector3(-0.68f, titleTransform.localPosition.y, titleTransform.localPosition.z);
                                    var rect = titleTransform.GetComponent<RectTransform>();
                                    if (rect != null) rect.sizeDelta = new Vector2(4.7f, 0.28f);
                                }
                            }
                        }
                    }

                    if (option.IsText)
                    {
                        if (option.OptionBehaviour is StringOption textSo)
                        {
                            foreach (var sr in textSo.GetComponentsInChildren<SpriteRenderer>(true))
                                if (sr != null) sr.enabled = false;
                            foreach (var btn in textSo.GetComponentsInChildren<PassiveButton>(true))
                                if (btn != null) btn.gameObject.SetActive(false);
                            if (textSo.ValueText != null) textSo.ValueText.gameObject.SetActive(false);
                            if (textSo.TitleText != null)
                            {
                                textSo.TitleText.gameObject.SetActive(true);
                                textSo.TitleText.fontStyle = FontStyles.Bold;
                                textSo.TitleText.alignment = TextAlignmentOptions.Left;
                                textSo.TitleText.enableAutoSizing = false;
                                textSo.TitleText.fontSize = 2.6f;
                            }
                            var titleGo = textSo.TitleText != null ? textSo.TitleText.transform : null;
                            if (titleGo != null)
                            {
                                var tp = titleGo.localPosition;
                                titleGo.localPosition = new Vector3(-1.08f, tp.y, tp.z);
                                var rect = titleGo.GetComponent<RectTransform>();
                                if (rect != null) rect.sizeDelta = new Vector2(5.8f, 0.37f);
                            }
                        }
                    }

                    option.OptionBehaviour.gameObject.SetActive(enabled);
                    if (enabled)
                    {
                        offset -= option.IsText ? 0.8f : (option.IsHeader ? 0.7f : 0.5f);
                        option.OptionBehaviour.transform.localPosition = new Vector3(
                            option.OptionBehaviour.transform.localPosition.x,
                            option.IsText ? offset + 0.12f : offset,
                            option.OptionBehaviour.transform.localPosition.z);

                        if (option.IsHeader)
                        {
                            numItems += 0.3f;
                        }
                    }
                    else
                    {
                        numItems--;
                    }
                }
            }

            __instance.GetComponentInParent<Scroller>().ContentYBounds.max = (-offset) - 1.5f;
        }

        update = false;
    }
}

[HarmonyPatch]
internal class GameOptionsDataPatch
{
    public static int maxPage = 8;

    private static string buildRoleOptions()
    {
        var impRoles = $"<size=150%><color=#ff1c1c>{"ImpostorRolesText".Translate()}</color></size>{buildOptionsOfType(CustomOptionType.Impostor, true)}\n\n";
        var neutralRoles = $"<size=150%><color=#50544c>{"NeutralRolesText".Translate()}</color></size>{buildOptionsOfType(CustomOptionType.Neutral, true)}\n\n";
        var crewRoles = $"<size=150%><color=#08fcfc>{"CrewmateRolesText".Translate()}</color></size>{buildOptionsOfType(CustomOptionType.Crewmate, true)}\n\n";
        var modifiers = $"<size=150%><color=#ffec04>{"ModifierRolesText".Translate()}</color></size>{buildOptionsOfType(CustomOptionType.Modifier, true)}\n\n";
        var ghostRole = $"<size=150%><color=#ffec04>{"GhostRolesText".Translate()}</color></size>{buildOptionsOfType(CustomOptionType.GhostRole, true)}\n\n";
        //var advancedSettingst = $"<size=150%><color=#ffec04>{"AdvancedSettingsText".Translate()}</color></size>{buildOptionsOfType(CustomOptionType.Advanced, true)}\n";
        return impRoles + neutralRoles + crewRoles + modifiers + ghostRole;
    }

    private static string buildModifierExtras(CustomOption customOption)
    {
        // find options children with quantity
        var children = CustomOption.Options.Where(o => o.Parent == customOption);
        var quantity = children.Where(o => o.Name.Contains("Quantity")).ToList();
        if (customOption.GetSelection() == 0) return "";
        if (quantity.Count == 1) return $" ({quantity[0].GetQuantity()})";
        if (customOption == CustomOptionHolder.modifierLover)
            return $" (1 {"EvilLove".Translate()}: {CustomOptionHolder.modifierLoverImpLoverRate.GetSelection() * 10}%)";
        return "";
    }

    private static string buildOptionsOfType(CustomOptionType type, bool headerOnly)
    {
        var sb = new StringBuilder("\n");
        var options = CustomOption.Options.Where(o => o.Type == type && o.IsEnbaled());
        if (GuesserGM.Enabled)
        {
            if (type == CustomOptionType.General) options = CustomOption.Options.Where(o => o.Type == type || o.Type == CustomOptionType.Guesser);
        }
        else if (ModOption.GameMode is CustomGameModes.Classic or CustomGameModes.Anonymous)
        {
            options = options.Where(x => !(x.Type == CustomOptionType.Guesser));
        }

        foreach (var option in options)
            if (option.Parent == null)
            {
                var line = $"{option.GetName()}: {option.GetString()}";
                if (type == CustomOptionType.Modifier) line += buildModifierExtras(option);
                sb.AppendLine(line);
            }
            else if (option.Parent.GetSelection() > 0)
            {
                if (option.Id == 30170) //Deputy
                    sb.AppendLine($"- {Cs(Sheriff.color, "Deputy".Translate())}: {option.GetString()}");
                else if (option.Id == 20142)
                    sb.AppendLine($"- {Cs(Jackal.color, "jackalSwoopChance".Translate())}: {option.GetString()}");
                else if (option.Id == 20135) //Sidekick
                    sb.AppendLine($"- {Cs(Jackal.color, "Sidekick".Translate())}: {option.GetString()}");
            }

        if (headerOnly) return sb.ToString();
        sb = new StringBuilder();

        foreach (var option in options)
        {
            if (option.Parent != null)
            {
                if (!option.IsEnbaled()) continue;

                var indentLevel = 0;
                var currentParent = option.Parent;
                while (currentParent != null)
                {
                    indentLevel++;
                    currentParent = currentParent.Parent;
                }

                var indent = new string(' ', indentLevel * 3);
                sb.AppendLine($"{indent} - {option.GetName()}: {option.GetString()}");
            }
            else
            {
                if (option == CustomOptionHolder.modifiersCountMin)
                {
                    var optionName = Cs(new Color32(204, 204, 0, 255), "CrewmateRolesText".Translate());
                    var neutralMin = CustomOptionHolder.neutralRolesCountMin.GetSelection();
                    var neutralMax = CustomOptionHolder.neutralRolesCountMax.GetSelection();
                    if (RoleDraft.isEnabled) neutralMin = neutralMax;

                    var min = Math.Max(0, PlayerControl.AllPlayerControls.Count - neutralMax - ModOption.NumImpostors);
                    var max = Math.Max(0, PlayerControl.AllPlayerControls.Count - neutralMin - ModOption.NumImpostors);
                    var optionValue = min == max ? $"{max}" : $"{min} ~ {max}";
                    sb.AppendLine($"{optionName}: {optionValue}");
                }
                else if (option == CustomOptionHolder.neutralRolesCountMax)
                {
                    var optionName = Cs(new Color32(204, 204, 0, 255), "NeutralRolesText".Translate());
                    var min = CustomOptionHolder.neutralRolesCountMin.GetSelection();
                    var max = CustomOptionHolder.neutralRolesCountMax.GetSelection();
                    if (RoleDraft.isEnabled) min = max;
                    if (min > max) min = max;
                    var optionValue = min == max ? $"{min}" : $"{min} ~ {max}";

                    var killerMin = CustomOptionHolder.killerNeutralRolesCountMin.GetSelection() - 1;
                    var killerMax = CustomOptionHolder.killerNeutralRolesCountMax.GetSelection() - 1;
                    if (RoleDraft.isEnabled) killerMin = killerMax;
                    var min2 = Mathf.Min(killerMin, min);
                    var max2 = Mathf.Min(killerMax, max);
                    if (min2 > max2) min2 = max2;
                    var count = killerMin + killerMax;
                    var optionValue2 = count <= -1 ? "Random".Translate() : min2 == max2 ? $"{min2}" : $"{min2} ~ {max2}";

                    sb.AppendLine($"{optionName}: {optionValue}  ({"NeutralKillerRolesCount".Translate()}: {optionValue2})");
                }
                else if (option == CustomOptionHolder.killerNeutralRolesCountMax)
                {
                    var optionName = Cs(new Color32(204, 204, 0, 255), "ImpostorRolesText".Translate());
                    sb.AppendLine($"{optionName}: {ModOption.NumImpostors}");
                }
                else if (option == CustomOptionHolder.modifiersCountMax)
                {
                    var optionName = Cs(new Color32(204, 204, 0, 255), "ModifierRolesText".Translate());
                    var min = CustomOptionHolder.modifiersCountMin.GetSelection();
                    var max = CustomOptionHolder.modifiersCountMax.GetSelection();
                    if (min > max) min = max;
                    var optionValue = min == max ? $"{max}" : $"{min} ~ {max}";
                    sb.AppendLine($"{optionName}: {optionValue}");
                }
                else if (option == CustomOptionHolder.neutralRolesCountMin ||
                         option == CustomOptionHolder.killerNeutralRolesCountMin)
                {
                }
                else
                {
                    if (option.IsHeader) sb.AppendLine();
                    sb.AppendLine($"{option.GetName()}: {option.GetString()}");
                }
            }
        }

        return sb.ToString();
    }

    public static string buildAllOptions(string vanillaSettings = "", bool hideExtras = false)
    {
        if (vanillaSettings == "")
            vanillaSettings = GameOptionsManager.Instance.CurrentGameOptions.ToHudString(PlayerControl.AllPlayerControls.Count);
        var counter = Main.optionsPage;
        var hudString = counter != 0 && !hideExtras
            ? Cs(DateTime.Now.Second % 2 == 0 ? Color.white : Color.red, "useScrollWheel".Translate())
            : "";

        maxPage = 8;
        switch (counter)
        {
            case 0:
                hudString += (!hideExtras ? "" : "page1".Translate()) + vanillaSettings;
                break;
            case 1:
                hudString += "page2".Translate() + buildOptionsOfType(CustomOptionType.General, false);
                break;
            case 2:
                hudString += "page3".Translate() + buildRoleOptions();
                break;
            case 3:
                hudString += "page4".Translate() + buildOptionsOfType(CustomOptionType.Impostor, false);
                break;
            case 4:
                hudString += "page5".Translate() + buildOptionsOfType(CustomOptionType.Neutral, false);
                break;
            case 5:
                hudString += "page6".Translate() + buildOptionsOfType(CustomOptionType.Crewmate, false);
                break;
            case 6:
                hudString += "page7".Translate() + buildOptionsOfType(CustomOptionType.Modifier, false);
                break;
            case 7:
                hudString += "page8".Translate() + buildOptionsOfType(CustomOptionType.GhostRole, false);
                break;
        }

        if (!hideExtras || counter != 0) hudString += string.Format("pressTabForMore".Translate(), counter + 1, maxPage);
        return hudString;
    }

    [HarmonyPatch(typeof(IGameOptionsExtensions), nameof(IGameOptionsExtensions.ToHudString))]
    private static void Postfix(ref string __result)
    {
        if (GameOptionsManager.Instance.currentGameOptions.GameMode == GameModes.HideNSeek)
            return; // Allow Vanilla Hide N Seek
        __result = buildAllOptions(__result);
    }
}

[HarmonyPatch]
public class AddToKillDistanceSetting
{
    [HarmonyPatch(typeof(GameOptionsData), nameof(GameOptionsData.AreInvalid))]
    [HarmonyPrefix]
    public static bool Prefix(GameOptionsData __instance, ref int maxExpectedPlayers)
    {
        //making the killdistances bound check higher since extra short is added
        return __instance.MaxPlayers > maxExpectedPlayers || __instance.NumImpostors < 1
                                                          || __instance.NumImpostors > 3
                                                          || __instance.KillDistance < 0
                                                          || __instance.KillDistance >= GameOptionsData.KillDistances.Count
                                                          || __instance.PlayerSpeedMod <= 0f
                                                          || __instance.PlayerSpeedMod > 3f;
    }

    [HarmonyPatch(typeof(NormalGameOptionsV07), nameof(NormalGameOptionsV07.AreInvalid))]
    [HarmonyPrefix]
    public static bool Prefix(NormalGameOptionsV07 __instance, ref int maxExpectedPlayers)
    {
        return __instance.MaxPlayers > maxExpectedPlayers || __instance.NumImpostors < 1
                                                          || __instance.NumImpostors > 3
                                                          || __instance.KillDistance < 0
                                                          || __instance.KillDistance >= GameOptionsData.KillDistances.Count
                                                          || __instance.PlayerSpeedMod <= 0f
                                                          || __instance.PlayerSpeedMod > 3f;
    }

    [HarmonyPatch(typeof(StringOption), nameof(StringOption.OnEnable))]
    [HarmonyPrefix]
    public static void Prefix(StringOption __instance)
    {
        //prevents indexoutofrange exception breaking the setting if long happens to be selected
        //when host opens the laptop
        if (__instance.Title == StringNames.GameKillDistance && __instance.Value == 3)
        {
            __instance.Value = 1;
            GameOptionsManager.Instance.currentNormalGameOptions.KillDistance = 1;
            GameManager.Instance.LogicOptions.SyncOptions();
        }
    }

    [HarmonyPatch(typeof(StringOption), nameof(StringOption.OnEnable))]
    [HarmonyPostfix]
    public static void Postfix(StringOption __instance)
    {
        if (__instance.Title == StringNames.GameKillDistance && __instance.Values.Count == 3)
            __instance.Values = new Il2CppStructArray<StringNames>(
                [
                    (StringNames)49999, StringNames.SettingShort, StringNames.SettingMedium, StringNames.SettingLong
                ]);
    }

    [HarmonyPatch(typeof(IGameOptionsExtensions), nameof(IGameOptionsExtensions.AppendItem),
        typeof(Il2CppSystem.Text.StringBuilder), typeof(StringNames), typeof(string))]
    [HarmonyPrefix]
    public static void Prefix(ref StringNames stringName, ref string value)
    {
        if (stringName == StringNames.GameKillDistance)
        {
            int index;
            if (GameOptionsManager.Instance.currentGameMode == GameModes.Normal)
                index = GameOptionsManager.Instance.currentNormalGameOptions.KillDistance;
            else
            {
                index = GameOptionsManager.Instance.currentHideNSeekGameOptions.KillDistance;
            }
            value = GameOptionsData.KillDistanceStrings[index];
        }
    }

    [HarmonyPatch(typeof(TranslationController), nameof(TranslationController.GetString), typeof(StringNames),
        typeof(Il2CppReferenceArray<Il2CppSystem.Object>))]
    [HarmonyPriority(Priority.Last)]
    public static bool Prefix(ref string __result, ref StringNames id)
    {
        if ((int)id == 49999)
        {
            __result = "KillDistancesVeryShort".Translate();
            return false;
        }

        return true;
    }

    public static void addKillDistance()
    {
        GameOptionsData.KillDistances = new Il2CppStructArray<float>([0.6f, 1f, 1.8f, 2.5f]);
        GameOptionsData.KillDistanceStrings = new Il2CppStringArray(["Very Short", "Short", "Medium", "Long"]);
    }
}

[HarmonyPatch(typeof(KeyboardJoystick), nameof(KeyboardJoystick.Update))]
public static class GameOptionsNextPagePatch
{
    public static void Postfix(KeyboardJoystick __instance)
    {
        var page = Main.optionsPage;
        if (Input.GetKeyDown(KeyCode.Tab)) Main.optionsPage = (Main.optionsPage + 1) % 8;
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) Main.optionsPage = 0;
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) Main.optionsPage = 1;
        if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) Main.optionsPage = 2;
        if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) Main.optionsPage = 3;
        if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) Main.optionsPage = 4;
        if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) Main.optionsPage = 5;
        if (Input.GetKeyDown(KeyCode.Alpha7) || Input.GetKeyDown(KeyCode.Keypad7)) Main.optionsPage = 6;
        if (Input.GetKeyDown(KeyCode.Alpha8) || Input.GetKeyDown(KeyCode.Keypad8)) Main.optionsPage = 7;
        if (Input.GetKeyDown(ModInputManager.showOptionPageInput.keyCode)) HudManagerUpdate.ToggleSettings(HudManager.Instance);
        if (Main.optionsPage >= GameOptionsDataPatch.maxPage) Main.optionsPage = 0;

        if (page != Main.optionsPage)
        {
            var position = (Vector3)FastDestroyableSingleton<HudManager>.Instance?.GameSettings?.transform.localPosition;
            FastDestroyableSingleton<HudManager>.Instance.GameSettings.transform.localPosition = new Vector3(position.x, 2.9f, position.z);
        }
    }
}

[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
public class GameSettingsScalePatch
{
    public static void Prefix(HudManager __instance)
    {
        if (__instance.GameSettings != null) __instance.GameSettings.fontSize = 1.2f;
    }
}

// This class is taken and adapted from Town of Us Reactivated, https://github.com/eDonnes124/Town-Of-Us-R/blob/master/source/Patches/CustomOption/Patches.cs, Licensed under GPLv3
[HarmonyPatch(typeof(HudManager), nameof(HudManager.Update))]
public class HudManagerUpdate
{
    public static float
        MinX, /*-5.3F*/
        OriginalY = 2.9F,
        MinY = 2.9F;

    public static Scroller Scroller;
    private static Vector3 LastPosition;
    private static float lastAspect;
    private static bool setLastPosition;

    private static readonly TextMeshPro[] settingsTMPs = new TextMeshPro[4];
    private static GameObject settingsBackground;

    private static PassiveButton toggleSettingsButton;
    private static GameObject toggleSettingsButtonObject;

    public static void Prefix(HudManager __instance)
    {
        if (__instance.GameSettings?.transform == null) return;

        // Sets the MinX position to the left edge of the screen + 0.1 units
        var safeArea = Screen.safeArea;
        var aspect = Mathf.Min(Camera.main.aspect, safeArea.width / safeArea.height);
        var safeOrthographicSize = CameraSafeArea.GetSafeOrthographicSize(Camera.main);
        MinX = 0.1f - (safeOrthographicSize * aspect);

        if (!setLastPosition || aspect != lastAspect)
        {
            LastPosition = new Vector3(MinX, MinY);
            lastAspect = aspect;
            setLastPosition = true;
            if (Scroller != null) Scroller.ContentXBounds = new FloatRange(MinX, MinX);
        }

        CreateScroller(__instance);

        Scroller.gameObject.SetActive(__instance.GameSettings.gameObject.activeSelf);

        if (!Scroller.gameObject.active) return;

        var rows = __instance.GameSettings.text.Count(c => c == '\n');
        var LobbyTextRowHeight = 0.12F;
        var maxY = Mathf.Max(MinY, (rows * LobbyTextRowHeight) + ((rows - 38) * LobbyTextRowHeight));

        Scroller.ContentYBounds = new FloatRange(MinY, maxY);

        // Prevent scrolling when the player is interacting with a menu
        if (PlayerControl.LocalPlayer?.CanMove != true)
        {
            __instance.GameSettings.transform.localPosition = LastPosition;

            return;
        }

        if (__instance.GameSettings.transform.localPosition.x != MinX ||
            __instance.GameSettings.transform.localPosition.y < MinY) return;

        LastPosition = __instance.GameSettings.transform.localPosition;
    }

    private static void CreateScroller(HudManager __instance)
    {
        if (Scroller != null) return;

        var target = __instance.GameSettings.transform;

        Scroller = new GameObject("SettingsScroller").AddComponent<Scroller>();
        Scroller.transform.SetParent(__instance.GameSettings.transform.parent);
        Scroller.gameObject.layer = 5;

        Scroller.transform.localScale = Vector3.one;
        Scroller.allowX = false;
        Scroller.allowY = true;
        Scroller.active = true;
        Scroller.velocity = new Vector2(0, 0);
        Scroller.ScrollbarYBounds = new FloatRange(0, 0);
        Scroller.ContentXBounds = new FloatRange(MinX, MinX);
        Scroller.enabled = true;

        Scroller.Inner = target;
        target.SetParent(Scroller.transform);
    }

    [HarmonyPrefix]
    public static void Prefix2(HudManager __instance)
    {
        if (!settingsTMPs[0]) return;
        foreach (var tmp in settingsTMPs) tmp.text = "";
        var settingsString = GameOptionsDataPatch.buildAllOptions(hideExtras: true);
        var blocks = settingsString.Split(["\n"], StringSplitOptions.None);

        var curString = "";
        var j = 0;
        var maxLines = IsCN() ? 36 : 40;
        var consecutiveEmptyLines = 0;

        for (var i = 0; i < blocks.Length; i++)
        {
            var curBlock = blocks[i];
            bool isEmpty = string.IsNullOrEmpty(curBlock);

            if (isEmpty) consecutiveEmptyLines++;
            else consecutiveEmptyLines = 0;

            int blockLines = isEmpty ? 1 : lineCount(curBlock);
            bool overFlow = blockLines + lineCount(curString) > maxLines;
            bool forceNewColumn = consecutiveEmptyLines >= 2;

            if (!forceNewColumn && !overFlow)
            {
                if (IsCN() && !isEmpty)
                    curBlock = $"<line-height=110%>{curBlock}</line-height>";

                curString += curBlock + "\n";
            }
            else
            {
                if (j < settingsTMPs.Length)
                    settingsTMPs[j].text = curString;
                j++;

                curString = "";
                consecutiveEmptyLines = 0;
                if (!forceNewColumn)
                {
                    if (IsCN() && !isEmpty)
                        curBlock = $"<line-height=110%>{curBlock}</line-height>";
                    curString = curBlock + "\n";
                }
            }
        }

        if (j < settingsTMPs.Length)
            settingsTMPs[j].text = curString;
        var blockCount = 0;
        foreach (var tmp in settingsTMPs)
            if (!string.IsNullOrEmpty(tmp.text)) blockCount++;

        for (var i = 0; i < blockCount; i++)
            settingsTMPs[i].transform.localPosition = new Vector3((-blockCount * 1.2f) + (2.7f * i), 2.5f, -500f);
    }

    public static void OpenSettings(HudManager __instance)
    {
        if (__instance.FullScreen == null || (MapBehaviour.Instance && MapBehaviour.Instance.IsOpen)
                                          /*|| AmongUsClient.Instance.GameState != InnerNet.InnerNetClient.GameStates.Started*/
                                          || GameOptionsManager.Instance.currentGameOptions.GameMode ==
                                          GameModes.HideNSeek) return;
        settingsBackground = UObject.Instantiate(__instance.FullScreen.gameObject, __instance.transform);
        settingsBackground.SetActive(true);
        var renderer = settingsBackground.GetComponent<SpriteRenderer>();
        renderer.color = new Color(0.2f, 0.2f, 0.2f, 0.9f);
        renderer.enabled = true;

        for (var i = 0; i < settingsTMPs.Length; i++)
        {
            settingsTMPs[i] = UObject.Instantiate(__instance.KillButton.cooldownTimerText, __instance.transform);
            settingsTMPs[i].alignment = TextAlignmentOptions.TopLeft;
            settingsTMPs[i].enableWordWrapping = false;
            settingsTMPs[i].transform.localScale = Vector3.one * 0.25f;
            settingsTMPs[i].gameObject.SetActive(true);
        }
    }

    public static void CloseSettings()
    {
        foreach (var tmp in settingsTMPs)
            if (tmp)
                tmp.gameObject.Destroy();

        if (settingsBackground) settingsBackground.Destroy();
    }

    public static void ToggleSettings(HudManager __instance)
    {
        if (settingsTMPs[0]) CloseSettings();
        else OpenSettings(__instance);
    }

    public static void Postfix(HudManager __instance)
    {
        if (!toggleSettingsButton || !toggleSettingsButtonObject)
        {
            // add a special button for settings viewing:
            toggleSettingsButtonObject = UObject.Instantiate(__instance.MapButton.gameObject, __instance.MapButton.transform.parent);
            toggleSettingsButtonObject.transform.localPosition = __instance.MapButton.transform.localPosition + new Vector3(0, -0.66f, -500f);
            var renderer = toggleSettingsButtonObject.GetComponent<SpriteRenderer>();
            renderer.sprite = new ResourceSprite("TheOtherRoles.Resources.CurrentSettingsButton.png", 180f);
            toggleSettingsButton = toggleSettingsButtonObject.GetComponent<PassiveButton>();
            toggleSettingsButton.OnClick.RemoveAllListeners();
            toggleSettingsButton.OnClick.AddListener((Action)(() => ToggleSettings(__instance)));
            _ = CustomButton.SetKeyGuideOnSmallButton(toggleSettingsButtonObject, ModInputManager.showOptionPageInput.keyCode);
        }

        toggleSettingsButtonObject.SetActive(__instance.MapButton.gameObject.active && !IsHideNSeek && !(MapBehaviour.Instance && MapBehaviour.Instance.IsOpen));
        toggleSettingsButtonObject.transform.localPosition = __instance.MapButton.transform.localPosition + new Vector3(0, -0.66f, -500f);
    }

    private static PassiveButton rolesSummaryButton;
    private static GameObject rolesSummaryButtonObject;

    [HarmonyPostfix]
    public static void Postfix2(HudManager __instance)
    {
        if (!rolesSummaryButton || !rolesSummaryButtonObject)
        {
            // add a special button for settings viewing:
            rolesSummaryButtonObject = UObject.Instantiate(__instance.MapButton.gameObject, __instance.MapButton.transform.parent);
            rolesSummaryButtonObject.transform.localPosition = __instance.MapButton.transform.localPosition + new Vector3(0, -1.31f, -500f);
            var renderer = rolesSummaryButtonObject.GetComponent<SpriteRenderer>();
            renderer.sprite = new ResourceSprite("TheOtherRoles.Resources.HelpButton.png", 100f);
            rolesSummaryButton = rolesSummaryButtonObject.GetComponent<PassiveButton>();
            rolesSummaryButton.OnClick.RemoveAllListeners();
            rolesSummaryButton.OnClick.AddListener((Action)(() =>
            {
                Modules.UI.Help.HelpScreen.Toggle();
            }));
            _ = CustomButton.SetKeyGuideOnSmallButton(rolesSummaryButtonObject, ModInputManager.helpInput.keyCode);
        }

        rolesSummaryButtonObject.SetActive(__instance.MapButton.gameObject.active && !IsHideNSeek && !(MapBehaviour.Instance && MapBehaviour.Instance.IsOpen));
        rolesSummaryButtonObject.transform.localPosition = __instance.MapButton.transform.transform.localPosition + new Vector3(0, -1.31f, -500f);
    }
}
