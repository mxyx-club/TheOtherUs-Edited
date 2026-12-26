using TheOtherRoles.Modules.UI;
using UnityEngine.Events;
using Button = UnityEngine.UI.Button;

namespace TheOtherRoles.Options;

public class RolePickOptionItem : CustomOption
{
    private static List<RoleInfo> candidateRoles;
    private static HashSet<RoleId> candidateIds;
    private static int candidateOptionCount = -1;

    private readonly List<RoleId> selected = new();

    private GameObject editButtonObject;

    private const int NativeRowSortingOrder = 0;
    private static readonly Color EditButtonColor = new(0.24f, 0.3f, 0.55f, 1f);

    public IReadOnlyList<RoleId> Selected => selected;

    public int Count => selected.Count;

    public static IReadOnlyList<RoleInfo> CandidateRoles
    {
        get
        {
            EnsureCandidates();
            return candidateRoles;
        }
    }

    private readonly List<RoleId> defaultRoles;

    public RolePickOptionItem(int id, CustomOptionType type, string name, CustomOption parent = null,
        bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "", List<RoleId> defaultRoles = null)
        : base(id, type, name, parent, isHeader, isHidden, onChange, format)
    {
        this.defaultRoles = defaultRoles != null ? new List<RoleId>(defaultRoles) : new List<RoleId>();
        LoadValueFromDoc(CurrentPreset, new List<RoleId>(this.defaultRoles));
    }

    public override ValueKind Kind => ValueKind.RoleSet;

    protected override void ApplyTypedValue(object raw, bool notify)
    {
        if (raw is List<RoleId> roles) ApplyFromHost(roles);
    }

    public override object ToStoreValue() => new List<RoleId>(selected);

    public override void ReloadFromPreset(int preset) => LoadValueFromDoc(preset, new List<RoleId>(defaultRoles));

    private static void EnsureCandidates()
    {
        var roleOptionCount = RoleIdOptions.Count;
        if (candidateRoles != null && candidateOptionCount == roleOptionCount) return;
        candidateOptionCount = roleOptionCount;
        candidateRoles = RoleInfo.allRoleInfos
            .Where(r => r.roleType is RoleType.Impostor or RoleType.Neutral or RoleType.Crewmate)
            .Where(r => GetRoleOption(r.roleId) != null)
            .OrderBy(r => (int)r.roleType)
            .ThenBy(r => GetRoleOption(r.roleId)?.Id ?? int.MaxValue)
            .ToList();
        candidateIds = candidateRoles.Select(r => r.roleId).ToHashSet();
    }

    private static bool IsKnownPickableRole(RoleId roleId)
        => RoleInfo.RoleInfoById.TryGetValue(roleId, out var info)
           && info.roleType is RoleType.Impostor or RoleType.Neutral or RoleType.Crewmate;

    public static bool IsCandidate(RoleId roleId)
    {
        EnsureCandidates();
        return candidateIds != null && candidateIds.Contains(roleId);
    }

    private static RoleInfo GetRoleInfo(RoleId roleId)
        => RoleInfo.RoleInfoById.TryGetValue(roleId, out var info) ? info : null;

    private void SortSelected()
    {
        selected.Sort((a, b) => ((int)a).CompareTo((int)b));
    }

    public override void OnPresetChanged() => ReloadFromPreset(Preset);

    public override int GetQuantity() => selected.Count;

    public override string GetString()
    {
        if (selected.Count == 0) return "rolePickNone".Translate();
        return string.Join(", ", selected.Select(roleId =>
        {
            var info = GetRoleInfo(roleId);
            return info == null ? ((int)roleId).ToString() : Cs(info.color, info.Name);
        }));
    }

    public string GetShortString()
    {
        if (selected.Count == 0) return "rolePickNone".Translate();
        var names = selected.Take(2).Select(roleId => GetRoleInfo(roleId)?.Name ?? ((int)roleId).ToString());
        var text = string.Join(", ", names);
        if (selected.Count > 2) text += $" +{selected.Count - 2}";
        return text;
    }

    public bool IsSelected(RoleId roleId) => selected.Contains(roleId);

