using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>由目前使用中的場景決定背景音樂。</summary>
[DisallowMultipleComponent]
[AddComponentMenu("Koto/背景音樂控制器")]
public sealed class BackgroundMusicController : MonoBehaviour
{
    [SerializeField, InspectorName("背景音樂")]
    [Tooltip("此場景的背景音樂。留空時淡出目前音樂。")]
    private AudioClip backgroundMusic;

    [SerializeField, Range(0f, 1f), InspectorName("音量")]
    private float volume = 1f;

    [SerializeField, Min(0.01f), InspectorName("音樂淡入淡出秒數")]
    private float fadeDuration = 1.5f;

    private float lastVolume;
    private AudioClip lastClip;

    private void OnEnable()
    {
        if (Application.isPlaying && gameObject.scene == SceneManager.GetActiveScene()) Apply();
    }

    private void Update()
    {
        if (gameObject.scene != SceneManager.GetActiveScene()) return;
        if (lastVolume != volume || lastClip != backgroundMusic) Apply();
    }

    private void Apply()
    {
        lastVolume = volume;
        lastClip = backgroundMusic;
        MusicCrossfader.Play(backgroundMusic, volume, fadeDuration);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEvents()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.activeSceneChanged -= ActiveSceneChanged;
        SceneManager.sceneLoaded += SceneLoaded;
        SceneManager.activeSceneChanged += ActiveSceneChanged;
    }

    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene == SceneManager.GetActiveScene()) SelectMusic(scene);
    }

    private static void ActiveSceneChanged(Scene previous, Scene next) => SelectMusic(next);

    private static void SelectMusic(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (BackgroundMusicController controller in root.GetComponentsInChildren<BackgroundMusicController>())
                if (controller.isActiveAndEnabled)
                {
                    controller.Apply();
                    return;
                }
        MusicCrossfader.Play(null, 0, 1.5f);
    }
}

/// <summary>兩個常駐音源交替播放，保留同一曲目的播放位置。</summary>
internal sealed class MusicCrossfader : MonoBehaviour
{
    private static MusicCrossfader instance;
    private AudioSource[] sources;
    private AudioSource target;
    private Coroutine fade;
    private float targetVolume;

    public static void Play(AudioClip clip, float volume, float duration)
    {
        if (instance == null)
        {
            if (clip == null) return;
            var go = new GameObject("Koto Background Music");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<MusicCrossfader>();
            instance.sources = new AudioSource[2];
            for (int i = 0; i < 2; i++)
            {
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0;
                source.volume = 0;
                instance.sources[i] = source;
            }
        }
        instance.SetTrack(clip, Mathf.Clamp01(volume), Mathf.Max(0.01f, duration));
    }

    private void SetTrack(AudioClip clip, float volume, float duration)
    {
        if ((target != null ? target.clip : null) == clip && Mathf.Approximately(targetVolume, volume)) return;
        if (fade != null) StopCoroutine(fade);
        target = null;
        if (clip != null)
        {
            foreach (AudioSource source in sources)
                if (source.clip == clip && source.isPlaying) { target = source; break; }
            if (target == null)
            {
                target = sources[0].volume <= sources[1].volume ? sources[0] : sources[1];
                target.Stop();
                target.clip = clip;
                target.volume = 0;
                target.Play();
            }
        }
        targetVolume = volume;
        fade = StartCoroutine(Fade(duration));
    }

    private IEnumerator Fade(float duration)
    {
        float first = sources[0].volume;
        float second = sources[1].volume;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            float t = Mathf.SmoothStep(0, 1, elapsed / duration);
            sources[0].volume = Mathf.Lerp(first, sources[0] == target ? targetVolume : 0, t);
            sources[1].volume = Mathf.Lerp(second, sources[1] == target ? targetVolume : 0, t);
            yield return null;
        }
        foreach (AudioSource source in sources)
        {
            source.volume = source == target ? targetVolume : 0;
            if (source != target) { source.Stop(); source.clip = null; }
        }
        fade = null;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
