namespace TheOtherRoles;

// Class to preload all audio/sound effects that are contained in the embedded resources.
// The effects are made available through the soundEffects Dict / the get and the play methods.
public static class SoundEffectsManager
{
    private static Dictionary<string, AudioClip> soundEffects = new();
    private static readonly List<PositionalSound> positionalSounds = new();

    private sealed class PositionalSound
    {
        public AudioSource Source;
        public AudioClip Clip;
    }

    public static void Load()
    {
        soundEffects = new Dictionary<string, AudioClip>();
        Assembly assembly = Assembly.GetExecutingAssembly();
        string[] resourceNames = assembly.GetManifestResourceNames();

        /* Old way of loading .raw files. Left here for reference -Gendelo
        foreach (string resourceName in resourceNames)
        {
            if (resourceName.Contains("TheOtherRoles.Resources.SoundEffects.") && (resourceName.Contains(".raw") || resourceName.Contains(".ogg")))
            {
                soundEffects.Add(resourceName, Helpers.loadAudioClipFromResources(resourceName));
            }
        }*/

        var resourceBundle = assembly.GetManifestResourceStream("TheOtherRoles.Resources.AssetsBundle.audio");
        var assetBundle = AssetBundle.LoadFromMemory(resourceBundle.ReadFully());
        foreach (var f in assetBundle.GetAllAssetNames())
        {
            /*AudioClip clip = assetBundle.LoadAsset<AudioClip>(f);
            if (clip != null)
            {
                clip.LoadAudioData();
                soundEffects.Add(f, clip.DontUnload());
            }*/
            soundEffects.Add(f, assetBundle.LoadAsset<AudioClip>(f).DontUnload());
        }
        assetBundle.Unload(false);
    }

    public static AudioClip Get(string path)
    {
        // Convenience: As as SoundEffects are stored in the same folder, allow using just the name as well
        path = "assets/audio/" + path.ToLower() + ".ogg";
        return soundEffects.TryGetValue(path, out var returnValue) ? returnValue : null;
    }

    public static void Play(string path, float volume = 0.7f, bool loop = false)
    {
        if (!Constants.ShouldPlaySfx()) return;
        AudioClip clipToPlay = Get(path);
        if (clipToPlay == null) return;
        Stop(path);
        if (!ModOption.enableSoundEffects) return;
        AudioSource source = SoundManager.Instance.PlaySound(clipToPlay, loop, volume, SoundManager.Instance.SfxChannel);
        if (source != null) source.loop = loop;
    }

    public static AudioSource PlayAtPosition(string path, Vector2 position, float maxDuration = -1f, float range = 5f, bool loop = false, float volume = 1f)
    {
        if (!ModOption.enableSoundEffects || !Constants.ShouldPlaySfx()) return null;
        AudioClip clipToPlay = Get(path);
        if (clipToPlay == null || HudManager.Instance == null) return null;
        if (maxDuration <= 0f) maxDuration = clipToPlay.length + 0.1f;

        var go = new GameObject("TorSfx_" + path);
        go.transform.position = position;
        var source = go.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = SoundManager.Instance.SfxChannel;
        source.spatialBlend = 0f;
        source.playOnAwake = false;
        source.loop = loop;
        source.volume = volume;
        source.clip = clipToPlay;
        source.Play();
        positionalSounds.Add(new PositionalSound { Source = source, Clip = clipToPlay });

        HudManager.Instance.StartCoroutine(Effects.Lerp(maxDuration, new Action<float>((p) =>
        {
            if (source == null) return;
            if (p >= 1f)
            {
                Destroy(source);
                return;
            }
            var local = PlayerControl.LocalPlayer;
            if (local == null) return;
            float distance = Vector2.Distance(position, local.GetTruePosition());
            source.volume = range > 0f && distance < range ? volume * (1f - distance / range) : 0f;
        })));
        return source;
    }

    public static void Stop(AudioSource source)
    {
        if (source == null) return;
        Destroy(source);
    }

    private static void Destroy(AudioSource source)
    {
        positionalSounds.RemoveAll(s => s.Source == null || ReferenceEquals(s.Source, source));
        if (source != null) UObject.Destroy(source.gameObject);
    }

    public static void Stop(string path)
    {
        var clip = Get(path);
        if (clip == null) return;
        foreach (var sound in positionalSounds.ToArray())
        {
            if (sound.Clip == clip) Destroy(sound.Source);
        }
        if (Constants.ShouldPlaySfx()) SoundManager.Instance.StopSound(clip);
    }

    public static void StopAll()
    {
        foreach (var sound in positionalSounds.ToArray())
        {
            if (sound.Source != null) UObject.Destroy(sound.Source.gameObject);
        }
        positionalSounds.Clear();
        if (soundEffects == null || !Constants.ShouldPlaySfx()) return;
        try
        {
            foreach (var clip in soundEffects.Values)
            {
                if (clip != null) SoundManager.Instance.StopSound(clip);
            }
        }
        catch { }
    }
}