using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>啟示頁點擊後淡出，在黑屏中載入場景，再淡入遊戲。</summary>
[DisallowMultipleComponent]
public sealed class MainSceneTransition : MonoBehaviour
{
    [Header("啟示頁")]
    [SerializeField] private Sprite splashImage;
    [SerializeField] private string title = "Undetermined color";
    [SerializeField] private string prompt = "Click to continue";
    [Header("地圖載入")]
    [SerializeField] private string startScene = "Assets/Scenes/dormitory.unity";
    [Tooltip("需要同時保留在記憶體中的額外場景，依序以 Additive 載入。")]
    [SerializeField] private string[] additionalScenes = new string[0];
    [Min(0.01f)] [SerializeField] private float fadeDuration = 0.6f;

    private CanvasGroup splash;
    private CanvasGroup curtain;
    private Text progressText;
    private Image progressFill;
    private bool transitioning;
    private bool ready;

    private void Start()
    {
        // 優先顯示 Main 場景中已設計的 Canvas。
        Canvas authoredCanvas = null;
        foreach (Canvas candidate in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (candidate.gameObject.scene == gameObject.scene && candidate.isRootCanvas)
            { authoredCanvas = candidate; break; }
        DontDestroyOnLoad(gameObject);
        var canvasObject = new GameObject("Transition Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(canvasObject);
        // 讓載入協程也能跨越 Single 場景切換。
        canvasObject.transform.SetParent(null);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        if (authoredCanvas != null)
        {
            splash = authoredCanvas.GetComponent<CanvasGroup>();
            if (splash == null) splash = authoredCanvas.gameObject.AddComponent<CanvasGroup>();
        }
        else
        {
            var page = Panel(canvasObject.transform, "Splash", new Color(0.025f, 0.03f, 0.045f, 1));
            splash = page.gameObject.AddComponent<CanvasGroup>();
            if (splashImage != null)
            {
                var image = Panel(page, "Artwork", Color.white).GetComponent<Image>();
                image.sprite = splashImage;
                image.preserveAspect = true;
            }
            Label(page, "Title", title, 64, new Vector2(0.5f, 0.58f), new Vector2(1200, 130), TextAnchor.MiddleCenter);
            Label(page, "Prompt", prompt, 30, new Vector2(0.5f, 0.32f), new Vector2(800, 70), TextAnchor.MiddleCenter);
        }
        var black = Panel(canvasObject.transform, "Blackout", Color.black);
        curtain = black.gameObject.AddComponent<CanvasGroup>();
        curtain.alpha = 0;
        progressText = Label(black, "Loading", "Loading 0%", 28, new Vector2(1, 0), new Vector2(320, 50), TextAnchor.MiddleRight);
        var textRect = progressText.rectTransform;
        textRect.pivot = new Vector2(1, 0);
        textRect.anchoredPosition = new Vector2(-45, 43);
        var bar = new GameObject("Progress bar", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        bar.SetParent(black, false);
        bar.anchorMin = bar.anchorMax = Vector2.zero;
        bar.anchorMin = bar.anchorMax = new Vector2(1, 0);
        bar.pivot = new Vector2(1, 0);
        bar.sizeDelta = new Vector2(260, 5);
        bar.anchoredPosition = new Vector2(-45, 34);
        progressFill = bar.GetComponent<Image>();
        progressFill.type = Image.Type.Filled;
        progressFill.fillMethod = Image.FillMethod.Horizontal;
        progressFill.fillAmount = 0;
        progressText.gameObject.SetActive(false);
        progressFill.gameObject.SetActive(false);
        // 將執行中的元件移至常駐 Canvas，原場景卸載後仍可完成轉場。
        transform.SetParent(canvasObject.transform, true);
        curtain.alpha = 1;
        StartCoroutine(ShowSplash());
    }

    private IEnumerator ShowSplash()
    {
        yield return Fade(1, 0);
        ready = true;
    }

    private void Update()
    {
        if (!ready || transitioning || curtain == null) return;
        bool pressed = false;
#if ENABLE_INPUT_SYSTEM
        pressed = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        pressed = Input.GetMouseButtonDown(0);
#endif
        if (!pressed) return;
        transitioning = true;
        StartCoroutine(Transition());
    }

    private IEnumerator Transition()
    {
        var scenes = new List<string> { ResolveScenePath(startScene) };
        if (additionalScenes != null)
            foreach (string scene in additionalScenes)
            {
                if (string.IsNullOrWhiteSpace(scene)) continue;
                string path = ResolveScenePath(scene);
                if (!scenes.Contains(path)) scenes.Add(path);
            }
        foreach (string scene in scenes)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene))
            {
                Debug.LogError($"無法載入場景 {scene}，請加入 Build Profiles 的 Scene List。");
                transitioning = false;
                yield break;
            }
        }
        yield return Fade(0, 1);
        splash.gameObject.SetActive(false);
        progressText.gameObject.SetActive(true);
        progressFill.gameObject.SetActive(true);
        yield return null;
        EnemyProximityEncounter.ResetForNewGame();
        SceneEntryProtection.Begin(scenes[0]);
        for (int i = 0; i < scenes.Count; i++)
        {
            var operation = SceneManager.LoadSceneAsync(scenes[i], i == 0 ? LoadSceneMode.Single : LoadSceneMode.Additive);
            while (!operation.isDone)
            {
                SetProgress((i + Mathf.Clamp01(operation.progress / 0.9f)) / scenes.Count);
                yield return null;
            }
            SetProgress((i + 1f) / scenes.Count);
            if (i == 0) SceneManager.SetActiveScene(SceneManager.GetSceneByPath(scenes[i]));
            else
            {
                // 額外地圖保留於記憶體，避免其鏡頭和物件覆蓋起始地圖。
                Scene extra = SceneManager.GetSceneByPath(scenes[i]);
                if (extra.IsValid() && extra.isLoaded)
                    foreach (GameObject root in extra.GetRootGameObjects()) root.SetActive(false);
            }
        }
        progressText.gameObject.SetActive(false);
        progressFill.gameObject.SetActive(false);
        yield return Fade(1, 0);
        SceneEntryProtection.Complete();
        Destroy(curtain.transform.root.gameObject);
    }

    private static string ResolveScenePath(string scene)
    {
        if (string.IsNullOrWhiteSpace(scene)) return string.Empty;
        string name = System.IO.Path.GetFileNameWithoutExtension(scene.Replace('\\', '/'));
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (string.Equals(path, scene, System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(System.IO.Path.GetFileNameWithoutExtension(path), name, System.StringComparison.OrdinalIgnoreCase))
                return path;
        }
        return scene;
    }

    private void SetProgress(float value)
    {
        progressFill.fillAmount = value;
        progressText.text = $"Loading {Mathf.RoundToInt(value * 100)}%";
    }

    private IEnumerator Fade(float from, float to)
    {
        for (float elapsed = 0; elapsed < fadeDuration; elapsed += Time.unscaledDeltaTime)
        {
            curtain.alpha = Mathf.Lerp(from, to, elapsed / fadeDuration);
            yield return null;
        }
        curtain.alpha = to;
    }

    private static RectTransform Panel(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = color;
        return rect;
    }

    private static Text Label(Transform parent, string name, string content, int size, Vector2 anchor, Vector2 dimensions, TextAnchor alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        var rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.sizeDelta = dimensions;
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = size;
        text.color = Color.white;
        text.alignment = alignment;
        text.text = content;
        return text;
    }
}
