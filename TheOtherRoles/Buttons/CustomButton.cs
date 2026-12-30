using Rewired;
using TheOtherRoles.Patches;
using UnityEngine.Events;
using UnityEngine.UI;
using static TheOtherRoles.Buttons.HudManagerStartPatch;

namespace TheOtherRoles.Buttons;

public class CustomButton
{
    public static IReadOnlyList<CustomButton> Buttons => _buttons;
    private static List<CustomButton> _buttons = new(55);
    private static readonly int Desat = Shader.PropertyToID("_Desat");
    public static bool Started;

    public static Sprite HandcuffedSprite = new ResourceSprite("DeputyHandcuffed.png");
    public static Sprite LockedSprite = HandcuffedSprite;

    public bool IsLocked;
    public bool IsHandcuffRevealed;
    private Action<CustomButton> LockedOnClick;
    private Sprite spriteBeforeHandcuff;

    public bool HandCuffedActive;
    public float HandCuffTime;

    private bool handcuffLatent;

    private Action OnClick;
    private readonly Action InitialOnClick;
    public Func<bool> HasButton;
    public Func<bool> CouldUse;
    private readonly Action OnMeetingEnds;
    public Func<bool> OnEffectCouldUse;
    private readonly Action OnEffectClick;
    private readonly Action OnEffectEnd;

    private Action AidAction;
    private KeyCode? aidHotkey;

    public Sprite Sprite;
    public HudManager hudManager;
    public ActionButton actionButton;
    public ActionButton textTemplate;
    public GameObject actionButtonGameObject;
    public TextMeshPro actionButtonLabelText;
    public Material actionButtonMat;
    public SpriteRenderer actionButtonRenderer;

    public float EffectDuration;
    public bool HasEffect;
    public bool IsEffectActive;
    public bool isHandcuffed;
    public float EffectTimer;
    public Vector3? PositionOffset;

    public KeyCode? hotkey;
    public KeyCode? originalHotkey;
    public TMP_Text ButtonTitle;
    public string buttonText;
    public bool mirror;
    public bool UseGrid;
    public int UseGridPriority;
    public bool showButtonText;
    public float Timer = 15;

    public float _MaxTimer;
    public float MaxTimer
    {
        get
        {
            if (!IsKillButton) return _MaxTimer;
            var time = _MaxTimer;
            if (PlayerControl.LocalPlayer.IsImpostor() && PlayerControl.LocalPlayer == LastImpostor.lastImpostor)
                time -= LastImpostor.deduce;
            time *= Mini.Multiplier;
            return time;
        }
        set => _MaxTimer = value;
    }
    public float Multiplier = 1f;

    private int _lastUsesCount = int.MinValue;
    public int UsesCount = -1;
    public bool IsKillButton;
    public bool IsCoolingDown => Timer <= 0 && !IsEffectActive;

    public CustomButton(
        Action OnClick,
        Func<bool> HasButton,
        Func<bool> CouldUse,
        Action OnMeetingEnds,
        Sprite Sprite,
        HudManager hudManager,
        ActionButton textTemplate,
        KeyCode? hotkey,
        bool HasEffect,
        float EffectDuration,
        Func<bool> onEffectCouldUs,
        Action onEffectClick,
        Action OnEffectEnd,
        bool mirror = false,
        string buttonText = "",
        Vector3? PositionOffset = null,
        bool useGrid = true)
    {
        this.hudManager = hudManager;
        this.OnClick = OnClick;
        InitialOnClick = OnClick;
        this.HasButton = HasButton;
        this.CouldUse = CouldUse;
        this.PositionOffset = PositionOffset;
        this.OnMeetingEnds = OnMeetingEnds;
        this.HasEffect = HasEffect;
        this.EffectDuration = EffectDuration;
        this.OnEffectEnd = OnEffectEnd;
        this.Sprite = Sprite;
        this.mirror = mirror;
        this.hotkey = hotkey;
        this.buttonText = buttonText;
        this.textTemplate = textTemplate;
        UseGrid = useGrid;
        IsKillButton = textTemplate is KillButton;
        actionButton = UObject.Instantiate(textTemplate, textTemplate.transform.parent);
        actionButton.name = "CustomButton";
        actionButtonGameObject = actionButton.gameObject;
        actionButtonRenderer = actionButton.graphic;
        actionButtonMat = actionButtonRenderer.material;
        actionButtonLabelText = actionButton.buttonLabelText;
        showButtonText = actionButtonRenderer.sprite == Sprite || buttonText != "";
        var button = actionButton.GetComponent<PassiveButton>();
        button.OnClick = new Button.ButtonClickedEvent();
        button.OnClick.AddListener((UnityAction)onClickEvent);
        originalHotkey = GetHotKeys(hotkey);
        Timer = 15f;
        SetHotKeyGuide();
        setActive(false);
        OnEffectClick = onEffectClick;
        OnEffectCouldUse = onEffectCouldUs;

        ButtonTitle = UObject.Instantiate(actionButton.cooldownTimerText, actionButton.cooldownTimerText.transform.parent);
        ButtonTitle.text = "";
        ButtonTitle.enableWordWrapping = false;
        ButtonTitle.transform.localScale = Vector3.one * 0.5f;
        ButtonTitle.transform.localPosition += new Vector3(-0.05f, 0.7f, 0);

        if (useGrid)
        {
            var gridContent = actionButton.gameObject.GetComponent<HudContent>();
            gridContent.UpdateSubPriority();
            gridContent.MarkAsKillButtonContent(IsKillButton);
            gridContent.SetPriority(UseGridPriority == 0 ? IsKillButton ? 40 : 25 : UseGridPriority);
            gridContent.IsStaticContent = false;
            HudGrid.Instance?.RegisterContent(gridContent, mirror);
        }

        _buttons.Add(this);
    }

