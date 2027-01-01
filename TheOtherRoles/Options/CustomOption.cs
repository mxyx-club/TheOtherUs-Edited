using Il2CppSystem.Linq;
using System.IO;
using System.Text;

namespace TheOtherRoles.Options;

public enum CustomOptionType
{
    General,
    Guesser,
    Impostor,
    Neutral,
    Crewmate,
    Modifier,
    GhostRole,
}

public abstract class CustomOption
{
    public enum ValueKind : byte
    {
        Bool = 1,
        Float = 2,
        Choice = 3,
        RoleSet = 4,
        Preset = 5,
    }

    private const string FileMagic = "TOUP";
    private const int FileVersion = 1;

    private static readonly List<CustomOption> _options = new();
    public static IReadOnlyList<CustomOption> Options => _options;

    public static int Preset { get; private set; }

    public static int TemporaryPresetIndex => CustomOptionHolder.presets.Length - 1;
    public static bool IsTemporaryPreset(int preset) => preset < 0 || preset >= CustomOptionHolder.presets.Length - 1;
    public static bool InTemporaryPreset => Preset == TemporaryPresetIndex;
    public static int CurrentPreset => Preset;
    public static string CurrentPresetKey => $"{Preset + 1}";

    public int Id { get; }
    public CustomOptionType Type { get; }
    public string Name { get; }
    public CustomOption Parent { get; set; }
    public bool IsHeader { get; set; }
    public bool HideParentIndent { get; set; }
    public bool IsText { get; set; }
    public RoleId RoleId { get; set; } = (RoleId)(-1);
    public string Format { get; set; } = "";
    public Func<bool> IsHiddenFunc { get; set; }
    public Action<CustomOption> OnChange { get; set; }
    public OptionBehaviour OptionBehaviour { get; set; }
    public CustomGameModes GameMode { get; set; } = CustomGameModes.Classic;

    public abstract ValueKind Kind { get; }
    public virtual bool HasConfig => Id != 0;

    protected static string ConfigFolder => Path.Combine(Paths.GameRootPath, "TheOtherUs");

    public static string ConfigFilePath(int preset) => Path.Combine(ConfigFolder, $"options.{preset + 1}.dat");

    protected CustomOption(int id, CustomOptionType type, string name, CustomOption parent, bool isHeader,
        Func<bool> isHidden = null, Action<CustomOption> onChange = null, string format = "")
    {
        Id = id;
        Type = type;
        Name = name;
        while (parent is TextOptionItem textParent) parent = textParent.Parent;
        Parent = parent;
        IsHeader = isHeader;
        IsHiddenFunc = isHidden;
        OnChange = onChange;
        Format = format ?? "";
        _options.Add(this);
    }

    public static readonly Dictionary<RoleId, CustomOption> RoleIdOptions = new();
    public static CustomOption GetRoleOption(RoleId roleId) => RoleIdOptions.TryGetValue(roleId, out var opt) ? opt : null;

    private static CustomOption BindRole(CustomOption option, RoleId roleId)
    {
        option.RoleId = roleId;
        RoleIdOptions[roleId] = option;
        return option;
    }

    // ---------------- Factories ----------------

