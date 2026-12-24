using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Rendering;

/// <summary>
/// 切換玩家的掃描模式，並在進入時播放由內向外、退出時播放由外向內的光圈。
/// 將此元件掛在玩家物件上即可使用。
/// </summary>
public class ScanningSystem : MonoBehaviour
{
    [Header("掃描模式")]
    [Tooltip("用來進入與退出掃描模式的按鍵")]
    [SerializeField] private KeyCode scanKey = KeyCode.Q;

    [Header("光圈外觀")]
    [Tooltip("光圈擴散到的最大半徑")]
    [SerializeField, Min(0.01f)] private float scanRadius = 5f;
    [Tooltip("光圈從中心擴散至最大半徑所需時間")]
    [SerializeField, Min(0.01f)] private float expansionDuration = 0.6f;
    [SerializeField, Min(0.001f)] private float ringWidth = 0.08f;
    [SerializeField] private Color ringColor = new Color(0f, 0.9f, 1f, 0.9f);
    [SerializeField, Range(12, 128)] private int ringSegments = 64;
    [Tooltip("光圈距離玩家腳下的高度")]
    [SerializeField] private float ringHeight = 0.05f;

    [Header("輪廓貼合")]
    [Tooltip("光圈會偵測這些圖層上的 Collider，並貼合最上方的表面。")]
    [SerializeField] private LayerMask surfaceLayers = ~0;
    [Tooltip("從光圈上方多高的位置往下偵測表面。")]
    [SerializeField, Min(0.01f)] private float surfaceRayStartHeight = 10f;
    [Tooltip("往下偵測表面的最遠距離。")]
    [SerializeField, Min(0.01f)] private float surfaceRayDistance = 30f;
    [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore;

    [Header("掃描畫面遮罩")]
    [Tooltip("掃描模式時覆蓋畫面的暗色遮罩。Alpha 值越大，背景越暗。")]
    [SerializeField] private Color scanMaskColor = new Color(0f, 0f, 0f, 0.65f);
    [Tooltip("遮罩的 UI 顯示層級；掃描文字所在 Canvas 的排序值需高於此數值。")]
    [SerializeField] private int maskSortingOrder = 100;

    [Header("掃描互動提示")]
    [SerializeField] private string interactionTag = "placementTarget";
    [SerializeField] private Color interactionOutlineColor = new Color(1f, 1f, 1f, 0.35f);
    [SerializeField, Range(1f, 6f)] private float interactionOutlineWidth = 2f;
    private RenderTexture interactionMask;
    private Material scanOverlayMaterial;
    private Shader silhouetteShader;
    private Material scanOccluderMaterial;
    private readonly Dictionary<Renderer, Material> interactionRenderers = new Dictionary<Renderer, Material>();
    private readonly HashSet<Renderer> outlinedRenderers = new HashSet<Renderer>();
    private readonly List<Renderer> scanOccluders = new List<Renderer>();
    private readonly HashSet<Renderer> currentRenderers = new HashSet<Renderer>();
    private readonly List<Renderer> removedRenderers = new List<Renderer>();
    private float nextInteractionRefresh;

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeCameraRendering;
        Camera.onPreRender += BeforeBuiltinCameraRendering;
    }

    private void BeforeCameraRendering(ScriptableRenderContext context, Camera view)
    {
        if (view == Camera.main) RenderInteractionMask(view);
    }

    private void BeforeBuiltinCameraRendering(Camera view)
    {
        if (GraphicsSettings.currentRenderPipeline == null && view == Camera.main)
            RenderInteractionMask(view);
    }