    public bool CanEditLocal()
        => AmongUsClient.Instance?.AmHost == true && PlayerControl.LocalPlayer != null;

    public void Toggle(RoleId roleId)
    {
        if (!CanEditLocal() || !IsCandidate(roleId)) return;
        if (!selected.Remove(roleId)) selected.Add(roleId);
        SaveAndShare();
    }

    public void SelectAll()
    {
        if (!CanEditLocal()) return;
        selected.Clear();
        selected.AddRange(CandidateRoles.Select(r => r.roleId));
        SortSelected();
        SaveAndShare();
    }

    public void ClearSelection()
    {
        if (!CanEditLocal()) return;
        if (selected.Count == 0) return;
        selected.Clear();
        SaveAndShare();
    }

    private void SaveAndShare()
    {
        SortSelected();
        try { OnChange?.Invoke(this); } catch { }
        PersistFromLocalChange();
        RolePickPickerScreen.RefreshIfOpen(this);
    }

    public void ApplyFromHost(IEnumerable<RoleId> roles)
    {
        EnsureCandidates();
        selected.Clear();
        if (roles != null)
        {
            foreach (var roleId in roles)
                if (IsKnownPickableRole(roleId) && !selected.Contains(roleId)) selected.Add(roleId);
        }
        SortSelected();
        RefreshDisplay();
        RolePickPickerScreen.RefreshIfOpen(this);
    }

    public void ImportRoles(IEnumerable<RoleId> roles)
    {
        ApplyFromHost(roles);
        PersistFromLocalChange();
    }

    private void PersistFromLocalChange()
    {
        SavePickToStore();
        RefreshDisplay();
        ShareRolePickChange(Id);
        GameOptionsMenuUpdatePatch.update = true;
    }

    private void SavePickToStore()
    {
        PersistOptionValue(this);
    }

    public static void ReloadAllFromStore()
    {
        foreach (var pick in Options.OfType<RolePickOptionItem>())
            pick.ReloadFromPreset(Preset);
    }

    public void SetupRow(StringOption stringOption)
    {
        if (stringOption == null) return;

        var plus = stringOption.transform.FindChild("Plus_TMP");
        var minus = stringOption.transform.FindChild("Minus_TMP");
        if (plus != null) plus.gameObject.SetActive(false);
        if (minus != null) minus.gameObject.SetActive(false);

        if (stringOption.ValueText != null)
        {
            var valueText = stringOption.ValueText;
            valueText.enabled = true;
            valueText.gameObject.SetActive(true);
            valueText.alignment = TextAlignmentOptions.Center;
            valueText.enableAutoSizing = true;
            valueText.fontSize = 1.5f;
            valueText.fontSizeMax = 1.8f;
            valueText.fontSizeMin = 0.8f;
            valueText.enableWordWrapping = false;
            valueText.overflowMode = TextOverflowModes.Overflow;
            valueText.fontStyle = FontStyles.Bold;
            valueText.rectTransform.sizeDelta = new Vector2(1.9f, 0.3f);
            valueText.text = GetShortString();
        }

        if (editButtonObject != null) return;

        var anchor = stringOption.transform.FindChild("Value_TMP");
        var anchorPos = anchor != null ? anchor.localPosition : new Vector3(1.2f, 0f, 0f);
        var buttonPos = new Vector3(anchorPos.x + 0.22f, 0f, 0f);
        editButtonObject = UnityHelper.CreateObject("RolePickEditButton", stringOption.transform, buttonPos);

        var buttonSize = new Vector2(1.95f, 0.36f);
        var renderer = editButtonObject.AddComponent<SpriteRenderer>();
        renderer.sprite = MetaScreen.ButtonBorderSprite;
        renderer.drawMode = SpriteDrawMode.Sliced;
        renderer.size = buttonSize;
        renderer.color = EditButtonColor;
        renderer.sortingOrder = NativeRowSortingOrder;
        renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        var collider = editButtonObject.AddComponent<BoxCollider2D>();
        collider.size = buttonSize;

        var button = editButtonObject.AddComponent<PassiveButton>();
        button.OnClick = new Button.ButtonClickedEvent();
        button.OnMouseOver = new UnityEvent();
        button.OnMouseOut = new UnityEvent();
        button.OnClick.AddListener((UnityAction)(() =>
        {
            if (CanEditLocal()) RolePickPickerScreen.Open(this);
        }));
        button.OnMouseOver.AddListener((UnityAction)(() => renderer.color = new Color(0f, 1f, 42f / 255f)));
        button.OnMouseOut.AddListener((UnityAction)(() => renderer.color = EditButtonColor));

        RefreshDisplay();
    }

