namespace TheOtherRoles.Options;

public class BooleanOptionItem : CustomOption
{
    private readonly string onKey;
    private readonly string offKey;

    public override ValueKind Kind => ValueKind.Bool;
    public bool Value { get; private set; }
    public bool DefaultValue { get; }

    public BooleanOptionItem(int id, CustomOptionType type, string name, bool defaultValue,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        : base(id, type, name, parent, isHeader, isHidden, onChange, format)
    {
        var expand = name.Contains("Options");
        onKey = expand ? "CollapseOptions" : "optionOn";
        offKey = expand ? "ExpandOptions" : "optionOff";
        DefaultValue = defaultValue;
        Value = defaultValue;
        LoadValueFromDoc(CurrentPreset, defaultValue);
    }

    public override object ToStoreValue() => Value;

    protected override void ApplyTypedValue(object raw, bool notify)
    {
        var value = raw is bool b && b;
        var changed = Value != value;
        Value = value;
        if (changed && notify) OnChange?.Invoke(this);
    }

    public override string GetString() => FormatValue(Value ? onKey : offKey);

    public void SetValue(bool value, bool broadcast = true, bool notify = true)
    {
        var changed = Value != value;
        Value = value;
        if (changed && notify) OnChange?.Invoke(this);
        RefreshDisplay();
        if (broadcast && IsLocalHost())
        {
            PersistOptionValue(this);
            ShareOptionChange((uint)Id);
            GameOptionsMenuUpdatePatch.update = true;
        }
    }

    public override void updateSelection(int newSelection)
        => SetValue((((newSelection % 2) + 2) % 2) != 0);

    public override void ReloadFromPreset(int preset)
        => LoadValueFromDoc(preset, DefaultValue);
}
