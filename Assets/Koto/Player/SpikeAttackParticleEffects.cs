using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Adds small attack particles to the existing frame animated Spike Effect sprites.
/// The sprite GameObjects are enabled by the attack clips, so their activation is
/// used as the frame accurate trigger instead of a time based animation event.
/// </summary>
[DisallowMultipleComponent]
public sealed class SpikeAttackParticleEffects : MonoBehaviour
{
    [SerializeField] private string spikeEffectName = "Spike Effect";
    [SerializeField] private string chargedSpikeEffectName = "Spike Effect2";

    private Transform spikeEffect;
    private Transform chargedSpikeEffect;
    private ParticleSystem spikeBurst;
    private ParticleSystem chargeStream;
    private ParticleSystem chargeBurst;
    private bool previousSpikeActive;
    private bool previousChargedSpikeActive;

    private void Awake()
    {
        spikeEffect = FindChild(transform, spikeEffectName);
        chargedSpikeEffect = FindChild(transform, chargedSpikeEffectName);
        Material particleMaterial = FindCompatibleMaterial(spikeEffect, chargedSpikeEffect);

        if (spikeEffect != null)
            spikeBurst = CreateBurst("Spike Attack Burst", spikeEffect, particleMaterial, new Color(0.78f, 0.96f, 1f, 1f), 30, 0.34f);

        if (chargedSpikeEffect != null)
        {
            chargeStream = CreateCharge(chargedSpikeEffect, particleMaterial);
            chargeBurst = CreateBurst("Spike Charge Release", transform, particleMaterial, new Color(0.84f, 0.98f, 1f, 1f), 40, 0.42f);
        }

        previousSpikeActive = spikeEffect != null && spikeEffect.gameObject.activeInHierarchy;
        previousChargedSpikeActive = chargedSpikeEffect != null && chargedSpikeEffect.gameObject.activeInHierarchy;
    }

    private void LateUpdate()
    {
        bool spikeActive = spikeEffect != null && spikeEffect.gameObject.activeInHierarchy;
        if (spikeActive && !previousSpikeActive)
            PlayBurst(spikeBurst);
        previousSpikeActive = spikeActive;

        bool chargedActive = chargedSpikeEffect != null && chargedSpikeEffect.gameObject.activeInHierarchy;
        if (chargedActive && !previousChargedSpikeActive)
            chargeStream?.Play(true);
        else if (!chargedActive && previousChargedSpikeActive)
        {
            chargeStream?.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (chargeBurst != null) chargeBurst.transform.position = chargedSpikeEffect.position;
            PlayBurst(chargeBurst);
        }
        previousChargedSpikeActive = chargedActive;
    }

    private static Transform FindChild(Transform root, string childName)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == childName) return child;
        return null;
    }

    private static Material FindCompatibleMaterial(Transform first, Transform second)
    {
        SpriteRenderer sprite = first != null ? first.GetComponent<SpriteRenderer>() : null;
        if (sprite == null && second != null) sprite = second.GetComponent<SpriteRenderer>();
        if (sprite != null && sprite.sharedMaterial != null) return sprite.sharedMaterial;

        // Explicitly use Unity's 2D sprite shader. The implicit particle default
        // can render as magenta when a project has no compatible particle shader.
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;

        const int textureSize = 64;
        var texture = new Texture2D(textureSize, textureSize, TextureFormat.RGBA32, false, true)
        {
            name = "Soft Edge Circle Particle",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color[textureSize * textureSize];
        for (int y = 0; y < textureSize; y++)
        for (int x = 0; x < textureSize; x++)
        {
            float dx = (x + 0.5f - textureSize * 0.5f) / (textureSize * 0.5f);
            float dy = (y + 0.5f - textureSize * 0.5f) / (textureSize * 0.5f);
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            pixels[y * textureSize + x] = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0.55f, 1f, distance));
        }
        texture.SetPixels(pixels);
        texture.Apply(false, true);

        var material = new Material(shader)
        {
            name = "Soft Edge Blue White Particle",
            renderQueue = (int)RenderQueue.Transparent
        };
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        return material;
    }

    private static ParticleSystem CreateBurst(string name, Transform parent, Material material, Color color, int count, float lifetime)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = lifetime;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.65f, lifetime);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.15f);
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.22f;
        shape.arc = 360f;
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 20;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    private static ParticleSystem CreateCharge(Transform parent, Material material)
    {
        GameObject go = new GameObject("Spike Charge Gathering Light");
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.22f, 0.48f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.105f);
        main.startColor = new Color(0.78f, 0.96f, 1f, 1f);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = 48;
        var emission = ps.emission;
        emission.rateOverTime = 58f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.9f;
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.radial = new ParticleSystem.MinMaxCurve(-1.8f, -0.65f);
        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 19;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return ps;
    }

    private static void PlayBurst(ParticleSystem ps)
    {
        if (ps == null) return;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Play(true);
        ps.Emit(34);
    }
}
