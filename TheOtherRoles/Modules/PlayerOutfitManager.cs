namespace TheOtherRoles.Modules;

public enum OutfitSource
{
    Ninja,
    Phantom,
    Jackal,
    NightVision,
    Camouflage,
    Morph,
}

public class OutfitCandidate
{
    public OutfitSource Source;
    public GameData.PlayerOutfit Outfit;
    public OutfitPriority Priority;
    public bool SelfAware = true;
    public bool EnforceNightVisionUpdate = true;
}

public enum OutfitPriority
{
    Invisible = 100,
    NightVision = 80,
    Camouflage = 50,
    Morph = 10,
}

public static class PlayerOutfitManager
{
    private static readonly Dictionary<byte, List<OutfitCandidate>> allOutfits = new();
    private static readonly Dictionary<byte, string> appliedOutfits = new();

    public static void AddOutfit(this PlayerControl player, OutfitSource source, OutfitPriority priority,
        GameData.PlayerOutfit outfit, bool selfAware = true, bool enforceNightVisionUpdate = true)
    {
        if (player?.Data == null || outfit == null) return;
        if (!selfAware && player.AmOwner) return;

        if (!allOutfits.TryGetValue(player.PlayerId, out var list))
            allOutfits[player.PlayerId] = list = new List<OutfitCandidate>();

        list.RemoveAll(x => x.Source == source);
        list.Add(new OutfitCandidate
        {
            Source = source,
            Outfit = outfit,
            Priority = priority,
            SelfAware = selfAware,
            EnforceNightVisionUpdate = enforceNightVisionUpdate
        });

        player.RefreshOutfit();
    }

    public static void AddOutfit(this PlayerControl player, OutfitSource source, OutfitPriority priority,
        string playerName, int colorId, string hatId, string visorId, string skinId, string petId,
        bool selfAware = true, bool enforceNightVisionUpdate = true)
    {
        player.AddOutfit(source, priority, new GameData.PlayerOutfit
        {
            PlayerName = playerName,
            ColorId = colorId,
            HatId = hatId,
            VisorId = visorId,
            SkinId = skinId,
            PetId = petId
        }, selfAware, enforceNightVisionUpdate);
    }

    public static void AddColorOutfit(this PlayerControl player, OutfitSource source, OutfitPriority priority, int colorId,
        bool selfAware = true, bool enforceNightVisionUpdate = true)
    {
        player.AddOutfit(source, priority, "", colorId, "", "", "", "", selfAware, enforceNightVisionUpdate);
    }

    public static void RemoveOutfit(this PlayerControl player, OutfitSource source)
    {
        if (player?.Data == null) return;
        if (!allOutfits.TryGetValue(player.PlayerId, out var list)) return;
        if (list.RemoveAll(x => x.Source == source) == 0) return;
        if (list.Count == 0) allOutfits.Remove(player.PlayerId);
        player.RefreshOutfit();
    }

    public static void ClearOutfits(this PlayerControl player)
    {
        if (player?.Data == null) return;
        allOutfits.Remove(player.PlayerId);
        appliedOutfits.Remove(player.PlayerId);
        player.setDefaultLook();
    }

    public static void ClearAllOutfits()
    {
        allOutfits.Clear();
        appliedOutfits.Clear();
    }

    public static bool HasOutfit(this PlayerControl player, OutfitSource source)
        => player?.Data != null && allOutfits.TryGetValue(player.PlayerId, out var list) && list.Any(x => x.Source == source);

    public static bool IsInvisible(this PlayerControl player)
        => player?.Data != null && allOutfits.TryGetValue(player.PlayerId, out var list) && list.Any(x => x.Priority == OutfitPriority.Invisible);

    public static GameData.PlayerOutfit GetCurrentOutfit(this PlayerControl player)
    {
        if (player?.Data == null) return null;
        if (allOutfits.TryGetValue(player.PlayerId, out var list) && list.Count > 0)
            return list.OrderByDescending(x => (int)x.Priority).First().Outfit;
        return player.Data.DefaultOutfit;
    }

    public static void RestoreVisibilityAppearance(this PlayerControl player)
    {
        if (player?.cosmetics == null) return;
        player.cosmetics.currentBodySprite.BodySprite.color = Color.white;
        if (player.cosmetics.colorBlindText != null)
        {
            player.cosmetics.colorBlindText.gameObject.SetActive(DataManager.Settings.Accessibility.ColorBlindMode);
            player.cosmetics.colorBlindText.color = player.cosmetics.colorBlindText.color.SetAlpha(1f);
        }
    }

    public static void ResetInvisibility(this PlayerControl player)
    {
        if (player?.Data == null) return;
        if (!allOutfits.TryGetValue(player.PlayerId, out var list)) return;

        var invisibleEntries = list.Where(x => x.Priority == OutfitPriority.Invisible).ToList();
        if (invisibleEntries.Count == 0) return;

        foreach (var candidate in invisibleEntries)
        {
            switch (candidate.Source)
            {
                case OutfitSource.Ninja:
                    if (Ninja.ninja == null || Ninja.ninja == player)
                    {
                        Ninja.isInvisable = false;
                        Ninja.invisibleTimer = 0f;
                    }
                    break;
                case OutfitSource.Phantom:
                    if (Phantom.Player == null || Phantom.Player == player)
                    {
                        Phantom.isInvisable = false;
                        Phantom.swoopTimer = 0f;
                    }
                    break;
                case OutfitSource.Jackal:
                    if (Jackal.jackal.Count == 0 || Jackal.jackal.Contains(player))
                    {
                        Jackal.isInvisable = false;
                        Jackal.swoopTimer = 0f;
                    }
                    break;
            }
        }

        list.RemoveAll(x => x.Priority == OutfitPriority.Invisible);
        if (list.Count == 0) allOutfits.Remove(player.PlayerId);

        player.RestoreVisibilityAppearance();
        player.RefreshOutfit();
    }

    private static void RefreshOutfit(this PlayerControl player)
    {
        if (player?.Data == null) return;

        var mushroomActive = PlayerControl.LocalPlayer != null && MushroomSabotageActive;
        if (mushroomActive || !allOutfits.TryGetValue(player.PlayerId, out var list) || list.Count == 0)
        {
            appliedOutfits.Remove(player.PlayerId);
            player.setDefaultLook();
            return;
        }

        var top = list.OrderByDescending(x => (int)x.Priority).First();
        var key = $"{top.Outfit.PlayerName}|{top.Outfit.ColorId}|{top.Outfit.HatId}|{top.Outfit.VisorId}|{top.Outfit.SkinId}|{top.Outfit.PetId}|{top.EnforceNightVisionUpdate}";
        if (appliedOutfits.TryGetValue(player.PlayerId, out var last) && last == key) return;
        appliedOutfits[player.PlayerId] = key;

        player.setLook(top.Outfit.PlayerName, top.Outfit.ColorId, top.Outfit.HatId, top.Outfit.VisorId,
            top.Outfit.SkinId, top.Outfit.PetId, top.EnforceNightVisionUpdate);
    }
}