    public override void RefreshDisplay()
    {
        base.RefreshDisplay();
        if (OptionBehaviour is not null and StringOption stringOption && stringOption.ValueText != null)
        {
            stringOption.Value = stringOption.oldValue = 0;
            stringOption.ValueText.text = GetShortString();
        }
    }

    public static void ClosePicker() => RolePickPickerScreen.Close();
}

internal static class RolePickPickerScreen
{
    private static readonly Vector2 WindowSize = new(7.8f, 5.4f);
    private const int Columns = 4;
    private const float CellWidth = 1.62f;
    private const float CellHeight = 0.38f;

    private static readonly Color CellSelected = new(0.16f, 0.42f, 0.75f, 1f);
    private static readonly Color CellNormal = new(0.22f, 0.22f, 0.28f, 1f);
    private static readonly Color ActionColor = new(0.24f, 0.3f, 0.55f, 1f);
    private static readonly Color DoneColor = new(0.18f, 0.45f, 0.28f, 1f);
    private static readonly Color CloseColor = new(0.55f, 0.2f, 0.2f, 1f);

    private static MetaScreen screen;
    private static RolePickOptionItem option;
    private static Dictionary<RoleId, MSButton> cells;
    private static Dictionary<RoleType, MSString> groupHeaders;
    private static MSString countLabel;

    public static Color CellColor(bool isSelected) => isSelected ? CellSelected : CellNormal;

