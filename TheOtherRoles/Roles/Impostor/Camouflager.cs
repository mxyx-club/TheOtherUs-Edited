namespace TheOtherRoles.Roles.Impostor;

public static class Camouflager
{
    public static PlayerControl camouflager;
    public static Color color = Palette.ImpostorRed;

    public static float cooldown = 30f;
    public static float duration = 10f;
    public static float camouflageTimer;
    public static byte? activeCasterId;
    public static bool camoComms;

    public static Sprite buttonSprite = new ResourceSprite("CamoButton.png");

    public static void resetCamouflage(float endExtra = 0f)
    {
        if (isCamoComms) return;
        var wasActive = camouflageTimer > 0f;
        camouflageTimer = 0f;
        foreach (PlayerControl p in PlayerControl.AllPlayerControls)
        {
            if ((p == Ninja.ninja && Ninja.isInvisable)
                || (p == Phantom.Player && Phantom.isInvisable)
                || (Jackal.jackal.Any(x => x == p) && Jackal.isInvisable))
                continue;
            p.setDefaultLook();
            camoComms = false;
        }
        if (wasActive && AmongUsClient.Instance.AmHost)
            GameDataManager.RecordEvent("CamouflageEnd", activeCasterId, null, endExtra);
        activeCasterId = null;
    }

    public static void clearAndReload()
    {
        resetCamouflage();
        camoComms = false;
        camouflager = null;
        camouflageTimer = 0f;
        cooldown = CustomOptionHolder.camouflagerCooldown.GetFloat();
        duration = CustomOptionHolder.camouflagerDuration.GetFloat();
    }
}
