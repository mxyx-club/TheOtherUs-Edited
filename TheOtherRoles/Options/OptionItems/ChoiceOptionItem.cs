namespace TheOtherRoles.Options;

public class ChoiceOptionItem : CustomOption
{
    public string[] Choices { get; }
    public int DefaultIndex { get; }
    public override ValueKind Kind => ValueKind.Choice;
    public int ChoiceIndex { get; protected set; }

    public ChoiceOptionItem(int id, CustomOptionType type, string name, string[] selections, int defaultIndex = 0,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        : base(id, type, name, parent, isHeader, isHidden, onChange, format)
    {
        Choices = selections ?? Array.Empty<string>();
        DefaultIndex = Choices.Length == 0 ? 0 : Mathf.Clamp(defaultIndex, 0, Choices.Length - 1);
        ChoiceIndex = DefaultIndex;
        LoadValueFromDoc(CurrentPreset, Choices.Length > 0 ? Choices[DefaultIndex] : "");
    }

    public override object ToStoreValue() => Choices.Length > 0 ? Choices[ChoiceIndex] : "";

    protected override void ApplyTypedValue(object raw, bool notify)
    {
        if (Choices.Length == 0) return;
        int idx = -1;
        if (raw is string s) idx = Array.IndexOf(Choices, s);
        else if (raw is int i && i >= 0 && i < Choices.Length) idx = i;
        if (idx < 0) return;
        var changed = ChoiceIndex != idx;
        ChoiceIndex = idx;
        if (changed && notify) OnChange?.Invoke(this);
    }

    public override string GetString() => Choices.Length == 0 ? "" : FormatChoiceKey(Choices[ChoiceIndex]);

    public override string GetRawDisplayText() => Choices.Length > 0 ? Choices[ChoiceIndex] : "";

    public void SetIndex(int newIndex, bool broadcast = true, bool notify = true)
    {
        if (Choices.Length == 0) return;
        var wrapped = (newIndex % Choices.Length + Choices.Length) % Choices.Length;
        var changed = ChoiceIndex != wrapped;
        ChoiceIndex = wrapped;
        if (changed && notify) OnChange?.Invoke(this);
        RefreshDisplay();
        if (broadcast && IsLocalHost())
        {
            PersistOptionValue(this);
            ShareOptionChange((uint)Id);
            GameOptionsMenuUpdatePatch.update = true;
        }
    }

    public override void updateSelection(int newSelection) => SetIndex(newSelection);

    public override void ReloadFromPreset(int preset)
        => LoadValueFromDoc(preset, Choices.Length > 0 ? Choices[DefaultIndex] : "");
}
