using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public sealed class CameraOcclusionFade : MonoBehaviour
{
    [SerializeField, Range(0.05f, 1f)] private float occludedOpacity = 0.4f;
    [SerializeField, Min(0.1f)] private float fadeSpeed = 5f;
    [SerializeField, Min(0f)] private float playerHeight = 1f;
    [SerializeField, Min(0.05f), InspectorName("攝影機附近柔化距離")] private float cameraFadeDistance = 4f;
    private static int revision;
    public static void RequestRefresh() => revision++;
    private int seenRevision = -1;
    private Camera view;
    private CameraFollow follow;
    private Shader shader;
    private sealed class Group
    {
        public readonly List<MeshRenderer> renderers = new List<MeshRenderer>();
        public readonly List<Material[]> originals = new List<Material[]>();
        public readonly List<Material[]> copies = new List<Material[]>();
        public readonly List<ShadowCastingMode> shadows = new List<ShadowCastingMode>();
        public float progress;
        public bool converted;
    }
    private readonly Dictionary<Transform, Group> groups = new Dictionary<Transform, Group>();

    private void OnEnable()
    {
        view = GetComponent<Camera>();
        follow = GetComponent<CameraFollow>();
        shader = Resources.Load<Shader>("BuildingTransparency");
        SceneManager.sceneLoaded += Loaded;
        SceneManager.sceneUnloaded += Unloaded;
        seenRevision = -1;
    }
    private void Loaded(Scene scene, LoadSceneMode mode) => RequestRefresh();
    private void Unloaded(Scene scene) => RequestRefresh();

    private static Transform Root(Transform t)
    {
        Transform root = null;
        for (; t != null; t = t.parent)
        {
            if (t.CompareTag("floor")) return null;
            if (t.GetComponent<BuildingOccluder>() != null) return t;
            string n = t.name;
            if (n.IndexOf("floor", System.StringComparison.OrdinalIgnoreCase) >= 0) continue;
            if ((n.Length > 2 && (n[0] == 'B' || n[0] == 'b') &&
                 (n[1] == '_' || n[1] == '-') && char.IsDigit(n[2])) ||
                n.IndexOf("building", System.StringComparison.OrdinalIgnoreCase) >= 0) root = t;
        }
        return root;
    }
    private void Refresh()
    {
        Clear();
        seenRevision = revision;
        foreach (MeshRenderer renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            Transform root = Root(renderer.transform);
            if (root == null) continue;
            if (!groups.TryGetValue(root, out Group group)) groups.Add(root, group = new Group());
            group.renderers.Add(renderer);
        }
    }
    private void LateUpdate()
    {
        if (seenRevision != revision) Refresh();
        Transform player = follow != null ? follow.player : null;
        if (view == null || player == null) return;
        Vector3 destination = player.position + Vector3.up * playerHeight;
        Vector3 delta = destination - view.transform.position;
        float distance = delta.magnitude;
        if (distance < 0.001f) return;
        Ray ray = new Ray(view.transform.position, delta / distance);
        SortingGroup pg = player.GetComponentInParent<SortingGroup>();
        Renderer pr = player.GetComponentInChildren<Renderer>();
        int pl = pg != null ? pg.sortingLayerID : pr != null ? pr.sortingLayerID : 0;
        int po = pg != null ? pg.sortingOrder : pr != null ? pr.sortingOrder : 0;
        foreach (Group group in groups.Values)
        {
            bool blocked = false;
            foreach (MeshRenderer r in group.renderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.bounds.SqrDistance(view.transform.position) <= cameraFadeDistance * cameraFadeDistance)
                { blocked = true; break; }
                if (
                    !r.bounds.IntersectRay(ray, out float entry) || entry >= distance) continue;
                Collider c = r.GetComponent<Collider>();
                if (c != null && c.enabled && !c.bounds.Contains(ray.origin) && !c.Raycast(ray, out _, distance)) continue;
                SortingGroup sg = r.GetComponentInParent<SortingGroup>();
                int layer = sg != null ? sg.sortingLayerID : r.sortingLayerID;
                int order = sg != null ? sg.sortingOrder : r.sortingOrder;
                int difference = SortingLayer.GetLayerValueFromID(layer).CompareTo(SortingLayer.GetLayerValueFromID(pl));
                if (difference > 0 || (difference == 0 && (order > po ||
                    (order == po && Vector3.Dot(r.bounds.center - view.transform.position, view.transform.forward) <
                    Vector3.Dot(player.position - view.transform.position, view.transform.forward)))))
                { blocked = true; break; }
            }
            group.progress = Mathf.MoveTowards(group.progress, blocked ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
            if (group.progress > 0f)
            {
                if (!group.converted) Convert(group);
                float opacity = Mathf.Lerp(1f, occludedOpacity, Mathf.SmoothStep(0f, 1f, group.progress));
                foreach (Material[] array in group.copies)
                    foreach (Material m in array) if (m != null)
                    {
                        m.SetFloat("_Opacity", opacity);
                        m.SetFloat("_CameraFadeDistance", cameraFadeDistance);
                    }
            }
            else if (group.converted) Restore(group);
        }
    }
    private void Convert(Group group)
    {
        if (shader == null) return;
        group.converted = true;
        foreach (MeshRenderer r in group.renderers)
        {
            if (r == null)
            {
                group.originals.Add(null); group.copies.Add(null); group.shadows.Add(ShadowCastingMode.Off);
                continue;
            }
            Material[] originals = r.sharedMaterials;
            Material[] copies = new Material[originals.Length];
            for (int i = 0; i < originals.Length; i++)
            {
                Material src = originals[i];
                if (src == null) continue;
                Material m = new Material(shader);
                string tex = src.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                if (src.HasProperty(tex) && src.GetTexture(tex) != null)
                {
                    m.SetTexture("_BaseMap", src.GetTexture(tex));
                    m.SetTextureScale("_BaseMap", src.GetTextureScale(tex));
                    m.SetTextureOffset("_BaseMap", src.GetTextureOffset(tex));
                }
                string color = src.HasProperty("_BaseColor") ? "_BaseColor" : "_Color";
                Color tint = src.HasProperty(color) ? src.GetColor(color) : Color.white;
                bool clip = src.IsKeywordEnabled("_ALPHATEST_ON");
                if (!clip) tint.a = 1f;
                m.SetColor("_BaseColor", tint);
                m.SetFloat("_AlphaClip", clip ? 1f : 0f);
                m.SetFloat("_Cutoff", src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f);
                copies[i] = m;
            }
            group.originals.Add(originals); group.copies.Add(copies); group.shadows.Add(r.shadowCastingMode);
            r.sharedMaterials = copies;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
    }
    private void Restore(Group group)
    {
        for (int i = 0; i < group.renderers.Count; i++)
        {
            if (group.renderers[i] != null)
            {
                group.renderers[i].sharedMaterials = group.originals[i];
                group.renderers[i].shadowCastingMode = group.shadows[i];
            }
            if (group.copies[i] != null)
                foreach (Material m in group.copies[i]) if (m != null) Destroy(m);
        }
        group.originals.Clear(); group.copies.Clear(); group.shadows.Clear(); group.converted = false;
    }
    private void Clear()
    {
        foreach (Group group in groups.Values) if (group.converted) Restore(group);
        groups.Clear();
    }
    private void OnDisable()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneUnloaded -= Unloaded;
        Clear();
    }
}