    public CustomButton(Action OnClick,
        Func<bool> HasButton,
        Func<bool> CouldUse,
        Action OnMeetingEnds,
        Sprite Sprite,
        HudManager hudManager,
        ActionButton textTemplate,
        KeyCode? hotkey,
        bool mirror = false,
        string buttonText = "",
        Vector3? PositionOffset = null,
        bool useGrid = true)
        : this(OnClick, HasButton, CouldUse, OnMeetingEnds, Sprite, hudManager, textTemplate, hotkey, false, 0f,
            null, null, null, mirror, buttonText, PositionOffset, useGrid)
    { }

    public CustomButton(Action OnClick,
        Func<bool> HasButton,
        Func<bool> CouldUse,
        Action OnMeetingEnds,
        Sprite Sprite,
        HudManager hudManager,
        ActionButton textTemplate,
        KeyCode? hotkey,
        bool HasEffect,
        float EffectDuration,
        Action OnEffectEnds,
        bool mirror = false,
        string buttonText = "",
        Vector3? PositionOffset = null,
        bool useGrid = true)
        : this(OnClick, HasButton, CouldUse, OnMeetingEnds, Sprite, hudManager, textTemplate, hotkey, HasEffect, EffectDuration,
            () => true, null, OnEffectEnds, mirror, buttonText, PositionOffset, useGrid)
    { }

    public void Destroy()
    {
        if (actionButton)
        {
            if (HudManager.InstanceExists)
            {
                _ = GridArrange.currentChildren.Remove(actionButton.transform);
            }
            UObject.Destroy(ButtonTitle?.gameObject);
            UObject.Destroy(actionButton?.gameObject);
        }
        actionButton = null;
        _buttons.Remove(this);
    }

    public void SetButtonText(string text)
    {
        actionButton.OverrideText(text);
        showButtonText = true;
    }

    public void onClickEvent()
    {
        if (!HasButton()) return;

        actionButtonRenderer.color = new Color(1f, 1f, 1f, 0.3f);

        if (IsLocked)
        {
            LockedOnClick?.Invoke(this);
            return;
        }

        if (!IsEffectActive && Timer < 0 && CouldUse())
        {
            if (isHandcuffed) return;

            OnClick();

            if (handcuffLatent) return;

            if (HasEffect && !IsEffectActive)
            {
                EffectTimer = EffectDuration;
                Timer = EffectDuration;
                actionButton.cooldownTimerText.color = new Color32(0, 204, 0, 255);
                IsEffectActive = true;
            }
        }
        else if (!IsEffectActive && Timer >= 0)
        {
            return;
        }
        else if (IsEffectActive && Timer >= 0 && OnEffectCouldUse?.Invoke() == true)
        {
            OnEffectClick?.Invoke();
        }
    }

    private static readonly Action<CustomButton> HackLockedAction = _ => { };

    public void LockWithAction(Action<CustomButton> lockedOnClick)
    {
        IsLocked = true;
        LockedOnClick = lockedOnClick;
    }