    private void RenderInteractionMask(Camera view)
    {
        if (!IsScanning || scanOverlayMaterial == null) return;
        if (view == null) return;
        if (Time.unscaledTime >= nextInteractionRefresh)
        {
            RefreshInteractionRenderers();
            nextInteractionRefresh = Time.unscaledTime + 0.5f;
        }
        if (interactionMask == null || interactionMask.width != Screen.width || interactionMask.height != Screen.height)
        {
            if (interactionMask != null) { interactionMask.Release(); Destroy(interactionMask); }
            interactionMask = new RenderTexture(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height), 24);
            interactionMask.name = "Scanning Interaction Silhouettes";
            interactionMask.wrapMode = TextureWrapMode.Clamp;
            interactionMask.Create();
            scanOverlayMaterial.SetTexture("_InteractionMask", interactionMask);
        }
        scanOverlayMaterial.SetColor("_OutlineColor", interactionOutlineColor);
        scanOverlayMaterial.SetFloat("_OutlineWidth", interactionOutlineWidth);
        using (CommandBuffer commands = new CommandBuffer())
        {
            commands.SetRenderTarget(interactionMask);
            commands.ClearRenderTarget(true, true, Color.clear);
            commands.SetViewport(view.pixelRect);
            // 在鏡頭完成跟隨、物件完成動畫後才繪製；明確傳入同一台鏡頭的投影。
            // 不依賴 URP 尚未設定好的 Unity 全域攝影機矩陣。
            commands.SetGlobalMatrix("_ScanViewProjection",
                GL.GetGPUProjectionMatrix(view.projectionMatrix, true) * view.worldToCameraMatrix);
            foreach (Renderer occluder in scanOccluders)
            {
                if (scanOccluderMaterial == null || occluder == null || !occluder.enabled || !occluder.gameObject.activeInHierarchy ||
                    (view.cullingMask & (1 << occluder.gameObject.layer)) == 0) continue;
                int submeshCount = Mathf.Max(1, occluder.sharedMaterials.Length);
                for (int submesh = 0; submesh < submeshCount; submesh++)
                    commands.DrawRenderer(occluder, scanOccluderMaterial, submesh, 0);
            }
            foreach (var entry in interactionRenderers)
            {
                Renderer renderer = entry.Key;
                if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                    (view.cullingMask & (1 << renderer.gameObject.layer)) == 0) continue;
                Material material = entry.Value;
                material.SetColor("_MaskColor", outlinedRenderers.Contains(renderer) ? Color.white : new Color(1, 0, 0, 1));
                if (renderer is SpriteRenderer sprite)
                {
                    if (sprite.sprite == null) continue;
                    material.SetTexture("_MainTex", sprite.sprite.texture);
                    material.SetFloat("_Opacity", sprite.color.a);
                    material.SetVector("_Flip", new Vector4(sprite.flipX ? -1 : 1, sprite.flipY ? -1 : 1, 0, 0));
                    commands.DrawRenderer(renderer, material, 0, 0);
                }
                else
                {
                    Material[] sources = renderer.sharedMaterials;
                    for (int i = 0; i < sources.Length; i++)
                    {
                        Material source = sources[i];
                        Texture texture = source != null && source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap")
                            : source != null && source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                        // 全域參數依 draw 分開記錄，避免多材質子網格共用最後一張貼圖。
                        commands.SetGlobalTexture("_ScanTexture", texture != null ? texture : Texture2D.whiteTexture);
                        string textureProperty = source != null && source.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        Vector2 tiling = source != null && source.HasProperty(textureProperty) ? source.GetTextureScale(textureProperty) : Vector2.one;
                        Vector2 offset = source != null && source.HasProperty(textureProperty) ? source.GetTextureOffset(textureProperty) : Vector2.zero;
                        commands.SetGlobalVector("_ScanTextureST", new Vector4(tiling.x, tiling.y, offset.x, offset.y));
                        commands.DrawRenderer(renderer, material, i, 1);
                    }
                }
            }
            Graphics.ExecuteCommandBuffer(commands);
        }
    }

    private void RefreshInteractionRenderers()
    {
        currentRenderers.Clear();
        outlinedRenderers.Clear();
        scanOccluders.Clear();
        var dormitory = UnityEngine.SceneManagement.SceneManager.GetSceneByName("dormitory");
        if (dormitory.IsValid() && dormitory.isLoaded)
        {
            foreach (Renderer renderer in Resources.FindObjectsOfTypeAll<Renderer>())
            {
                if (renderer == null || !renderer.gameObject.scene.IsValid() ||
                    renderer.gameObject.scene.name != "dormitory") continue;
                bool blocksScan = false;
                for (Transform current = renderer.transform; current != null; current = current.parent)
                {
                    if (current.name == "B_8_3" || current.CompareTag("Player"))
                    {
                        blocksScan = true;
                        break;
                    }
                }
                if (blocksScan) scanOccluders.Add(renderer);
            }
        }
        if (silhouetteShader != null && !string.IsNullOrWhiteSpace(interactionTag) && IsTagDefined(interactionTag))
            foreach (GameObject target in GameObject.FindGameObjectsWithTag(interactionTag))
                AddInteractionRenderers(target, true);
        if (silhouetteShader != null)
            foreach (GameObject target in scanRevealObjects)
                if (target != null && target.activeInHierarchy) AddInteractionRenderers(target, false);
        removedRenderers.Clear();
        foreach (var entry in interactionRenderers)
            if (!currentRenderers.Contains(entry.Key)) removedRenderers.Add(entry.Key);
        foreach (Renderer renderer in removedRenderers)
        {
            Destroy(interactionRenderers[renderer]);
            interactionRenderers.Remove(renderer);
        }
    }

    private void AddInteractionRenderers(GameObject target, bool outlined)
    {
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (!(renderer is SpriteRenderer) && !(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer)) continue;
            currentRenderers.Add(renderer);
            if (!interactionRenderers.ContainsKey(renderer)) interactionRenderers.Add(renderer, new Material(silhouetteShader));
            if (outlined) outlinedRenderers.Add(renderer);
        }
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCameraRendering;
        Camera.onPreRender -= BeforeBuiltinCameraRendering;
        CloseScanningImmediately();
    }

    [Header("掃描顯示物件 Tag")]
    [Tooltip("可增加多個 Tag。帶有這些 Tag 的物件只會在掃描模式中顯示。")]
    [SerializeField] private List<string> scanRevealTags = new List<string>();

    /// <summary>玩家目前是否處於掃描模式。</summary>
    public bool IsScanning { get; private set; }

    private LineRenderer ringRenderer;
    private Transform ringTransform;
    private GameObject scanMaskObject;
    private float expansionTimer;
    private bool isRingAnimating;
    private bool isContracting;
    private readonly RaycastHit[] surfaceHits = new RaycastHit[16];
    private readonly HashSet<GameObject> scanRevealObjects = new HashSet<GameObject>();
    private ItemPickupSystem itemPickupSystem;
    private PlayerHealth playerHealth;

    private void Awake()
    {
        CreateRingRenderer();
        CreateScanMask();
        SetScanPresentation(false);
        LogScanningStatus();
    }

    private void Update()
    {
        if (playerHealth == null) playerHealth = GetComponentInParent<PlayerHealth>(true);
        if (playerHealth != null && playerHealth.IsDead)
        {
            CloseScanningImmediately();
            return;
        }
        UpdateRingTransform();

        if (Input.GetKeyDown(scanKey))
        {
            SetScanning(!IsScanning);
        }

        UpdateRingVisual();
    }

    /// <summary>
    /// 由其他腳本設定掃描模式時可呼叫此方法。
    /// </summary>
    public void SetScanning(bool enabled)
    {
        if (enabled)
        {
            if (playerHealth == null) playerHealth = GetComponentInParent<PlayerHealth>(true);
            if (!isActiveAndEnabled || (playerHealth != null && playerHealth.IsDead)) return;
        }
        if (IsScanning == enabled)
        {
            return;
        }

        IsScanning = enabled;
        // 在狀態切換當下關燈，避免 Update 執行順序造成回想期間仍亮燈。
        if (enabled) GetComponent<playerlight>()?.TurnOffLight();

        if (enabled)
        {
            expansionTimer = 0f;
            isContracting = false;
            isRingAnimating = true;
            ringRenderer.enabled = true;
        }
        else
        {
            expansionTimer = 0f;
            isContracting = true;
            isRingAnimating = true;
            ringRenderer.enabled = true;
        }

        SetScanPresentation(enabled);
        LogScanningStatus();
    }

    /// <summary>死亡或停用時立即關閉遮罩、回想顯示及光圈，不播放收縮動畫。</summary>
    public void CloseScanningImmediately()
    {
        bool wasScanning = IsScanning;
        IsScanning = false;
        isRingAnimating = false;
        if (ringRenderer != null) ringRenderer.enabled = false;
        SetScanPresentation(false);
        if (wasScanning) LogScanningStatus();
    }

    private void CreateRingRenderer()
    {
        GameObject ringObject = new GameObject("Scanning Ring");
        ringTransform = ringObject.transform;
        UpdateRingTransform();

        ringRenderer = ringObject.AddComponent<LineRenderer>();
        ringRenderer.useWorldSpace = false;
        ringRenderer.loop = true;
        ringRenderer.alignment = LineAlignment.View;
        ringRenderer.widthMultiplier = ringWidth;
        ringRenderer.numCornerVertices = 2;
        ringRenderer.numCapVertices = 2;
        ringRenderer.enabled = false;

        Shader ringShader = Shader.Find("Sprites/Default");
        if (ringShader != null)
        {
            ringRenderer.material = new Material(ringShader);
        }
    }

    // 光圈僅跟隨玩家位置，固定使用世界座標的零旋轉，不受角色 Rotation 影響。
    private void UpdateRingTransform()
    {
        if (ringTransform == null)
        {
            return;
        }

        ringTransform.position = transform.position + Vector3.up * ringHeight;
        ringTransform.rotation = Quaternion.identity;
    }

    private void OnDestroy()
    {
        foreach (Material material in interactionRenderers.Values) Destroy(material);
        if (scanOverlayMaterial != null) Destroy(scanOverlayMaterial);
        if (scanOccluderMaterial != null) Destroy(scanOccluderMaterial);
        if (interactionMask != null) { interactionMask.Release(); Destroy(interactionMask); }
        if (ringTransform != null)
        {
            Destroy(ringTransform.gameObject);
        }

        if (scanMaskObject != null)
        {
            Destroy(scanMaskObject);
        }
    }

    private void UpdateRingVisual()
    {
        if (!isRingAnimating)
        {
            return;
        }

        expansionTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(expansionTimer / expansionDuration);
        float radius = isContracting
            ? Mathf.Lerp(scanRadius, 0f, progress)
            : Mathf.Lerp(0f, scanRadius, progress);
        float alpha = Mathf.Lerp(ringColor.a, 0f, progress);

        DrawRing(radius, new Color(ringColor.r, ringColor.g, ringColor.b, alpha));

        if (progress >= 1f)
        {
            isRingAnimating = false;
            ringRenderer.enabled = false;
        }
    }

    private void CreateScanMask()
    {
        scanMaskObject = new GameObject("Scanning Dark Mask", typeof(RectTransform), typeof(Canvas), typeof(Image));
        Canvas canvas = scanMaskObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = maskSortingOrder;

        RectTransform rectTransform = scanMaskObject.GetComponent<RectTransform>();
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = Vector2.zero;
        rectTransform.offsetMax = Vector2.zero;

        Image image = scanMaskObject.GetComponent<Image>();
        image.color = scanMaskColor;
        image.raycastTarget = false;
        silhouetteShader = Resources.Load<Shader>("ScanInteractionSilhouette");
        Shader occluderShader = Resources.Load<Shader>("ScanInteractionDepth");
        if (occluderShader != null) scanOccluderMaterial = new Material(occluderShader);
        Shader overlayShader = Resources.Load<Shader>("ScanInteractionOverlay");
        if (silhouetteShader != null && overlayShader != null)
        {
            scanOverlayMaterial = new Material(overlayShader);
            scanOverlayMaterial.SetTexture("_InteractionMask", Texture2D.blackTexture);
            image.material = scanOverlayMaterial;
        }
    }

    private void SetScanPresentation(bool visible)
    {
        nextInteractionRefresh = 0f;
        if (scanMaskObject != null)
        {
            scanMaskObject.SetActive(visible);
        }

        RefreshScanRevealObjects();
        if (itemPickupSystem == null) itemPickupSystem = GetComponent<ItemPickupSystem>();
        foreach (GameObject scanRevealObject in scanRevealObjects)
        {
            if (scanRevealObject != null)
            {
                bool inInventory = itemPickupSystem != null && itemPickupSystem.IsItemInInventory(scanRevealObject);
                bool canReveal = !inInventory && !EchoPickupState.ShouldHideFromScan(scanRevealObject);
                scanRevealObject.SetActive(visible && canReveal);
            }
        }
    }

    private void RefreshScanRevealObjects()
    {
        scanRevealObjects.Clear();
        if (scanRevealTags == null)
        {
            return;
        }

        foreach (string tag in scanRevealTags)
        {
            if (string.IsNullOrWhiteSpace(tag) || !IsTagDefined(tag))
            {
                continue;
            }

            // 可搜尋到場景中已隱藏的物件，讓退出掃描後仍可在下次掃描時重新顯示。
            foreach (GameObject candidate in Resources.FindObjectsOfTypeAll<GameObject>())
            {
                if (candidate.scene.IsValid() && candidate.CompareTag(tag))
                {
                    scanRevealObjects.Add(candidate);
                }
            }
        }
    }

    private bool IsTagDefined(string tag)
    {
        try
        {
            GameObject.FindGameObjectsWithTag(tag);
            return true;
        }
        catch (UnityException)
        {
            Debug.LogWarning($"【掃描系統】找不到 Tag：{tag}。請先在 Unity 的 Tags 新增它。", this);
            return false;
        }
    }

    private void DrawRing(float radius, Color color)
    {
        int pointCount = ringSegments + 1;
        ringRenderer.positionCount = pointCount;
        ringRenderer.startColor = color;
        ringRenderer.endColor = color;

        for (int i = 0; i < pointCount; i++)
        {
            float angle = i * Mathf.PI * 2f / ringSegments;
            Vector3 localPosition = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            localPosition.y = GetSurfaceHeight(localPosition);
            ringRenderer.SetPosition(i, localPosition);
        }
    }

    // 以每個圓環取樣點向下偵測，令光圈可沿地形和有高度物件的頂部輪廓前進。
    private float GetSurfaceHeight(Vector3 localPosition)
    {
        Vector3 worldPosition = ringTransform.TransformPoint(localPosition);
        Vector3 rayOrigin = worldPosition + Vector3.up * surfaceRayStartHeight;
        int hitCount = Physics.RaycastNonAlloc(
            rayOrigin,
            Vector3.down,
            surfaceHits,
            surfaceRayDistance,
            surfaceLayers,
            triggerInteraction);

        RaycastHit closestHit = default;
        bool hasSurfaceHit = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = surfaceHits[i].collider;
            if (hitCollider == null || hitCollider.transform.root == transform.root)
            {
                continue;
            }

            if (!hasSurfaceHit || surfaceHits[i].distance < closestHit.distance)
            {
                closestHit = surfaceHits[i];
                hasSurfaceHit = true;
            }
        }

        return hasSurfaceHit ? closestHit.point.y - ringTransform.position.y : 0f;
    }

    private void LogScanningStatus()
    {
        Debug.Log($"【掃描系統】目前模式：{(IsScanning ? "掃描模式" : "非掃描模式")}", this);
    }
}