    public static void Open(RolePickOptionItem target)
    {
        if (target == null || !target.CanEditLocal()) return;
        var hud = HudManager.Instance;
        if (hud == null) return;

        Close();
        option = target;

        screen = MetaScreen.GenerateWindow(WindowSize, hud.transform, new Vector3(0f, 0f, -400f), true);
        screen.ApplyFitScale();

        var designer = new MetaScreen.MSDesigner(screen, WindowSize, 0f);
        designer.AddTopic(new MSString(WindowSize.x - 1.2f, option.GetName(),
            2.0f, 1.6f, TextAlignmentOptions.Center, FontStyles.Bold)
        { RowHeight = 0.38f });
        designer.CustomUse(0f);

        countLabel = new MSString(WindowSize.x - 0.4f, CountText(option),
            1.1f, 0.85f, TextAlignmentOptions.Center, FontStyles.Normal)
        { RowHeight = 0.24f };
        designer.AddTopic(countLabel);
        designer.CustomUse(0.02f);

        designer.AddTopic(
            new MSButton(1.15f, 0.3f, "rolePickSelectAll".Translate(), FontStyles.Normal, () => option.SelectAll(), ActionColor),
            new MSMargin(0.08f),
            new MSButton(1.15f, 0.3f, "rolePickClear".Translate(), FontStyles.Normal, () => option.ClearSelection(), ActionColor),
            new MSMargin(0.08f),
            new MSButton(1.15f, 0.3f, "rolePickDone".Translate(), FontStyles.Normal, Close, DoneColor));
        designer.CustomUse(0.03f);

        var closeObj = UnityHelper.CreateObject("RolePickClose", screen.screen.transform,
            new Vector3(WindowSize.x * 0.5f - 0.35f, WindowSize.y * 0.5f - 0.35f, -10f));
        var closeButton = MetaScreen.SetUpButton(closeObj, new Vector2(0.45f, 0.45f), "×", CloseColor);
        closeButton.OnClick.AddListener((UnityAction)Close);

        const float scrollMargin = 0.16f;
        const float scrollTopGap = 0.06f;
        var scrollHeight = WindowSize.y - designer.Used - scrollMargin - scrollTopGap;
        var scrollCenterY = WindowSize.y * 0.5f - designer.Used - scrollTopGap - scrollHeight * 0.5f;
        var scrollDesigner = screen.CreateScrollArea(
            new Vector2(WindowSize.x - 0.4f, scrollHeight),
            new Vector3(0f, scrollCenterY, -10f));
        scrollDesigner.CustomUse(0.05f);

        cells = new Dictionary<RoleId, MSButton>();
        groupHeaders = new Dictionary<RoleType, MSString>();
        var teamOrder = new (RoleType team, string titleKey, Color color)[]
        {
            (RoleType.Impostor, "ImpostorRolesText", Palette.ImpostorRed),
            (RoleType.Neutral, "NeutralRolesText", new Color(1f, 0.7f, 0f)),
            (RoleType.Crewmate, "CrewmateRolesText", Palette.CrewmateBlue),
        };
        var cards = new List<(float top, float height, Color color)>();
        Transform cardParent = null;
        var cardWidth = WindowSize.x - 0.4f;
        var rowInset = 0.12f;
        const float cardPadY = 0.2f;

        foreach (var (team, titleKey, teamColor) in teamOrder)
        {
            // 已选的职业优先排在前面，其余保持阵营内原顺序（按选项 ID）。
            var roles = RolePickOptionItem.CandidateRoles
                .Where(r => r.roleType == team)
                .OrderByDescending(r => option.IsSelected(r.roleId))
                .ToList();
            if (roles.Count == 0) continue;

            var picked = roles.Count(r => option.IsSelected(r.roleId));
            scrollDesigner.CustomUse(cardPadY);
            var top = scrollDesigner.CurrentOrigin.y + cardPadY;

            var header = new MSString(cardWidth - 0.34f, GroupHeaderText(titleKey, teamColor, picked, roles.Count),
                1.55f, 1.15f, TextAlignmentOptions.Left, FontStyles.Bold)
            { RowHeight = 0.42f };
            groupHeaders[team] = header;
            scrollDesigner.AddTopic(header);
            scrollDesigner.CustomUse(0.1f);

            for (var start = 0; start < roles.Count; start += Columns)
            {
                var rowContents = new List<MetaContent> { new MSMargin(rowInset) };
                for (var i = start; i < Math.Min(start + Columns, roles.Count); i++)
                {
                    var role = roles[i];
                    var roleId = role.roleId;
                    var cell = new MSButton(CellWidth, CellHeight, role.Name, FontStyles.Normal,
                        () => option?.Toggle(roleId), CellNormal);
                    cells[roleId] = cell;
                    rowContents.Add(cell);
                }
                rowContents.Add(new MSMargin(rowInset));
                scrollDesigner.AddTopic(rowContents.ToArray());
            }

            var bottom = scrollDesigner.CurrentOrigin.y - cardPadY;
            scrollDesigner.CustomUse(cardPadY);
            if (cardParent == null)
            {
                var firstCell = cells[roles[0].roleId];
                if (firstCell.button != null)
                    cardParent = firstCell.button.transform.parent; // ScrollView/Inner
            }
            cards.Add((top, top - bottom, teamColor));
            scrollDesigner.CustomUse(0.24f);
        }

        var cardRenderers = new List<SpriteRenderer>();
        var cardObjects = new List<(GameObject obj, float top, float bottom)>();
        if (cardParent != null)
        {
            foreach (var (top, height, teamColor) in cards)
            {
                var cardObj = UnityHelper.CreateObject("RolePickGroupCard", cardParent, Vector3.zero);
                cardObj.layer = LayerExpansion.GetUILayer();
                var renderer = cardObj.AddComponent<SpriteRenderer>();
                cardRenderers.Add(renderer);
                cardObjects.Add((cardObj, top, top - height));
                renderer.sprite = MetaScreen.PanelBorderSprite;
                renderer.drawMode = SpriteDrawMode.Sliced;
                renderer.size = new Vector2(cardWidth, height);
                renderer.color = new Color(
                    Mathf.Lerp(0.12f, teamColor.r, 0.22f),
                    Mathf.Lerp(0.12f, teamColor.g, 0.22f),
                    Mathf.Lerp(0.14f, teamColor.b, 0.22f), 0.92f);
                cardObj.transform.localPosition = new Vector3(0f, top - height * 0.5f, 0.4f);
            }
        }

        screen.FinishScroll(scrollDesigner);

        foreach (var renderer in cardRenderers)
        {
            if (renderer == null) continue;
            renderer.sortingOrder = 1990;
            renderer.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        }

        var scrollView = screen.screen.transform.FindChild("ScrollView");
        var culler = scrollView != null ? scrollView.GetComponent<ScrollCuller>() : null;
        if (culler != null)
        {
            culler.MinVisibleRatio = 1f;
            foreach (var card in cardObjects) culler.AddEntry(card.obj, card.top, card.bottom);
        }

        foreach (var entry in cells)
        {
            var cell = entry.Value;
            if (cell.button == null) continue;
            var roleId = entry.Key;
            var renderer = cell.button.GetComponent<SpriteRenderer>();
            if (renderer != null)
            {
                cell.button.OnMouseOut.RemoveAllListeners();
                cell.button.OnMouseOut.AddListener((UnityAction)(() =>
                {
                    if (renderer != null && option != null)
                        renderer.color = CellColor(option.IsSelected(roleId));
                }));
            }
        }

        RefreshCells();
    }

