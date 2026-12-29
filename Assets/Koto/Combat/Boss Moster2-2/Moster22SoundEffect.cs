using UnityEngine;

/// <summary>依 Boss 的動畫階段切換音效。</summary>
[DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
[AddComponentMenu("Koto/Combat/Moster2-2 音效")]
public sealed class Moster22SoundEffect : MonoBehaviour
{
    [SerializeField, InspectorName("吼叫音效")] private AudioClip roarClip;
    [SerializeField, InspectorName("攻擊音效")] private AudioClip attackClip;
    [SerializeField, InspectorName("死亡音效")] private AudioClip deathClip;
    [SerializeField, InspectorName("待機音效")] private AudioClip idleClip;

    private AudioSource source;
    private AudioSource deathSource;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        if (source == null) source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
    }

    public void PlayRoar() => Play(roarClip, false);
    public void PlayAttack() => Play(attackClip, false);
    public void PlayIdle() => Play(idleClip, true);
    public void StopPhase() => Play(null, false);

    private void Play(AudioClip clip, bool loop)
    {
        if (source == null) source = GetComponent<AudioSource>();
        source.Stop();
        source.playOnAwake = false;
        source.loop = loop;
        source.clip = clip;
        if (clip != null) source.Play();
    }

    public void PlayDeath()
    {
        Play(null, false);
        if (deathClip == null || deathSource != null) return;
        // Boss 很快停用，讓死亡音效獨立播放至結束。
        GameObject host = new GameObject("Moster2-2 Death Audio");
        host.transform.position = transform.position;
        deathSource = host.AddComponent<AudioSource>();
        deathSource.playOnAwake = false;
        deathSource.spatialBlend = source.spatialBlend;
        deathSource.volume = source.volume;
        deathSource.clip = deathClip;
        deathSource.Play();
        Destroy(host, deathClip.length + 0.1f);
    }

    private void OnDisable()
    {
        if (source != null) source.Stop();
    }
}
