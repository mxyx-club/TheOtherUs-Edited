using AmongUs.Data.Settings;

namespace TheOtherRoles.Patches;

// Drop vanilla version settings which make the version TOR is based on
// fail to start completely
[HarmonyPatch(typeof(GameOptionsManager), nameof(GameOptionsManager.Initialize))]
public static class GameOptionsVersionPatch
{
    public static void Prefix()
    {
        try
        {
            MultiplayerSettingsData multiplayer = DataManager.Settings.Multiplayer;
            if (isUnsupported(multiplayer.RawNormalHostOptions, "normal host")) multiplayer.RawNormalHostOptions = new byte[0];
            if (isUnsupported(multiplayer.RawNormalSearchOptions, "normal search")) multiplayer.RawNormalSearchOptions = new byte[0];
            if (isUnsupported(multiplayer.RawHideNSeekHostOptions, "hide and seek host")) multiplayer.RawHideNSeekHostOptions = new byte[0];
            if (isUnsupported(multiplayer.RawHideNSeekSearchOptions, "hide and seek search")) multiplayer.RawHideNSeekSearchOptions = new byte[0];
        }
        catch (Exception e)
        {
            Error($"Checking the stored game options failed: {e}");
        }
    }

    // The first byte of the stored options is their version.
    private static bool isUnsupported(byte[] rawOptions, string name)
    {
        if (rawOptions == null || rawOptions.Length == 0) return false;
        byte version = rawOptions[0];
        if (version <= GameOptionsManager.CurrentGameOptionsVersion) return false;
        Warn($"Stored {name} options have version {version}, this game only supports up to {GameOptionsManager.CurrentGameOptionsVersion}. Resetting them to default.");
        return true;
    }
}