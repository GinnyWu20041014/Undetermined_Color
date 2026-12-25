using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>只對使用 wall light 材質的表面套用電子光閃動。</summary>
public sealed class WallLightFlicker : MonoBehaviour
{
    [SerializeField, Min(0.1f)] private float flickerSpeed = 12f;
    [SerializeField, Range(0f, 1f)] private float flickerStrength = 0.55f;
    private Renderer target;
    private MaterialPropertyBlock block;
    private Color[] baseColors, emissions;
    private bool[] selected;
    private float phase;
    private float nextTick;
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Emission = Shader.PropertyToID("_EmissionColor");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneLoaded += SceneLoaded;
    }

    private static void SceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (r.gameObject.scene != scene || r.GetComponent<WallLightFlicker>() != null) continue;
            foreach (Material m in r.sharedMaterials)
            {
                if (m == null || !string.Equals(m.name, "wall light", System.StringComparison.OrdinalIgnoreCase)) continue;
                r.gameObject.AddComponent<WallLightFlicker>();
                break;
            }
        }
    }

    private void Awake()
    {
        target = GetComponent<Renderer>();
        if (target == null) { enabled = false; return; }
        block = new MaterialPropertyBlock();
        Material[] materials = target.sharedMaterials;
        baseColors = new Color[materials.Length];
        emissions = new Color[materials.Length];
        selected = new bool[materials.Length];
        for (int i = 0; i < materials.Length; i++)
        {
            Material m = materials[i];
            if (m == null || !string.Equals(m.name, "wall light", System.StringComparison.OrdinalIgnoreCase)) continue;
            selected[i] = true;
            baseColors[i] = m.HasProperty(BaseColor) ? m.GetColor(BaseColor) : Color.white;
            emissions[i] = m.HasProperty(Emission) ? m.GetColor(Emission) : Color.black;
        }
        phase = Random.Range(0f, 100f);
    }

    private void Update()
    {
        if (target == null || Time.time < nextTick) return;
        nextTick = Time.time + 0.04f;
        float noise = Mathf.PerlinNoise(phase, Time.time * flickerSpeed);
        float brightness = 1f - flickerStrength * (1f - noise);
        for (int i = 0; i < selected.Length; i++)
        {
            if (!selected[i]) continue;
            target.GetPropertyBlock(block, i);
            Color color = baseColors[i];
            color.r *= brightness; color.g *= brightness; color.b *= brightness;
            block.SetColor(BaseColor, color);
            block.SetColor(Emission, emissions[i] * brightness);
            target.SetPropertyBlock(block, i);
        }
    }

    private void OnDisable()
    {
        if (target == null || selected == null || block == null) return;
        for (int i = 0; i < selected.Length; i++)
        {
            if (!selected[i]) continue;
            target.GetPropertyBlock(block, i);
            block.SetColor(BaseColor, baseColors[i]);
            block.SetColor(Emission, emissions[i]);
            target.SetPropertyBlock(block, i);
        }
    }
}
