using System.Globalization;

namespace TheOtherRoles.Options;

public class FloatOptionItem : CustomOption
{
    public float Min { get; }
    public float Max { get; }
    public float Step { get; }
    public float DefaultFloat { get; }
    private readonly float[] values;

    public override ValueKind Kind => ValueKind.Float;
    public float Value { get; private set; }

    public FloatOptionItem(int id, CustomOptionType type, string name, float defaultValue, float min, float max, float step,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        : base(id, type, name, parent, isHeader, isHidden, onChange, format)
    {
        Min = min;
        Max = max;
        Step = Math.Abs(step) < 0.00001f ? 1f : Math.Abs(step);
        var list = new List<float>();
        for (var s = min; s <= max + Step * 0.001f; s += Step) list.Add(s);
        values = list.Count > 0 ? list.ToArray() : new[] { min };
        DefaultFloat = Snap(defaultValue);
        Value = DefaultFloat;
        LoadValueFromDoc(CurrentPreset, DefaultFloat);
    }

    public int CurrentIndex => Mathf.Clamp(Mathf.RoundToInt((Value - Min) / Step), 0, values.Length - 1);

    public override object ToStoreValue() => Value;

    protected override void ApplyTypedValue(object raw, bool notify)
    {
        if (raw is not float f) return;
        var snapped = Snap(f);
        var changed = Math.Abs(Value - snapped) > 0.00001f;
        Value = snapped;
        if (changed && notify) OnChange?.Invoke(this);
    }

    private float Snap(float v)
    {
        if (values == null || values.Length == 0) return v;
        var best = values[0];
        var bestDiff = Math.Abs(best - v);
        foreach (var candidate in values)
        {
            var diff = Math.Abs(candidate - v);
            if (diff < bestDiff) { bestDiff = diff; best = candidate; }
        }
        return best;
    }

    public override string GetString() => FormatValue(Math.Round(Value, 2).ToString("0.##", CultureInfo.InvariantCulture));

    public void SetValue(float value, bool broadcast = true, bool notify = true)
    {
        var snapped = Snap(value);
        var changed = Math.Abs(Value - snapped) > 0.00001f;
        Value = snapped;
        if (changed && notify) OnChange?.Invoke(this);
        RefreshDisplay();
        if (broadcast && IsLocalHost())
        {
            PersistOptionValue(this);
            ShareOptionChange((uint)Id);
            GameOptionsMenuUpdatePatch.update = true;
        }
    }

    public void SetIndex(int index, bool broadcast = true, bool notify = true)
    {
        var wrapped = (index % values.Length + values.Length) % values.Length;
        SetValue(values[wrapped], broadcast, notify);
    }

    public override void updateSelection(int newSelection) => SetIndex(newSelection);

    public override void ReloadFromPreset(int preset)
        => LoadValueFromDoc(preset, DefaultFloat);
}
