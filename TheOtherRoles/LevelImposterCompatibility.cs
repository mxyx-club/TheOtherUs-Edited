using BepInEx.Unity.IL2CPP;

namespace TheOtherRoles;

public static class LevelImposterCompatibility
{
    public const string LI_GUID = "com.DigiWorm.LevelImposter";
    public const byte LI_MAP_ID = 7;

    public static bool Loaded { get; private set; }
    public static Assembly Assembly { get; private set; }

    private static MethodInfo loadMapByIdMethod;
    private static MethodInfo syncMapIdMethod;
    private static MethodInfo mapFileListIdsMethod;
    private static MethodInfo mapFileGetMetadataMethod;
    private static PropertyInfo currentMapProperty;
    private static PropertyInfo liMapIdProperty;

    public static bool IsLevelImposter =>
        Loaded && GameOptionsManager.Instance != null &&
        GameOptionsManager.Instance.currentNormalGameOptions != null &&
        GameOptionsManager.Instance.currentNormalGameOptions.MapId == LI_MAP_ID;

    public static void Initialize()
    {
        Loaded = IL2CPPChainloader.Instance.Plugins.TryGetValue(LI_GUID, out PluginInfo plugin);
        if (!Loaded) return;

        try
        {
            Assembly = plugin.Instance.GetType().Assembly;
            var mapLoaderType = Assembly.GetType("LevelImposter.Shop.MapLoader");
            var mapSyncType = Assembly.GetType("LevelImposter.Shop.MapSync");
            var mapFileApiType = Assembly.GetType("LevelImposter.Shop.MapFileAPI");
            var liMapType = Assembly.GetType("LevelImposter.Core.Models.LIMap") ??
                            Assembly.GetTypes().FirstOrDefault(t => t.Name == "LIMap");

            loadMapByIdMethod = mapLoaderType?.GetMethod("LoadMap", [typeof(string), typeof(bool), typeof(Action)]);
            syncMapIdMethod = mapSyncType?.GetMethod("SyncMapID");
            mapFileListIdsMethod = mapFileApiType?.GetMethod("ListIDs");
            mapFileGetMetadataMethod = mapFileApiType?.GetMethod("GetMetadata", [typeof(string)]);
            currentMapProperty = mapLoaderType?.GetProperty("CurrentMap");
            liMapIdProperty = liMapType?.GetProperty("id");
        }
        catch (Exception e)
        {
            Error($"LevelImposter compatibility init failed: {e}");
            Loaded = false;
        }
    }

    public static List<(string id, string name)> ListLocalMaps()
    {
        var result = new List<(string, string)>();
        if (!Loaded || mapFileListIdsMethod == null) return result;
        try
        {
            if (mapFileListIdsMethod.Invoke(null, null) is string[] ids)
            {
                foreach (var id in ids)
                {
                    string name = id;
                    try
                    {
                        var meta = mapFileGetMetadataMethod?.Invoke(null, [id]);
                        var nameProp = meta?.GetType().GetProperty("name");
                        if (nameProp?.GetValue(meta) is string n && !string.IsNullOrWhiteSpace(n)) name = n;
                    }
                    catch { }
                    result.Add((id, name));
                }
            }
        }
        catch (Exception e) { Error($"LI ListLocalMaps error: {e}"); }
        return result;
    }

    public static bool LoadMapById(string mapID, bool sync)
    {
        if (!Loaded || loadMapByIdMethod == null) return false;
        try
        {
            Action callback = sync ? (Action)(() => syncMapIdMethod?.Invoke(null, null)) : null;
            loadMapByIdMethod.Invoke(null, [mapID, false, callback]);
            ClearShipVentCache();
            return true;
        }
        catch (Exception e)
        {
            Error($"LI LoadMapById({mapID}) error: {e}");
            return false;
        }
    }

    public static string GetCurrentMapId()
    {
        if (!Loaded || currentMapProperty == null) return null;
        try
        {
            var current = currentMapProperty.GetValue(null);
            return current != null ? liMapIdProperty?.GetValue(current) as string : null;
        }
        catch { return null; }
    }

    public static List<Vent> GetLiveVents()
    {
        var vents = UObject.FindObjectsOfType<Vent>()
            .Where(v => v != null && v.gameObject != null && v.gameObject.activeInHierarchy)
            .OrderBy(v => v.Id)
            .ToList();

        var ship = MapUtilities.CachedShipStatus ?? ShipStatus.Instance;
        if (ship != null)
        {
            var current = ship.AllVents;
            if (current == null || current.Length != vents.Count || current.Where(v => v != null).Count() != vents.Count)
            {
                ship.AllVents = vents.ToArray();
            }
        }
        return vents;
    }

    private static void ClearShipVentCache()
    {
        try
        {
            MapData.Clear();
            var ship = MapUtilities.CachedShipStatus ?? ShipStatus.Instance;
            if (ship != null) ship.AllVents = GetLiveVents().ToArray();
        }
        catch { }
    }
}