    public void RevealHandcuff(Sprite handcuffSprite)
    {
        if (!IsHandcuffRevealed) spriteBeforeHandcuff = Sprite;
        IsHandcuffRevealed = true;
        Sprite = handcuffSprite;
        actionButton.cooldownTimerText.color = new Color32(0, 204, 0, 255);
    }

    public void Unlock()
    {
        IsLocked = false;
        IsHandcuffRevealed = false;
        LockedOnClick = null;
        if (spriteBeforeHandcuff != null) Sprite = spriteBeforeHandcuff;
        spriteBeforeHandcuff = null;
        actionButton.cooldownTimerText.color = new Color(1, 1, 1);
    }

    public static void HudUpdate()
    {
        try
        {
            _buttons.RemoveAll(b => b == null || b.actionButton == null);
            foreach (var t in Buttons)
            {
                t.Update();
            }
        }
        catch (Exception e)
        {
            Warn($"NullReferenceException from HudUpdate().HasButton(), if theres only one warning its fine\n{e}");
        }
    }

    public static void OnMeetingEnd()
    {
        _buttons.RemoveAll(item => item.actionButton == null);
        Buttons.Do(t =>
        {
            try
            {
                t.OnMeetingEnds();
                t.IsEffectActive = false;
                t.Multiplier = 1f;
                t.actionButton.cooldownTimerText.color = new Color(1, 1, 1);
                t.Update();
            }
            catch (NullReferenceException)
            {
                Warn("NullReferenceException from MeetingEndedUpdate().HasButton(), if theres only one warning its fine");
            }
        });
    }

    public static void Initialize()
    {
        Started = true;
        ResetAllCooldowns(ModOption.ButtonCooldown);
    }

    public static void ResetAllCooldowns(float Time = -1)
    {
        var time = Time == -1 ? ModOption.KillCooldown : Time;

        Buttons.Where(x => x.HasButton() && x.actionButton != null).Do(t =>
        {
            var maxTime = Time == -1 ? t.MaxTimer : Time;
            try
            {
                t.Timer = t.MaxTimer < 1 ? 0 : maxTime;
                t.EffectTimer = maxTime;
                t.IsEffectActive = false;
                t.Update();
            }
            catch (Exception e)
            {
                Error($"NullReferenceException from ResetAllCooldowns(), if theres only one warning its fine\n{e}", "CustomButton");
            }
        });

        PlayerControl.LocalPlayer.SetKillTimer(time);
    }

    public static void SetKillTimer(float time = -1f)
    {
        foreach (var t in Buttons.Where(x => x.IsKillButton))
        {
            var newTimer = time == -1f ? t.MaxTimer : time;
            if (!t.IsEffectActive)
            {
                t.Timer = newTimer;
                t.Update();
            }
        }

        var killtime = time == -1f ? ModOption.KillCooldown : time;
        PlayerControl.LocalPlayer.SetKillTimer(killtime);
        Message($"SetKillTimer {killtime}", "CustomButton");
        _ = new LateTask(() =>
        {
            if (PlayerControl.LocalPlayer.killTimer > killtime) PlayerControl.LocalPlayer.killTimer = killtime - 0.25f;
        }, 0.25f);
    }

    public void setActive(bool isActive)
    {
        if (isActive)
        {
            actionButtonGameObject.SetActive(true);
            actionButtonRenderer.enabled = true;
        }
        else
        {
            actionButtonGameObject.SetActive(false);
            actionButtonRenderer.enabled = false;
        }
    }

    public void SetAidAction(KeyCode key, bool requireChangeOption, Action aidAction)
    {
        SetKeyGuide(key, new Vector2(0.48f, 0.13f), requireChangeOption);
        AidAction = aidAction;
        aidHotkey = key;
    }

    public CustomButton SetTimer(float timer)
    {
        Timer = timer;
        return this;
    }

    public void showTargetNameOnButton(PlayerControl target, string defaultText = null)
    {
        var displayText = defaultText.IsNullOrWhiteSpace() ? buttonText : defaultText;

        if (!CustomOptionHolder.showButtonTarget.GetBool() || target == null)
        {
            SetButtonText(displayText);
            return;
        }

        if (isLightsActive || isCamoComms || Camouflager.camouflageTimer >= 0.1f ||
            (Trickster.trickster != null && Trickster.lightsOutTimer > 0f) ||
            target.IsInvisible())
        {
            displayText = buttonText;
        }
        else if (Glitch.Player != null && target == Glitch.Player && Glitch.morphTimer > 0)
        {
            displayText = Glitch.morphTarget?.Data.PlayerName ?? displayText;
        }

        SetButtonText(displayText);
    }

