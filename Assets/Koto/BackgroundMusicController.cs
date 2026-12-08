using UnityEngine;

/// <summary>依場景設定背景音樂；相鄰場景使用同一曲目時沿用目前播放進度。</summary>
[DisallowMultipleComponent]
[AddComponentMenu("Koto/背景音樂控制器")]
public sealed class BackgroundMusicController : MonoBehaviour
{
    [SerializeField, InspectorName("背景音樂")]
    [Tooltip("此場景的背景音樂。留空時停止目前背景音樂。")]
    private AudioClip backgroundMusic;

    [SerializeField, Range(0f, 1f), InspectorName("音量")]
    [Tooltip("背景音樂音量；0 為靜音，1 為原始音量。")]
    private float volume = 1f;

    private const string PlayerObjectName = "Koto Background Music";
    private static AudioSource musicSource;

    private void Awake()
    {
        ApplyMusic();
    }

    private void OnEnable()
    {
        // 支援播放模式中啟用元件，以及場景載入後才啟用的物件。
        if (Application.isPlaying) ApplyMusic();
    }

    private void Update()
    {
        // 即時套用 Inspector 調整，也讓同一曲目跨場景時使用新場景的音量。
        if (Application.isPlaying && musicSource != null)
            musicSource.volume = Mathf.Clamp01(volume);
    }

    private void ApplyMusic()
    {
        EnsureMusicSource();
        musicSource.volume = Mathf.Clamp01(volume);

        if (backgroundMusic == null)
        {
            if (musicSource.isPlaying) musicSource.Stop();
            musicSource.clip = null;
            return;
        }

        // 以 AudioClip 物件比較，場景交界即使短暫重複呼叫也不會重播。
        if (musicSource.clip == backgroundMusic)
        {
            if (!musicSource.isPlaying) musicSource.Play();
            return;
        }

        musicSource.Stop();
        musicSource.clip = backgroundMusic;
        musicSource.Play();
    }

    private static void EnsureMusicSource()
    {
        if (musicSource != null) return;

        GameObject player = GameObject.Find(PlayerObjectName);
        if (player == null)
        {
            player = new GameObject(PlayerObjectName);
            DontDestroyOnLoad(player);
        }

        musicSource = player.GetComponent<AudioSource>();
        if (musicSource == null) musicSource = player.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
    }
}
