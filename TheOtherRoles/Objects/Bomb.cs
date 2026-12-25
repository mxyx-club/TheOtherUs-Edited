using BepInEx.Unity.IL2CPP.Utils.Collections;

namespace TheOtherRoles.Objects;

public class Bomb : NetworkCustomObject
{
    static Bomb()
    {
        Register<Bomb>((pos, payload) => OwnerFrom(payload) is { } owner ? new Bomb(owner, pos) : null);
    }

    public static Sprite defuseSprite = new ResourceSprite("Bomb_Button_Defuse.png");
    private static Sprite bombSprite = new ResourceSprite("Bomb.png", 300f);
    private static Sprite backgroundSprite => new ResourceSprite("TheOtherRoles.Resources.BombBackground.png", 110f / Terrorist.destructionRange);

    public static Bomb TargetBomb;
    public GameObject Background;
    public SpriteRenderer BackgroundRenderer;

    public Bomb(PlayerControl player, Vector3 pos) : base(player)
    {
        IsActive = false;

        GameObject.name = "Bomb " + Id;
        GameObject.layer = 11;
        GameObject.transform.position = new Vector3(pos.x, pos.y, pos.z - 0.001f);
        Renderer.sprite = bombSprite;

        if (!Terrorist.selfExplosion)
        {
            Background = new GameObject("Background") { layer = 11 };
            Background.transform.SetParent(GameObject.transform);
            Background.transform.localPosition = new Vector3(0, 0, -0.01f);

            BackgroundRenderer = Background.AddComponent<SpriteRenderer>();
            BackgroundRenderer.sprite = backgroundSprite;
            BackgroundRenderer.color = Color.white;
        }

        bool canSee = !Terrorist.selfExplosion && (player.AmOwner || PlayerControl.LocalPlayer.IsImpostor(AndCat: true) || CanSeeGhostInfo);
        GameObject.SetActive(canSee);
        Background?.SetActive(canSee);
        if (Terrorist.selfExplosion)
        {
            IsActive = true;
            _ = new LateTask(explode, 0.1f);
        }
        else
        {
            _ = new LateTask(() => ActivateBomb(pos), Terrorist.bombActiveAfter);
        }
    }

    private void ActivateBomb(Vector3 pos)
    {
        if (GameObject == null || Behaviour == null) return;

        GameObject.SetActive(!Terrorist.selfExplosion);
        Background?.SetActive(!Terrorist.selfExplosion);
        IsActive = true;

        SoundEffectsManager.PlayAtPosition("bombFuseBurning", pos, Terrorist.destructionTime, Terrorist.soundRange, true);
        Behaviour.StartCoroutine(ExplosionCountdown().WrapToIl2Cpp());
    }

    private IEnumerator ExplosionCountdown()
    {
        float timer = 0f;
        Color startColor = Color.white;
        Color endColor = Color.red;

        while (timer < Terrorist.destructionTime && BackgroundRenderer != null)
        {
            timer += Time.deltaTime;
            float progress = timer / Terrorist.destructionTime;

            BackgroundRenderer.color = Color.Lerp(startColor, endColor, progress);

            yield return null;
        }

        if (timer >= Terrorist.destructionTime) explode();
    }

    public void explode()
    {
        if (GameObject == null)
        {
            Destroy();
            return;
        }

        try
        {
            var position = GameObject.transform.position;

            SoundEffectsManager.PlayAtPosition("bombExplosion", position, maxDuration: 1.6f, range: Terrorist.soundRange);

            if (IsDecider)
            {
                foreach (var p in PlayerControl.AllPlayerControls.GetFastEnumerator())
                {
                    if (!p.IsAlive()) continue;

                    if (Terrorist.selfExplosion && p == Owner)
                    {
                        RpcCustomMurderPlayer(Owner, Owner, false, true, CustomDeathReason.BombVictim);
                        continue;
                    }

                    if (Vector2.Distance(position, p.transform.position) <= Terrorist.destructionRange)
                        RpcCustomMurderPlayer(Owner, p, false, false, CustomDeathReason.Bomb);
                }
            }
        }
        catch (Exception e)
        {
            Error($"Bomb explode: {e}", "Bomb");
        }
        finally
        {
            Destroy();
        }
    }

    public override void OnDestroy()
    {
        if (TargetBomb == this) TargetBomb = null;

        SoundEffectsManager.Stop("bombFuseBurning");
        BackgroundRenderer = null;
        if (Background != null) { Background.Destroy(); Background = null; }
        base.OnDestroy();
    }

    public override void OnMeetingStart()
    {
        Destroy();
    }

    public override void Update()
    {
        if (Terrorist.selfExplosion) return;

        var canSee = IsActive
                  || Owner != null && Owner.AmOwner
                  || PlayerControl.LocalPlayer.IsImpostor(AndCat: true)
                  || CanSeeGhostInfo;

        GameObject.SetActive(canSee);
        Background?.SetActive(canSee);

        if (Background != null)
        {
            Background.transform.Rotate(Vector3.forward * 50 * Time.fixedDeltaTime);
        }
    }
}