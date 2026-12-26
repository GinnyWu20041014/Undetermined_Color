using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>場景出口共用的淡出、載入與淡入流程。</summary>
public sealed class SceneFadeTransition : MonoBehaviour
{
    private static SceneFadeTransition instance;
    private CanvasGroup curtain;

    public static void Load(string scenePath)
    {
        if (instance != null) return;
        var root = new GameObject("Scene Fade Transition", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(SceneFadeTransition));
        DontDestroyOnLoad(root);
        instance = root.GetComponent<SceneFadeTransition>();
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var panel = new GameObject("Blackout", typeof(RectTransform), typeof(Image));
        var rect = panel.GetComponent<RectTransform>();
        rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = Color.black;
        instance.curtain = root.GetComponent<CanvasGroup>();
        instance.curtain.alpha = 0;
        instance.StartCoroutine(instance.Run(scenePath));
    }

    private IEnumerator Run(string scenePath)
    {
        yield return Fade(0, 1);
        yield return null;
        SceneEntryProtection.Begin(scenePath);
        var operation = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Single);
        if (operation != null)
            while (!operation.isDone) yield return null;
        yield return Fade(1, 0);
        SceneEntryProtection.Complete();
        Destroy(gameObject);
    }

    private IEnumerator Fade(float from, float to)
    {
        const float duration = 0.6f;
        for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            curtain.alpha = Mathf.Lerp(from, to, elapsed / duration);
            yield return null;
        }
        curtain.alpha = to;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