    public void Update()
    {
        if (ModOption.isCanceled) return;

        if (PlayerControl.LocalPlayer?.Data == null || MeetingHud.Instance || ExileController.Instance || !HasButton())
        {
            setActive(false);
            return;
        }

        setActive(hudManager.UseButton.isActiveAndEnabled || hudManager.PetButton.isActiveAndEnabled);

        if (!IsKillButton && _lastUsesCount != UsesCount)
        {
            var usesRemainingText = actionButton?.usesRemainingText;
            var usesRemainingSprite = actionButton?.usesRemainingSprite;
            bool hasUses = UsesCount >= 0;

            usesRemainingText?.gameObject?.SetActive(hasUses);
            usesRemainingSprite?.gameObject?.SetActive(hasUses);
            if (hasUses) usesRemainingText.text = UsesCount.ToString();

            _lastUsesCount = UsesCount;
        }

        if (EffectTimer >= 0 && !PlayerControl.LocalPlayer.inVent)
        {
            EffectTimer -= Time.deltaTime * (HasEffect && IsEffectActive ? 1f : 1f);
        }

        if (isHandcuffed) setActive(false);

        if (AidAction != null && aidHotkey.HasValue && Input.GetKeyDown(aidHotkey.Value))
        {
            AidAction.Invoke();
        }

        actionButtonRenderer.sprite = Sprite;
        if (showButtonText && buttonText != "") actionButton.OverrideText(buttonText);
        actionButtonLabelText.enabled = showButtonText;

        if (!UseGrid && hudManager.UseButton != null && PositionOffset != null)
        {
            actionButton.transform.localPosition = hudManager.UseButton.transform.localPosition + PositionOffset.Value;
        }

        bool canUse = CouldUse() || (IsEffectActive && OnEffectCouldUse?.Invoke() == true);
        Color targetColor = canUse ? Palette.EnabledColor : Palette.DisabledClear;
        float desatValue = canUse ? 0f : 1f;

        actionButtonRenderer.color = actionButtonLabelText.color = targetColor;
        actionButtonMat.SetFloat(Desat, desatValue);


        float progress = Time.deltaTime;
        bool shouldCountdown = (!InGame || Started) && Timer >= 0 && ((HasEffect && IsEffectActive) || !PlayerControl.LocalPlayer.inVent);

        if (shouldCountdown) Timer -= progress * (IsEffectActive ? 1f : Multiplier);

        bool effectShouldEnd = (EffectTimer <= 0 || Timer <= 0) && HasEffect && IsEffectActive;
        if (effectShouldEnd)
        {
            IsEffectActive = false;
            OnEffectEnd?.Invoke();
        }

        actionButton.SetCoolDown(Timer, HasEffect && IsEffectActive ? EffectDuration : MaxTimer);

        if (IsEffectActive && EffectTimer > 0)
        {
            actionButton.cooldownTimerText.color = new Color32(0, 204, 0, 255);
        }
        else if (Multiplier != 1f)
        {
            actionButton.cooldownTimerText.color = Multiplier > 1f
                ? new Color32(0, 255, 0, 255)
                : new Color32(255, 165, 0, 255);
        }
        else
        {
            actionButton.cooldownTimerText.color = effectShouldEnd
                ? new Color(1, 1, 1, 0.3f)
                : new Color(1, 1, 1);
        }

        handcuffLatent = Sheriff.handcuffedPlayers.Contains(PlayerControl.LocalPlayer.PlayerId);
        // 延迟一帧执行setHandcuffedKnows
        OnClick = handcuffLatent
            ? (() => _ = new LateTask(() => Sheriff.setHandcuffedKnows(), 0f, "HandcuffNotice"))
            : InitialOnClick;

        if ((hotkey.HasValue && Input.GetKeyDown(hotkey.Value)) || (originalHotkey.HasValue && Input.GetKeyDown(originalHotkey.Value)))
        {
            onClickEvent();
        }

        var hacked = Glitch.IsHacked(PlayerControl.LocalPlayer);
        if (hacked && !IsLocked)
            LockWithAction(HackLockedAction);
        else if (!hacked && IsLocked && LockedOnClick == HackLockedAction)
            Unlock();

        if (hacked)
        {
            RevealHandcuff(Glitch.lockSprite);
            actionButton.SetCoolDown(Glitch.hackTimer, Glitch.HackDuration);
            actionButton.cooldownTimerText.color = Palette.ImpostorRed;
        }
    }

