namespace TheOtherRoles.Roles.Impostor;

public static class Glitch
{
    public static PlayerControl Player;
    public static Color color = Palette.ImpostorRed;
    public static Sprite sampleSprite = new ResourceSprite("SampleButton.png");
    public static Sprite morphSprite = new ResourceSprite("MorphButton.png");

    public static float cooldown = 30f;
    public static float duration = 10f;
    public static float HackCooldown = 30f;
    public static float HackDuration = 10f;

    public static PlayerControl currentTarget;
    public static PlayerControl sampledTarget;
    public static PlayerControl morphTarget;
    public static float morphTimer;

    public static PlayerControl hackedTarget;
    public static float hackTimer;
    public static Sprite hackSprite = new ResourceSprite("HackerButton.png");
    public static Sprite lockSprite = new ResourceSprite("LockedButton.png");

    public static bool IsHacked(PlayerControl p)
        => p != null && hackedTarget == p && hackTimer > 0f
           && !p.Data.IsDead && Player != null && !Player.Data.IsDead;

    public static void resetMorph()
    {
        morphTarget = null;
        morphTimer = 0f;
        if (Player == null) return;
        Player.RemoveOutfit(OutfitSource.Morph);
    }

    public static void clearAndReload()
    {
        resetMorph();
        hackedTarget = null;
        hackTimer = 0f;
        Player = null;
        currentTarget = null;
        sampledTarget = null;
        morphTarget = null;
        morphTimer = 0f;
        cooldown = CustomOptionHolder.glitchMimicCooldown.GetFloat();
        duration = CustomOptionHolder.glitchMimicDuration.GetFloat();
        HackCooldown = CustomOptionHolder.glitchHackCooldown.GetFloat();
        HackDuration = CustomOptionHolder.glitchHackDuration.GetFloat();
    }
}
