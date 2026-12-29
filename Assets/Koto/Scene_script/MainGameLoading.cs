using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainGameLoading : MonoBehaviour
{
    private CanvasGroup curtain;
    private Text progressText;
    private Image fill;

    public static bool Begin(string startScene, string[] additionalScenes)
    {
        var requested = new List<string> { startScene };
        if (additionalScenes != null)
            foreach (string scene in additionalScenes)
                if (!string.IsNullOrWhiteSpace(scene)) requested.Add(scene);
        var scenes = new List<string>();
        foreach (string scene in requested)
        {
            string path = ResolveBuildScene(scene);
            if (path == null)
            {
                Debug.LogError("無法載入場景，請確認 Build Profiles Scene List：" + scene);
                return false;
            }
            if (!scenes.Contains(path)) scenes.Add(path);
        }

        var root = new GameObject("Main Game Loading", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(CanvasScaler));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var loader = root.AddComponent<MainGameLoading>();
        loader.StartCoroutine(loader.Run(scenes));
        return true;
    }

    private static string ResolveBuildScene(string scene)
    {
        if (string.IsNullOrWhiteSpace(scene)) return null;
        string key = scene.Trim().Replace('\\', '/');
        string match = null;
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            if (string.Equals(path, key, System.StringComparison.OrdinalIgnoreCase)) return path;
            string name = Path.GetFileNameWithoutExtension(path);
            if (!string.Equals(name, key, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (match != null) return null;
            match = path;
        }
        return match;
    }

    private IEnumerator Run(List<string> scenes)
    {
        curtain = GetComponent<CanvasGroup>();
        curtain.alpha = 0;
        var black = new GameObject("Blackout", typeof(RectTransform), typeof(Image));
        black.transform.SetParent(transform, false);
        var rect = black.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        black.GetComponent<Image>().color = Color.black;

        var label = new GameObject("Loading", typeof(RectTransform), typeof(Text));
        label.transform.SetParent(rect, false);
        var lr = label.GetComponent<RectTransform>();
        lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(1, 0);
        lr.sizeDelta = new Vector2(320, 45);
        lr.anchoredPosition = new Vector2(-45, 43);
        progressText = label.GetComponent<Text>();
        progressText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        progressText.fontSize = 28;
        progressText.color = Color.white;
        progressText.alignment = TextAnchor.MiddleRight;

        var bar = new GameObject("Progress", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(rect, false);
        var br = bar.GetComponent<RectTransform>();
        br.anchorMin = br.anchorMax = br.pivot = new Vector2(1, 0);
        br.sizeDelta = new Vector2(260, 5);
        br.anchoredPosition = new Vector2(-45, 34);
        fill = bar.GetComponent<Image>();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        label.SetActive(false);
        bar.SetActive(false);
        SetProgress(0);
        yield return Fade(0, 1);
        label.SetActive(true);
        bar.SetActive(true);
        // 載入資訊在開始淡出時先隱藏。
        yield return null;
        GameSaveService.NewGame();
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
            if (i > 0)
            {
                var extra = SceneManager.GetSceneByPath(scenes[i]);
                if (extra.IsValid() && extra.isLoaded)
                    foreach (var root in extra.GetRootGameObjects()) root.SetActive(false);
            }
        }
        label.SetActive(false);
        bar.SetActive(false);
        yield return Fade(1, 0);
        SceneEntryProtection.Complete();
        Destroy(gameObject);
    }

    private void SetProgress(float value)
    {
        fill.fillAmount = value;
        progressText.text = "Loading " + Mathf.RoundToInt(value * 100) + "%";
    }

    private IEnumerator Fade(float from, float to)
    {
        const float duration = 0.6f;
        for (float t = 0; t < duration; t += Time.unscaledDeltaTime)
        {
            curtain.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        curtain.alpha = to;
    }
}

