namespace TheOtherRoles.Options;

public class PresetOptionItem : ChoiceOptionItem
{
    public override ValueKind Kind => ValueKind.Preset;
    public override bool HasConfig => false;

    private readonly string[] visibleChoices;

    public PresetOptionItem(int id, CustomOptionType type, string name, string[] selections,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        : base(id, type, name, selections, 0, parent, isHeader, isHidden, onChange, format)
    {
        visibleChoices = selections.Where(s => s != "presetTemporary").ToArray();
        SyncDisplayIndex(Preset);
    }

    public void SyncDisplayIndex(int index)
    {
        if (visibleChoices.Length == 0) return;
        ChoiceIndex = IsTemporaryPreset(index) ? Choices.Length - 1 : Mathf.Clamp(index, 0, visibleChoices.Length - 1);
        RefreshDisplay();
    }

    public override string GetString()
    {
        if (ChoiceIndex == Choices.Length - 1 && IsTemporaryPreset(Preset))
            return FormatChoiceKey("presetTemporary");
        var key = visibleChoices.Length > 0 ? visibleChoices[Mathf.Clamp(ChoiceIndex, 0, visibleChoices.Length - 1)] : "";
        return FormatChoiceKey(key);
    }

    public override void ReloadFromPreset(int preset) => SyncDisplayIndex(preset);

    public override void updateSelection(int newSelection)
    {
        if (visibleChoices.Length == 0) return;
        var target = InTemporaryPreset
            ? (newSelection > ChoiceIndex ? 0 : visibleChoices.Length - 1)
            : (newSelection % visibleChoices.Length + visibleChoices.Length) % visibleChoices.Length;
        if (IsLocalHost())
        {
            if (target != Preset || Preset == TemporaryPresetIndex)
            {
                switchPreset(target);
                ShareOptionSelections();
            }
            else
            {
                SyncDisplayIndex(target);
            }
        }
        GameOptionsMenuUpdatePatch.update = true;
    }
}