    /// <summary>
    /// Disables / Enables all Buttons (except the ones disabled in the Deputy class), and replaces them with new buttons.
    /// </summary>
    /// <param name="handcuffed"></param>
    /// <param name="reset"></param>
    public static void setAllButtonsHandcuffedStatus(bool handcuffed, bool reset = false)
    {
        if (reset)
        {
            deputyHandcuffedButtons = [];
            return;
        }

        if (handcuffed && !deputyHandcuffedButtons.ContainsKey(PlayerControl.LocalPlayer.PlayerId))
        {
            var maxI = Buttons.Count;
            for (var i = 0; i < maxI; i++)
            {
                try
                {
                    if (Buttons[i].HasButton()) // For each custombutton the player has
                        addReplacementHandcuffedButton(Buttons[i]);
                    // The new buttons are the only non-handcuffed buttons now!
                    Buttons[i].isHandcuffed = true;
                }
                catch (Exception e)
                {
                    // Note: idk what this is good for, but i copied it from above /gendelo
                    Warn($"NullReferenceException from MeetingEndedUpdate().HasButton(), if theres only one warning its fine\n{e.Message}");
                }
            }

            // Non Custom (Vanilla) Buttons. The Originals are disabled / hidden in UpdatePatch.cs already, just need to replace them. Can use any button, as we replace onclick etc anyways.
            // Kill Button if enabled for the Role
            if (FastDestroyableSingleton<HudManager>.Instance.KillButton.isActiveAndEnabled)
                addReplacementHandcuffedButton(arsonistButton,
                    () => { return FastDestroyableSingleton<HudManager>.Instance.KillButton.currentTarget != null; });
            // Vent Button if enabled
            if (PlayerControl.LocalPlayer.RoleCanUseVents())
                addReplacementHandcuffedButton(arsonistButton,
                    () =>
                    {
                        return FastDestroyableSingleton<HudManager>.Instance.ImpostorVentButton.currentTarget != null;
                    });
            // Report Button
            addReplacementHandcuffedButton(arsonistButton,
                () =>
                {
                    return FastDestroyableSingleton<HudManager>.Instance.ReportButton.graphic.color ==
                           Palette.EnabledColor;
                });
        }
        // Reset to original. Disables the replacements, enables the original buttons.
        else if (!handcuffed && deputyHandcuffedButtons.ContainsKey(PlayerControl.LocalPlayer.PlayerId))
        {
            foreach (var replacementButton in deputyHandcuffedButtons[PlayerControl.LocalPlayer.PlayerId])
            {
                replacementButton.HasButton = () => { return false; };
                replacementButton.Update(); // To make it disappear properly.
                _buttons.Remove(replacementButton);
            }

            deputyHandcuffedButtons.Remove(PlayerControl.LocalPlayer.PlayerId);

            foreach (var button in _buttons) button.isHandcuffed = false;
        }

        static void addReplacementHandcuffedButton(CustomButton button, Func<bool> couldUse = null)
        {
            // For non custom buttons, we can set these manually.
            couldUse ??= button.CouldUse;
            var replacementHandcuffedButton = new CustomButton(() => { }, () => { return true; }, couldUse, () => { },
                button.IsHandcuffRevealed ? LockedSprite : HandcuffedSprite, button.hudManager, button.textTemplate, null,
                true, Sheriff.handcuffDuration, null, null, null, button.mirror);

            replacementHandcuffedButton.Timer = Sheriff.handcuffDuration;
            replacementHandcuffedButton.EffectTimer = 0f;
            replacementHandcuffedButton.actionButton.cooldownTimerText.color = new Color32(0, 204, 0, 255);
            replacementHandcuffedButton.IsEffectActive = true;
            if (deputyHandcuffedButtons.ContainsKey(PlayerControl.LocalPlayer.PlayerId))
                deputyHandcuffedButtons[PlayerControl.LocalPlayer.PlayerId].Add(replacementHandcuffedButton);
            else
                deputyHandcuffedButtons.Add(PlayerControl.LocalPlayer.PlayerId, [replacementHandcuffedButton]);
        }
    }

