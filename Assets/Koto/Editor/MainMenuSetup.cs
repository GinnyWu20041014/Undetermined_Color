#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class MainMenuSetup
{
    static MainMenuSetup()
    {
        EditorApplication.delayCall += ConfigureIfNeeded;
        EditorSceneManager.sceneOpened += (scene, mode) => EditorApplication.delayCall += ConfigureIfNeeded;
    }

    private static void ConfigureIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != "Assets/Scenes/Main.unity") return;
        var controller = Object.FindFirstObjectByType<MainSceneTransition>();
        if (controller == null) return;
        var serialized = new SerializedObject(controller);
        if (serialized.FindProperty("scrollView").objectReferenceValue == null || serialized.FindProperty("newGameButton").objectReferenceValue == null || serialized.FindProperty("loadButton").objectReferenceValue == null)
            Configure();
    }

    [MenuItem("Tools/Main Menu/Configure Main Scene")]
    public static void Configure()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != "Assets/Scenes/Main.unity")
            scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var controller = Object.FindFirstObjectByType<MainSceneTransition>();
        if (controller == null) { Debug.LogError("Main Scene Transition not found"); return; }
        var canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null) return;
        var newButton = FindButton(canvas.transform, "New Game") ?? MakeButton(canvas.transform, "New Game", -70);
        var loadButton = FindButton(canvas.transform, "Load Save File") ?? MakeButton(canvas.transform, "Load Save File", -140);
        var scroll = canvas.GetComponentInChildren<ScrollRect>(true);
        GameObject page;
        if (scroll == null)
        {
            page = new GameObject("Load Game Page", typeof(RectTransform), typeof(Image));
            page.transform.SetParent(canvas.transform, false);
            var pageRect = page.GetComponent<RectTransform>();
            pageRect.anchorMin = new Vector2(.15f,.12f);
            pageRect.anchorMax = new Vector2(.85f,.88f);
            pageRect.offsetMin = pageRect.offsetMax = Vector2.zero;
            page.GetComponent<Image>().color = new Color(.04f,.07f,.1f,.98f);
            var root = new GameObject("Scroll View", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            root.transform.SetParent(page.transform, false);
            var rr = root.GetComponent<RectTransform>();
            rr.anchorMin = Vector2.zero; rr.anchorMax = Vector2.one;
            rr.offsetMin = new Vector2(20,20); rr.offsetMax = new Vector2(-20,-20);
            root.GetComponent<Image>().color = new Color(0,0,0,.2f);
            scroll = root.GetComponent<ScrollRect>();
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(root.transform,false);
            var vr = viewport.GetComponent<RectTransform>();
            vr.anchorMin = Vector2.zero; vr.anchorMax = Vector2.one;
            vr.offsetMin = Vector2.zero; vr.offsetMax = new Vector2(-18,0);
            viewport.GetComponent<Mask>().showMaskGraphic = false;
            var content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform,false);
            var cr = content.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0,1); cr.anchorMax = Vector2.one;
            cr.pivot = new Vector2(.5f,1); cr.sizeDelta = Vector2.zero;
            var bar = new GameObject("Scrollbar Vertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            bar.transform.SetParent(root.transform,false);
            var br = bar.GetComponent<RectTransform>();
            br.anchorMin = new Vector2(1,0); br.anchorMax = Vector2.one;
            br.pivot = Vector2.one; br.sizeDelta = new Vector2(14,0);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(bar.transform,false);
            var hr = handle.GetComponent<RectTransform>();
            hr.anchorMin = Vector2.zero; hr.anchorMax = Vector2.one; hr.sizeDelta = Vector2.zero;
            var sb = bar.GetComponent<Scrollbar>();
            sb.handleRect = hr; sb.targetGraphic = handle.GetComponent<Image>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            scroll.viewport = vr; scroll.content = cr; scroll.verticalScrollbar = sb;
        }
        else
        {
            page = scroll.transform.parent.gameObject;
            if (page == canvas.gameObject) { Debug.LogError("Scroll View must be inside Load Game Page"); return; }
        }
        var serialized = new SerializedObject(controller);
        serialized.FindProperty("newGameButton").objectReferenceValue = newButton;
        serialized.FindProperty("loadButton").objectReferenceValue = loadButton;
        serialized.FindProperty("scrollView").objectReferenceValue = scroll;
        serialized.FindProperty("loadGamePage").objectReferenceValue = page;
        serialized.ApplyModifiedProperties();
        page.SetActive(false);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static Button FindButton(Transform root, string name)
    {
        foreach (var b in root.GetComponentsInChildren<Button>(true))
            if (b.name.Replace(" ", "").ToLowerInvariant() == name.Replace(" ", "").ToLowerInvariant()) return b;
        return null;
    }

    private static Button MakeButton(Transform parent, string name, float y)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent,false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
        rect.sizeDelta = new Vector2(260,55); rect.anchoredPosition = new Vector2(0,y);
        var label = new GameObject("Label", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(go.transform,false);
        var lr = label.GetComponent<RectTransform>();
        lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.sizeDelta = Vector2.zero;
        var text = label.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = name; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.raycastTarget = false;
        return go.GetComponent<Button>();
    }
}
#endif