    public static CustomOption Create(int id, CustomOptionType type, string name, string[] selections,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        => id == 0
            ? new PresetOptionItem(id, type, name, selections, parent, isHeader, isHidden, onChange, format)
            : new ChoiceOptionItem(id, type, name, selections, 0, parent, isHeader, isHidden, onChange, format);

    public static CustomOption Create(int id, CustomOptionType type, string name, string[] selections, int defaultIndex,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        => new ChoiceOptionItem(id, type, name, selections, defaultIndex, parent, isHeader, isHidden, onChange, format);

    public static CustomOption CreateRoleOption(int id, CustomOptionType type, string name, string[] selections,
        RoleId roleId, CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null,
        Action<CustomOption> onChange = null, string format = "")
        => BindRole(Create(id, type, name, selections, parent, isHeader, isHidden, onChange, format), roleId);

    public static CustomOption CreateRoleOption(int id, CustomOptionType type, string name, bool defaultValue,
        RoleId roleId, CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null,
        Action<CustomOption> onChange = null, string format = "")
        => BindRole(Create(id, type, name, defaultValue, parent, isHeader, isHidden, onChange, format), roleId);

    public static CustomOption Create(int id, CustomOptionType type, string name, float defaultValue, float min,
        float max, float step, CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        => new FloatOptionItem(id, type, name, defaultValue, min, max, step, parent, isHeader, isHidden, onChange, format);

    public static CustomOption Create(int id, CustomOptionType type, string name, bool defaultValue,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "")
        => new BooleanOptionItem(id, type, name, defaultValue, parent, isHeader, isHidden, onChange, format);

    public static TextOptionItem CreateText(CustomOptionType type, string name, CustomOption parent = null, string format = "")
        => new(0, type, name, parent, format);

    public static RolePickOptionItem CreateRolePick(int id, CustomOptionType type, string name,
        CustomOption parent = null, bool isHeader = false, Func<bool> isHidden = null, Action<CustomOption> onChange = null,
        string format = "", List<RoleId> defaultRoles = null)
        => new(id, type, name, parent, isHeader, isHidden, onChange, format, defaultRoles);

    // ---------------- File persistence ----------------

    private sealed class PresetStore
    {
        public readonly Dictionary<int, object> Values = new();
        public string VanillaBase64 = "";
        public bool Dirty;
    }

    private static readonly Dictionary<int, PresetStore> stores = new();

    private static PresetStore GetStore(int preset)
    {
        if (!stores.TryGetValue(preset, out var store) || store == null)
        {
            store = LoadStoreFromDisk(preset);
            stores[preset] = store;
        }
        return store;
    }

    private static PresetStore LoadStoreFromDisk(int preset)
    {
        var store = new PresetStore();
        var path = ConfigFilePath(preset);
        if (!File.Exists(path)) return store;
        try
        {
            using var reader = new BinaryReader(File.OpenRead(path));
            var magic = Encoding.ASCII.GetString(reader.ReadBytes(4));
            if (magic != FileMagic) { Warn($"忽略非新版选项配置: {path}"); return store; }
            if (reader.ReadInt32() != FileVersion) return store;
            var count = reader.ReadInt32();
            if (count is < 0 or > 200000) return store;
            for (var i = 0; i < count; i++)
            {
                var id = reader.ReadInt32();
                var kind = (ValueKind)reader.ReadByte();
                switch (kind)
                {
                    case ValueKind.Bool: store.Values[id] = reader.ReadBoolean(); break;
                    case ValueKind.Float: store.Values[id] = reader.ReadSingle(); break;
                    case ValueKind.Choice: store.Values[id] = reader.ReadString(); break;
                    case ValueKind.RoleSet:
                        {
                            var n = reader.ReadInt32();
                            if (n < 0 || n > 256) throw new InvalidDataException("非法职业数量");
                            var list = new List<RoleId>(n);
                            for (var k = 0; k < n; k++) list.Add((RoleId)reader.ReadInt32());
                            store.Values[id] = list;
                            break;
                        }
                    default:
                        Warn($"忽略未知类型的配置记录: {kind}");
                        return store;
                }
            }
            if (reader.BaseStream.Position < reader.BaseStream.Length)
                store.VanillaBase64 = reader.ReadString();
        }
        catch (Exception e)
        {
            Warn($"读取选项配置失败 {path}: {e.Message}");
        }
        return store;
    }

    private static void SaveStoreNow(int preset)
    {
        if (IsTemporaryPreset(preset)) return;
        if (!stores.TryGetValue(preset, out var store) || store == null || !store.Dirty) return;
        try
        {
            Directory.CreateDirectory(ConfigFolder);
            var path = ConfigFilePath(preset);
            using (var writer = new BinaryWriter(File.Create(path), Encoding.UTF8))
            {
                writer.Write(Encoding.ASCII.GetBytes(FileMagic));
                writer.Write(FileVersion);
                writer.Write(store.Values.Count);
                foreach (var entry in store.Values.OrderBy(x => x.Key))
                {
                    writer.Write(entry.Key);
                    switch (entry.Value)
                    {
                        case bool b:
                            writer.Write((byte)ValueKind.Bool);
                            writer.Write(b);
                            break;
                        case float f:
                            writer.Write((byte)ValueKind.Float);
                            writer.Write(f);
                            break;
                        case string s:
                            writer.Write((byte)ValueKind.Choice);
                            writer.Write(s);
                            break;
                        case List<RoleId> roles:
                            writer.Write((byte)ValueKind.RoleSet);
                            writer.Write(roles.Count);
                            foreach (var r in roles) writer.Write((int)r);
                            break;
                    }
                }
                writer.Write(store.VanillaBase64 ?? "");
            }
            store.Dirty = false;
        }
        catch (Exception e)
        {
            Warn($"保存选项配置失败 {ConfigFilePath(preset)}: {e.Message}");
        }
    }

    public static void SaveAll()
    {
        if (InTemporaryPreset) return;
        foreach (var preset in stores.Keys.ToList()) SaveStoreNow(preset);
    }

    public virtual object ToStoreValue() => throw new NotSupportedException();

    protected static void PersistOptionValue(CustomOption opt)
    {
        if (!opt.HasConfig || InTemporaryPreset) return;
        var store = GetStore(Preset);
        store.Values[opt.Id] = opt.ToStoreValue();
        store.Dirty = true;
        SaveStoreNow(Preset);
    }

    protected void LoadValueFromDoc(int preset, object defaultStoreValue)
    {
        var store = GetStore(preset);
        if (store.Values.TryGetValue(Id, out var raw))
        {
            ApplyStoreValue(raw, notify: false);
        }
        else
        {
            ApplyStoreValue(defaultStoreValue, notify: false);
        }
    }

    public virtual void ApplyStoreValue(object raw, bool notify)
    {
        if (raw == null) return;
        try
        {
            ApplyTypedValue(raw, notify);
            RefreshDisplay();
        }
        catch (Exception e)
        {
            Warn($"选项 {Id} 读取值失败: {e.Message}");
        }
    }

    protected abstract void ApplyTypedValue(object raw, bool notify);

    public virtual void ReloadFromPreset(int preset) => LoadValueFromDoc(preset, ToStoreValueOrDefault());

    protected virtual object ToStoreValueOrDefault() => ToStoreValue();

    protected static bool IsLocalHost() => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost && PlayerControl.LocalPlayer != null;

    protected static bool CanEdit() => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost && PlayerControl.LocalPlayer != null;

    // ---------------- Typed getters ----------------

    public int GetSelection() => this switch
    {
        BooleanOptionItem b => b.Value ? 1 : 0,
        FloatOptionItem f => f.CurrentIndex,
        ChoiceOptionItem c => c.ChoiceIndex,
        _ => 0,
    };

    public T GetSelection<T>() where T : Enum => (T)Enum.ToObject(typeof(T), GetSelection());

    public bool GetBool() => this switch
    {
        BooleanOptionItem b => b.Value,
        ChoiceOptionItem => GetSelection() > 0,
        FloatOptionItem f => f.Value != 0f,
        RolePickOptionItem rp => rp.Count > 0,
        _ => false,
    };

    public float GetFloat() => this switch
    {
        FloatOptionItem f => f.Value,
        BooleanOptionItem b => b.Value ? 1f : 0f,
        _ => GetSelection(),
    };

    public int GetInt() => this switch
    {
        FloatOptionItem f => (int)f.Value,
        BooleanOptionItem b => b.Value ? 1 : 0,
        _ => GetSelection(),
    };

    public virtual int GetQuantity() => GetSelection() + 1;

    public virtual string GetString() => "";
    public virtual string GetRawDisplayText() => GetString();

    protected string FormatValue(string text)
    {
        text ??= "";
        if (!string.IsNullOrEmpty(Format)) return string.Format(Format.Translate(), text);
        return text switch
        {
            "optionOn" => "<color=#FFFF00FF>" + text.Translate() + "</color>",
            "optionOff" => "<color=#CCCCCCFF>" + text.Translate() + "</color>",
            "ExpandOptions" => "<color=#CCCCCCFF>" + text.Translate() + "</color>",
            "CollapseOptions" => "<color=#CCCCCCFF>" + text.Translate() + "</color>",
            _ => text.Translate(),
        };
    }

    protected string FormatChoiceKey(string key) => FormatValue(key);

    public string GetName() => Name.Translate();

    public bool IsHidden() => IsHiddenFunc != null && IsHiddenFunc.Invoke();

    public bool IsEnbaled()
    {
        var enabled = true;
        var parent = Parent;
        while (parent != null && enabled)
        {
            if (parent is TextOptionItem)
            {
                if (parent.IsHidden()) { enabled = false; break; }
                parent = parent.Parent;
                continue;
            }
            if (!parent.GetBool()) { enabled = false; break; }
            if (parent.IsHidden()) { enabled = false; break; }
            parent = parent.Parent;
        }
        return !IsHidden() && enabled;
    }

    public virtual void updateSelection(int newSelection) { }

    public void SyncMinMax(bool isMax, params CustomOption[] opts)
    {
        foreach (var opt in opts)
        {
            if (!isMax && GetSelection() > opt.GetSelection()) opt.updateSelection(GetSelection());
            else if (isMax && GetSelection() < opt.GetSelection()) opt.updateSelection(GetSelection());
        }
    }

    public virtual void RefreshDisplay()
    {
        switch (OptionBehaviour)
        {
            case ToggleOption toggleOption:
                toggleOption.TitleText.text = GetName();
                if (this is BooleanOptionItem b && toggleOption.CheckMark != null)
                    toggleOption.CheckMark.enabled = b.Value;
                break;
            case StringOption stringOption:
                stringOption.oldValue = stringOption.Value = GetSelection();
                stringOption.ValueText.text = GetString();
                break;
        }
    }

    public static void RefreshAllDisplay()
    {
        foreach (var o in Options) o.RefreshDisplay();
    }

    // ---------------- Presets ----------------

    public static void switchPreset(int newPreset)
    {
        if (newPreset < 0 || IsTemporaryPreset(newPreset)) newPreset = 0;
        RolePickOptionItem.ClosePicker();
        if (!InTemporaryPreset)
        {
            saveVanillaOptions();
            SaveAll();
        }
        lastNormalPreset = newPreset;
        Preset = newPreset;
        LoadPresetFromDisk(newPreset);
        if (IsHostNow()) ShareOptionSelections();
    }

    private static int lastNormalPreset;

    public static void EnterTemporaryPreset()
    {
        RolePickOptionItem.ClosePicker();
        if (!InTemporaryPreset)
        {
            lastNormalPreset = Preset;
            SaveAll();
            var src = GetStore(lastNormalPreset);
            var dst = GetStore(TemporaryPresetIndex);
            dst.Values.Clear();
            foreach (var kv in src.Values) dst.Values[kv.Key] = kv.Value;
            if (GameManager.Instance?.LogicOptions?.currentGameOptions != null)
            {
                dst.VanillaBase64 = Convert.ToBase64String(
                    GameOptionsManager.Instance.gameOptionsFactory.ToBytes(GameManager.Instance.LogicOptions.currentGameOptions));
            }
        }
        Preset = TemporaryPresetIndex;
        foreach (var o in Options) o.ReloadFromPreset(TemporaryPresetIndex);
        if (CustomOptionHolder.presetSelection is PresetOptionItem po)
            po.SyncDisplayIndex(Preset);
        RefreshAllDisplay();
        GameOptionsMenuUpdatePatch.update = true;
    }

    public static void ResetFromTemporaryIfNeeded()
    {
        if (!InTemporaryPreset) return;
        Preset = Mathf.Clamp(lastNormalPreset, 0, TemporaryPresetIndex - 1);
        if (CustomOptionHolder.presetSelection is PresetOptionItem po)
            po.SyncDisplayIndex(Preset);
    }

    public static void OnHostMigratedToLocal()
    {
        if (InTemporaryPreset) return;
        EnterTemporaryPreset();
    }

    public static void LoadInitialOptions()
    {
        LoadPresetFromDisk(Preset);
    }

    public static void LoadPresetFromDisk(int preset)
    {
        Preset = preset;
        foreach (var o in Options) o.ReloadFromPreset(preset);
        if (IsHostNow()) loadVanillaOptions();
        RefreshAllDisplay();
        GameOptionsMenuUpdatePatch.update = true;
    }

    public virtual void OnPresetChanged() => ReloadFromPreset(Preset);

    private static bool IsHostNow() => AmongUsClient.Instance != null && AmongUsClient.Instance.AmHost;

    public static void saveVanillaOptions()
    {
        try
        {
            if (!IsHostNow() || InTemporaryPreset || GameOptionsManager.Instance?.gameOptionsFactory == null || GameManager.Instance?.LogicOptions?.currentGameOptions == null) return;
            var b64 = Convert.ToBase64String(GameOptionsManager.Instance.gameOptionsFactory.ToBytes(GameManager.Instance.LogicOptions.currentGameOptions));
            var store = GetStore(Preset);
            store.VanillaBase64 = b64;
            store.Dirty = true;
            SaveStoreNow(Preset);
        }
        catch (Exception e)
        {
            Warn($"保存原版设置失败: {e.Message}");
        }
    }

    public static void loadVanillaOptions()
    {
        try
        {
            if (InTemporaryPreset) return;
            var b64 = GetStore(Preset).VanillaBase64;
            if (string.IsNullOrEmpty(b64)) return;
            GameOptionsManager.Instance.GameHostOptions = GameOptionsManager.Instance.gameOptionsFactory.FromBytes(Convert.FromBase64String(b64));
            GameOptionsManager.Instance.CurrentGameOptions = GameOptionsManager.Instance.GameHostOptions;
            GameManager.Instance.LogicOptions.SetGameOptions(GameOptionsManager.Instance.CurrentGameOptions);
            GameManager.Instance.LogicOptions.SyncOptions();
        }
        catch (Exception e)
        {
            Warn($"载入原版设置失败: {e.Message}");
        }
    }

    // ---------------- Typed network sync ----------------

    public static void WriteOptionValue(MessageWriter writer, CustomOption option)
    {
        writer.WritePacked((uint)option.Id);
        switch (option)
        {
            case BooleanOptionItem b:
                writer.Write(b.Value);
                break;
            case FloatOptionItem f:
                writer.Write(f.Value);
                break;
            case PresetOptionItem p:
                writer.WritePacked((uint)(InTemporaryPreset ? lastNormalPreset : Preset));
                break;
            case ChoiceOptionItem c:
                writer.WritePacked((uint)c.ChoiceIndex);
                break;
            case RolePickOptionItem rp:
                {
                    var ids = rp.Selected.ToList();
                    writer.WritePacked((uint)ids.Count);
                    foreach (var id in ids) writer.WritePacked((uint)(int)id);
                    break;
                }
            default:
                throw new InvalidDataException($"选项 {option.Id} ({option.GetType().Name}) 不支持网络同步");
        }
    }

    public static void ReadOptionValuePayload(MessageReader reader, CustomOption option)
    {
        switch (option)
        {
            case BooleanOptionItem b:
                b.SetValue(reader.ReadBoolean(), broadcast: false, notify: true);
                break;
            case FloatOptionItem f:
                f.SetValue(reader.ReadSingle(), broadcast: false, notify: true);
                break;
            case PresetOptionItem p:
                {
                    var idx = (int)reader.ReadPackedUInt32();
                    if (AmongUsClient.Instance?.AmHost != true)
                        p.SyncDisplayIndex(idx);
                    break;
                }
            case ChoiceOptionItem c:
                {
                    var idx = (int)reader.ReadPackedUInt32();
                    if (c.Choices != null && c.Choices.Length > 0 && idx >= 0 && idx < c.Choices.Length)
                        c.SetIndex(idx, broadcast: false, notify: true);
                    break;
                }
            case RolePickOptionItem rp:
                {
                    var count = (int)reader.ReadPackedUInt32();
                    if (count < 0 || count > 256) throw new InvalidDataException("非法职业数量");
                    var roles = new List<RoleId>(count);
                    for (var i = 0; i < count; i++) roles.Add((RoleId)(int)reader.ReadPackedUInt32());
                    rp.ApplyFromHost(roles);
                    break;
                }
        }
    }

    public static void ShareRolePickChange(int optionId) => ShareOptionChange((uint)optionId);

    public static void ShareOptionChange(uint optionId)
    {
        if (AmongUsClient.Instance?.AmHost != true) return;
        var option = Options.FirstOrDefault(x => x.Id == (int)optionId && (x.HasConfig || x is PresetOptionItem));
        if (option == null) return;
        var writer = StartRPC(CustomRPC.ShareOptions);
        writer.Write((byte)1);
        WriteOptionValue(writer, option);
        writer.EndRPC();
    }

    public static void ShareOptionSelections()
    {
        if (AmongUsClient.Instance?.AmHost != true || PlayerControl.AllPlayerControls.Count <= 1) return;
        var list = Options.Where(x => x.HasConfig || x is PresetOptionItem).ToList();

        const int maxBytesPerPacket = 700;
        while (list.Count > 0)
        {
            var batch = new List<CustomOption>();
            int estBytes = 1;
            while (list.Count > 0)
            {
                var opt = list[0];
                int itemBytes = EstimateOptionBytes(opt);
                if (batch.Count > 0 && estBytes + itemBytes > maxBytesPerPacket) break;
                batch.Add(opt);
                list.RemoveAt(0);
                estBytes += itemBytes;
            }

            var writer = StartRPC(CustomRPC.ShareOptions);
            writer.Write((byte)batch.Count);
            foreach (var opt in batch) WriteOptionValue(writer, opt);
            writer.EndRPC();
        }
    }

    private static int EstimateOptionBytes(CustomOption option)
        => option switch
        {
            BooleanOptionItem => 5,
            FloatOptionItem => 7,
            PresetOptionItem => 5,
            ChoiceOptionItem => 5,
            RolePickOptionItem rp => 8 + (rp.Count * 2),
            _ => 8,
        };

    // ---------------- Clipboard serialization ----------------

    public static byte[] serializeOptions()
    {
        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, Encoding.UTF8, true))
        {
            writer.Write(Encoding.ASCII.GetBytes("TOUS"));
            writer.Write(1);
            var list = Options.Where(o => o.HasConfig).OrderBy(o => o.Id).ToList();
            writer.Write(list.Count);
            foreach (var opt in list)
            {
                writer.Write(opt.Id);
                writer.Write((byte)opt.Kind);
                switch (opt)
                {
                    case BooleanOptionItem b: writer.Write(b.Value); break;
                    case FloatOptionItem f: writer.Write(f.Value); break;
                    case PresetOptionItem p: writer.Write(p.ChoiceIndex); break;
                    case ChoiceOptionItem c: writer.Write(c.Choices.Length > 0 ? c.Choices[c.ChoiceIndex] : ""); break;
                    case RolePickOptionItem rp:
                        writer.Write(rp.Selected.Count);
                        foreach (var id in rp.Selected) writer.Write((int)id);
                        break;
                }
            }
        }
        return ms.ToArray();
    }

    public static void deserializeOptions(byte[] inputValues)
    {
        try
        {
            using var reader = new BinaryReader(new MemoryStream(inputValues));
            var magic = Encoding.ASCII.GetString(reader.ReadBytes(4));
            if (magic != "TOUS" || reader.ReadInt32() != 1)
                throw new InvalidDataException("仅支持新版 .dat 数据格式");
            var count = reader.ReadInt32();
            if (count < 0 || count > 200000) throw new InvalidDataException("记录数量异常");
            for (var i = 0; i < count; i++)
            {
                var id = reader.ReadInt32();
                var kind = (ValueKind)reader.ReadByte();
                var opt = Options.FirstOrDefault(o => o.Id == id);
                switch (kind)
                {
                    case ValueKind.Bool:
                        { var v = reader.ReadBoolean(); if (opt is BooleanOptionItem b) b.SetValue(v); break; }
                    case ValueKind.Float:
                        { var v = reader.ReadSingle(); if (opt is FloatOptionItem f) f.SetValue(v); break; }
                    case ValueKind.Choice:
                        {
                            var s = reader.ReadString();
                            if (opt is ChoiceOptionItem c)
                            {
                                var idx = Array.IndexOf(c.Choices, s);
                                if (idx >= 0) c.SetIndex(idx);
                            }
                            break;
                        }
                    case ValueKind.RoleSet:
                        {
                            var n = reader.ReadInt32();
                            if (n < 0 || n > 256) throw new InvalidDataException("职业数量异常");
                            var roles = new List<RoleId>(n);
                            for (var k = 0; k < n; k++) roles.Add((RoleId)reader.ReadInt32());
                            if (opt is RolePickOptionItem rp && rp.CanEditLocal()) rp.ImportRoles(roles);
                            break;
                        }
                    default:
                        throw new InvalidDataException($"未知选项类型 {kind}");
                }
            }
            SaveAll();
            GameOptionsMenuUpdatePatch.update = true;
        }
        catch (Exception e)
        {
            Warn($"反序列化失败: {e.Message}");
            FastDestroyableSingleton<HudManager>.Instance?.Chat?.AddChat(PlayerControl.LocalPlayer, "设置粘贴失败: 不支持的格式");
        }
    }

    public static void copyToClipboard()
    {
        string vanillaB64;
        if (InTemporaryPreset)
        {
            vanillaB64 = GameOptionsManager.Instance?.gameOptionsFactory != null && GameManager.Instance?.LogicOptions?.currentGameOptions != null
                ? Convert.ToBase64String(GameOptionsManager.Instance.gameOptionsFactory.ToBytes(GameManager.Instance.LogicOptions.currentGameOptions))
                : "";
        }
        else
        {
            saveVanillaOptions();
            vanillaB64 = GetStore(Preset).VanillaBase64 ?? "";
        }
        GUIUtility.systemCopyBuffer = $"{Main.Version}!{Convert.ToBase64String(serializeOptions())}!{vanillaB64}";
    }

    public static bool pasteFromClipboard()
    {
        try
        {
            var parts = GUIUtility.systemCopyBuffer.Split('!');
            if (parts.Length < 3) throw new InvalidDataException("字段不足");
            var bytes = Convert.FromBase64String(parts[1]);
            if (bytes.Length < 4 || Encoding.ASCII.GetString(bytes, 0, 4) != "TOUS")
                throw new InvalidDataException("不支持旧版设置码");
            deserializeOptions(bytes);
            if (!InTemporaryPreset)
            {
                var store = GetStore(Preset);
                store.VanillaBase64 = parts[2];
                store.Dirty = true;
                SaveStoreNow(Preset);
                loadVanillaOptions();
            }
            return true;
        }
        catch (Exception e)
        {
            Warn($"试图粘贴无效的设置 : {e.Message}");
            FastDestroyableSingleton<HudManager>.Instance?.Chat?.AddChat(PlayerControl.LocalPlayer, "设置粘贴失败: 不支持的格式");
            SoundEffectsManager.Play("fail");
            return false;
        }
    }
}
