namespace TheOtherRoles.Options;

public class TextOptionItem : CustomOption
{
    public override ValueKind Kind => ValueKind.Choice;
    public override bool HasConfig => false;

    public TextOptionItem(int id, CustomOptionType type, string name,
        CustomOption parent = null, string format = "")
        : base(id, type, name, parent, true, null, null, format)
    {
        IsText = true;
        IsHeader = true;
    }

    public override object ToStoreValue() => Name;
    protected override void ApplyTypedValue(object raw, bool notify) { }
    public override void ReloadFromPreset(int preset) => RefreshDisplay();
    public override void updateSelection(int newSelection) { }
    public override string GetString() => GetName();
}