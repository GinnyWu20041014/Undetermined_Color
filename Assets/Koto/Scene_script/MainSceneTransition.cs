using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class MainSceneTransition : MonoBehaviour
{
    [SerializeField] private string startScene = "Assets/Scenes/dormitory.unity";
    [SerializeField] private string[] additionalScenes = Array.Empty<string>();
    [SerializeField] private float rowSpacing = 12;
    [SerializeField] private float rowHeight = 110;
    [SerializeField] private ScrollRect scrollView;
    [SerializeField] private GameObject loadGamePage;
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button loadButton;
    [SerializeField] private Button deleteLoadButton;
    private bool deleteMode;
    private bool busy;
    private bool coverOnly;

    private void Awake()
    {
        MainStartupFade.Play();
    }

    private void Start()
    {
        var canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;
        if (scrollView == null) scrollView = canvas.GetComponentInChildren<ScrollRect>(true);
        if (loadGamePage == null && scrollView != null)
            loadGamePage = scrollView.transform.parent.gameObject;
        if (newGameButton == null) newGameButton = FindButton(canvas.transform, "New Game");
        if (loadButton == null) loadButton = FindButton(canvas.transform, "Load Save File");
        if (deleteLoadButton == null) deleteLoadButton = FindButton(canvas.transform, "Delete Load");
        if (newGameButton == null || loadButton == null || scrollView == null || loadGamePage == null)
        {
            Debug.LogWarning("請在 Main Scene Transition 的 Inspector 指定兩個按鈕、Load Game Page 與 Scroll View。", this);
            return;
        }
        newGameButton.onClick.AddListener(NewGame);
        loadButton.onClick.AddListener(OpenLoadPage);
        if (deleteLoadButton != null) deleteLoadButton.onClick.AddListener(OpenDeletePage);
        ConfigureScroll();
        loadGamePage.SetActive(false);
        StretchPage();
        coverOnly = GameSaveService.Files().Length == 0;
        newGameButton.gameObject.SetActive(!coverOnly);
        loadButton.gameObject.SetActive(!coverOnly);
        if (deleteLoadButton != null) deleteLoadButton.gameObject.SetActive(!coverOnly);
    }

    private void StretchPage()
    {
        var rect = loadGamePage.GetComponent<RectTransform>();
        if (rect == null) return;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static Button FindButton(Transform root, string name)
    {
        foreach (var button in root.GetComponentsInChildren<Button>(true))
            if (string.Equals(button.name.Replace(" ", "").ToLowerInvariant(),
                name.Replace(" ", "").ToLowerInvariant(), StringComparison.Ordinal)) return button;
        return null;
    }

    private void ConfigureScroll()
    {
        scrollView.horizontal = false;
        scrollView.vertical = true;
        if (scrollView.content == null)
        {
            Debug.LogWarning("請指定 Scroll View 的 Content。", this);
            return;
        }
        var content = scrollView.content;
        var layout = content.GetComponent<VerticalLayoutGroup>();
        if (layout == null) layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = rowSpacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scrollView.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
    }

    private void Update()
    {
        if (MainStartupFade.IsPlaying) return;
#if ENABLE_INPUT_SYSTEM
        var keyboard = Keyboard.current;
        bool click = (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
            (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);
        bool escape = keyboard != null && keyboard.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        bool click = Input.GetMouseButtonDown(0);
        bool escape = Input.GetKeyDown(KeyCode.Escape);
#else
        bool click = false, escape = false;
#endif
        if (coverOnly && click && !busy) NewGame();
        if (escape && loadGamePage != null && loadGamePage.activeSelf)
        {
            loadGamePage.SetActive(false);
            deleteMode = false;
            RefreshMenu();
        }
        
    }

    private void NewGame()
    {
        if (busy || !Application.CanStreamedLevelBeLoaded(startScene)) return;
        busy = MainGameLoading.Begin(startScene, additionalScenes);
    }
    private void RefreshMenu()
    {
        coverOnly = GameSaveService.Files().Length == 0;
        newGameButton.gameObject.SetActive(!coverOnly);
        loadButton.gameObject.SetActive(!coverOnly);
        if (deleteLoadButton != null) deleteLoadButton.gameObject.SetActive(!coverOnly);
    }

    private void OpenLoadPage() { deleteMode = false; OpenPage(); }
    private void OpenDeletePage() { deleteMode = true; OpenPage(); }

    private void OpenPage()
    {
        loadGamePage.SetActive(true);
        var content = scrollView.content;
        if (content == null) return;
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var child = content.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        foreach (string file in GameSaveService.Files())
        {
            var row = new GameObject("Save entry", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            row.transform.SetParent(content, false);
            row.GetComponent<LayoutElement>().preferredHeight = rowHeight;
            row.GetComponent<Image>().color = new Color(0.09f, 0.13f, 0.17f, 0.94f);
            var button = row.GetComponent<Button>();
            button.onClick.AddListener(() =>
            {
                if (busy) return;
                if (deleteMode)
                {
                    try { GameSaveService.Delete(file); OpenPage(); }
                    catch (Exception e) { Debug.LogWarning(e.Message); }
                    return;
                }
                try { if (GameSaveService.Load(file)) busy = true; }
                catch (Exception e) { Debug.LogWarning(e.Message); }
            });
            string png = Path.ChangeExtension(file, ".png");
            if (File.Exists(png))
            {
                var texture = new Texture2D(2, 2);
                if (texture.LoadImage(File.ReadAllBytes(png)))
                {
                    var picture = new GameObject("Screenshot", typeof(RectTransform), typeof(RawImage));
                    picture.transform.SetParent(row.transform, false);
                    var rect = picture.GetComponent<RectTransform>();
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = new Vector2(0.24f, 1);
                    rect.offsetMin = new Vector2(4, 4);
                    rect.offsetMax = new Vector2(-4, -4);
                    picture.GetComponent<RawImage>().texture = texture;
                    picture.AddComponent<SaveThumbnailLifetime>().texture = texture;
                }
                else Destroy(texture);
            }
            var label = new GameObject("Date", typeof(RectTransform), typeof(Text));
            label.transform.SetParent(row.transform, false);
            var labelRect = label.GetComponent<RectTransform>();
            labelRect.anchorMin = new Vector2(0.26f, 0);
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var text = label.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 22;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = File.GetLastWriteTime(file).ToString("yyyy/MM/dd  HH:mm:ss");
        }
        scrollView.verticalNormalizedPosition = 1;
    }
}




