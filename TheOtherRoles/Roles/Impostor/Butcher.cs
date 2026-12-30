namespace TheOtherRoles.Roles.Impostor;

public class Butcher
{
    public static PlayerControl butcher;
    public static byte dissectedId;
    public static Color color = Palette.ImpostorRed;

    public static float dissectionCooldown = 30f;
    public static float dissectionDuration = 10f;
    public static int dissectedBodyCount = 5;

    public static bool canDissection;

    public static Sprite ButtonSprite = new ResourceSprite("DissectedButton.png");

    public static void DissectionBody(byte targetId)
    {
        if (butcher == null || PlayerById(targetId) == null) return;
        var list = new List<Vector3>();
        list.AddRange(TheOtherRoles.Utilities.MapData.MapSpawnPosition(false));
        list.AddRange(TheOtherRoles.Utilities.MapData.FindVentSpawnPositions(false));
        list.Shuffle();

        for (var i = 0; i < dissectedBodyCount; i++)
        {
            if (list.Count == 0) break;
            var pos = list.RandomTake();
            var writer = StartRPC(CustomRPC.CreateDeadBody);
            writer.Write(targetId);
            writer.Write(pos);
            writer.Write(i);
            writer.EndRPC();
            RPCProcedure.CreateDeadBody(targetId, pos, i);
            list.Remove(pos);
        }

        dissectedId = byte.MaxValue;
        canDissection = false;
        if (AmongUsClient.Instance.AmHost) GameDataManager.RecordEvent("ButcherDissect", butcher.PlayerId, targetId);
        SoundEffectsManager.Play("cleanerClean");
    }

    public static void clearAndReload()
    {
        butcher = null;
        dissectedId = byte.MaxValue;
        canDissection = true;
        dissectionCooldown = CustomOptionHolder.butcherDissectionCooldown.GetFloat();
        dissectionDuration = CustomOptionHolder.butcherDissectionDuration.GetFloat();
        dissectedBodyCount = CustomOptionHolder.butcherDissectedBodyCount.GetInt();
    }
}