    private static string CountText(RolePickOptionItem target)
        => string.Format("rolePickSelectedCount".Translate(), target.Count, RolePickOptionItem.CandidateRoles.Count);

    public static void RefreshIfOpen(RolePickOptionItem target)
    {
        if (screen == null || option != target) return;
        if (screen.screen == null)
        {
            Close();
            return;
        }
        if (!target.CanEditLocal())
        {
            Close();
            return;
        }
        RefreshCells();
    }

    private static string GroupHeaderText(string titleKey, Color teamColor, int picked, int total)
        => Cs(teamColor, $"<b>{titleKey.Translate()}</b>")
           + $"  <size=70%><color=#C8C8C8>{picked}/{total}</color></size>";

    private static void RefreshCells()
    {
        if (option == null) return;
        if (countLabel?.text != null) countLabel.text.text = CountText(option);
        if (groupHeaders != null)
        {
            foreach (var (team, titleKey, teamColor) in new (RoleType, string, Color)[]
                     {
                         (RoleType.Impostor, "ImpostorRolesText", Palette.ImpostorRed),
                         (RoleType.Neutral, "NeutralRolesText", new Color(1f, 0.7f, 0f)),
                         (RoleType.Crewmate, "CrewmateRolesText", Palette.CrewmateBlue),
                     })
            {
                if (!groupHeaders.TryGetValue(team, out var header) || header?.text == null) continue;
                var teamRoles = RolePickOptionItem.CandidateRoles.Where(r => r.roleType == team).ToList();
                var picked = teamRoles.Count(r => option.IsSelected(r.roleId));
                header.text.text = GroupHeaderText(titleKey, teamColor, picked, teamRoles.Count);
            }
        }
        if (cells == null) return;
        foreach (var entry in cells)
        {
            var cell = entry.Value;
            if (cell?.button == null) continue;
            var isSelected = option.IsSelected(entry.Key);
            var renderer = cell.button.GetComponent<SpriteRenderer>();
            if (renderer != null) renderer.color = CellColor(isSelected);
            if (cell.text != null) cell.text.fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
        }
    }

    public static void Close()
    {
        if (screen != null) screen.CloseScreen();
        screen = null;
        option = null;
        cells = null;
        groupHeaders = null;
        countLabel = null;
    }
}

[HarmonyPatch(typeof(GameSettingMenu), "OnDisable")]
internal class RolePickSettingMenuClosePatch
{
    public static void Postfix() => RolePickOptionItem.ClosePicker();
}

[HarmonyPatch(typeof(GameStartManager), nameof(GameStartManager.BeginGame))]
internal class RolePickBeginGameClosePatch
{
    public static void Postfix() => RolePickOptionItem.ClosePicker();
}
