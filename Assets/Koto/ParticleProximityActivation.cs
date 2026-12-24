using UnityEngine;

/// <summary>依玩家距離暫停循環粒子。一次性粒子維持原本的播放方式。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem))]
[AddComponentMenu("Koto/粒子距離控制")]
public sealed class ParticleProximityActivation : MonoBehaviour
{
    [SerializeField, Min(0.1f), InspectorName("玩家啟動距離")] private float activationDistance = 15f;
    [SerializeField, Min(0f), InspectorName("效果範圍半徑")] private float effectRadius;
    private ParticleSystem particles;
    private ParticleSystemRenderer particleRenderer;
    private bool suspended;
    private bool rendererWasEnabled;
    private float nextCheck;
    public bool InRange { get; private set; } = true;

    public void SetEffectRadius(float radius) => effectRadius = Mathf.Max(0f, radius);

    private void Awake()
    {
        particles = GetComponent<ParticleSystem>();
        particleRenderer = GetComponent<ParticleSystemRenderer>();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.25f;
        InRange = EnemyProximityActivation.IsNear(this, activationDistance + effectRadius);
        if (particles == null || !particles.main.loop) return;
        if (!InRange && !suspended && particles.isPlaying)
        {
            suspended = true;
            rendererWasEnabled = particleRenderer != null && particleRenderer.enabled;
            particles.Pause(false);
            if (particleRenderer != null) particleRenderer.enabled = false;
        }
        else if (InRange && suspended) Resume();
    }

    private void Resume()
    {
        if (!suspended) return;
        suspended = false;
        if (particles != null) particles.Play(false);
        if (particleRenderer != null) particleRenderer.enabled = rendererWasEnabled;
    }

    private void OnDisable()
    {
        Resume();
        InRange = true;
        nextCheck = 0f;
    }
}