    #region 按钮键位图标
    public static KeyCode? GetHotKeys(KeyCode? origin)
    {
        Player player = ReInput.players.GetPlayer(0);
        KeyCode? newKey = null;
        if (origin == ModInputManager.modKillInput.keyCode)
        {
            string keycode = player.controllers.maps.GetFirstButtonMapWithAction(8, true).elementIdentifierName;
            newKey = (KeyCode)Enum.Parse(typeof(KeyCode), keycode);
        }
        if (origin == ModInputManager.abilityInput.keyCode)
        {
            string keycode = player.controllers.maps.GetFirstButtonMapWithAction(49, true).elementIdentifierName;
            newKey = (KeyCode)Enum.Parse(typeof(KeyCode), keycode);
        }
        return newKey ?? origin;
    }

    public static GameObject SetKeyGuide(GameObject button, KeyCode key, Vector2 pos)
    {
        Sprite numSprite = null;
        if (ModInputManager.allKeyCodes.ContainsKey(key))
            numSprite = ModInputManager.allKeyCodes[key].GetSprite();

        if (numSprite == null)
            return null;

        GameObject obj = new()
        {
            name = "HotKeyGuide"
        };
        obj.transform.SetParent(button.transform);
        obj.layer = button.layer;
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.transform.localPosition = (Vector3)pos + new Vector3(0f, 0f, -10f);
        renderer.sprite = new ResourceSprite("KeyBind.Background.png", 100f);

        GameObject numObj = new()
        {
            name = "HotKeyText"
        };
        numObj.transform.SetParent(obj.transform);
        numObj.layer = button.layer;
        renderer = numObj.AddComponent<SpriteRenderer>();
        renderer.transform.localPosition = new Vector3(0, 0, -1f);
        renderer.sprite = numSprite;

        return obj;
    }

    public static GameObject SetKeyGuide(GameObject button, KeyCode key)
    {
        return ModOption.showKeyReminder ? SetKeyGuide(button, key, new Vector2(0.48f, 0.48f)) : null;
    }

    private void SetHotKeyGuide()
    {
        if (!ModOption.showKeyReminder) return;
        SetKeyGuide(hotkey, new Vector2(0.48f, 0.48f), false);
    }

    public static GameObject SetKeyGuideOnSmallButton(GameObject button, KeyCode key)
    {
        return ModOption.showKeyReminder ? SetKeyGuide(button, key, new Vector2(0.28f, 0.28f)) : null;
    }

    public void SetKeyGuide(KeyCode? key, Vector2 pos, bool requireChangeOption)
    {
        if (!ModOption.showKeyReminder || !key.HasValue) return;

        var guideObj = SetKeyGuide(actionButton.gameObject, key.Value, pos);

        if (guideObj == null)
            return;

        if (requireChangeOption)
        {
            SpriteRenderer renderer;

            GameObject obj = new("HotKeyOption");
            obj.transform.SetParent(guideObj.transform);
            obj.layer = actionButton.gameObject.layer;
            renderer = obj.AddComponent<SpriteRenderer>();
            renderer.transform.localPosition = new Vector3(0.12f, 0.07f, -2f);
            renderer.sprite = new ResourceSprite("KeyBind.Option.png", 100f);
        }
    }
    #endregion

    /// <summary>
    /// 化形按钮显示目标模型
    /// </summary>
    public static void setButtonTargetDisplay(PlayerControl target, CustomButton button = null, Vector3? offset = null)
    {
        if (target == null || button == null)
        {
            if (targetDisplay != null)
            {
                // Reset the poolable player
                targetDisplay.gameObject.SetActive(false);
                UObject.Destroy(targetDisplay.gameObject);
                targetDisplay = null;
            }

            return;
        }

        // Add poolable player to the button so that the target outfit is shown
        button.actionButton.cooldownTimerText.transform.localPosition = new Vector3(0, 0, -1f); // Before the poolable player
        targetDisplay = UObject.Instantiate(IntroCutsceneOnDestroyPatch.playerPrefab, button.actionButton.transform);
        var data = target.Data;
        target.SetPlayerMaterialColors(targetDisplay.cosmetics.currentBodySprite.BodySprite);
        targetDisplay.SetSkin(data.DefaultOutfit.SkinId, data.DefaultOutfit.ColorId);
        targetDisplay.SetHat(data.DefaultOutfit.HatId, data.DefaultOutfit.ColorId);
        targetDisplay.cosmetics.nameText.text = ""; // Hide the name!
        targetDisplay.transform.localPosition = new Vector3(0f, 0.22f, -0.01f);
        if (offset != null) targetDisplay.transform.localPosition += (Vector3)offset;
        targetDisplay.transform.localScale = Vector3.one * 0.33f;
        targetDisplay.setSemiTransparent(false);
        targetDisplay.gameObject.SetActive(true);
    }
}