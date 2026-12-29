using UnityEngine;

/// <summary>播放 Enemy2 本體的召喚、攻擊與死亡音效。</summary>
[DisallowMultipleComponent]
[AddComponentMenu("Koto/Combat/Enemy2 Sound Effect")]
public sealed class Enemy2SoundEffect : MonoBehaviour
{
    [SerializeField] private EnemyStateHealth health;
    [SerializeField] private EnemyAnimationController animations;
    [SerializeField] private EnemyPlayerAttackController combat;
    [SerializeField] private AudioSource source;

    [Header("本體音效")]
    [SerializeField, InspectorName("召喚音效")] private AudioClip summonClip;
    [SerializeField, InspectorName("攻擊音效")] private AudioClip attackClip;
    [SerializeField, InspectorName("死亡音效")] private AudioClip deathClip;
    [SerializeField, InspectorName("受擊音效")] private AudioClip hitClip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

    private AudioSource hitSource;
    private bool wasSummoning;
    private bool wasAttacking;
    private bool dying;

    private void Awake()
    {
        if (health == null) health = GetComponent<EnemyStateHealth>();
        if (animations == null) animations = GetComponent<EnemyAnimationController>();
        if (combat == null) combat = GetComponent<EnemyPlayerAttackController>();
        if (source == null)
        {
            // 音源留在控制器根物件，避免本體隱藏時中斷死亡音效。
            source = gameObject.AddComponent<AudioSource>();
        }
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        hitSource = gameObject.AddComponent<AudioSource>();
        hitSource.playOnAwake = false;
        hitSource.spatialBlend = 1f;
    }

    private void OnEnable()
    {
        if (health != null)
        {
            health.HitReceived += OnHitReceived;
            health.BodyKilled += OnBodyDefeated;
            health.Revived += OnRevived;
        }
    }

    private void Update()
    {
        bool summoning = animations != null && animations.IsBodySummoning;
        bool attacking = combat != null && combat.IsBodyAttacking;
        if (!dying)
        {
            if (summoning && !wasSummoning) Play(summonClip);
            else if (attacking && !wasAttacking) Play(attackClip);
        }
        wasSummoning = summoning;
        wasAttacking = attacking;
    }

    private void Play(AudioClip clip)
    {
        if (source == null || clip == null) return;
        source.Stop();
        source.clip = clip;
        source.volume = volume;
        source.Play();
    }

    private void OnHitReceived()
    {
        if (hitSource != null && hitClip != null)
            hitSource.PlayOneShot(hitClip, volume);
    }

    private void OnBodyDefeated()
    {
        dying = true;
        Play(deathClip);
    }

    private void OnRevived()
    {
        dying = false;
        wasSummoning = false;
        wasAttacking = false;
    }

    private void OnDisable()
    {
        if (health != null)
        {
            health.HitReceived -= OnHitReceived;
            health.BodyKilled -= OnBodyDefeated;
            health.Revived -= OnRevived;
        }
        if (source != null) source.Stop();
        if (hitSource != null) hitSource.Stop();
        wasSummoning = false;
        wasAttacking = false;
        dying = false;
    }
}


