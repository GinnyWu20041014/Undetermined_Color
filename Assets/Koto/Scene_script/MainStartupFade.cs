using UnityEngine;
using UnityEngine.UI;

public sealed class MainStartupFade : MonoBehaviour
{
    public static bool IsPlaying { get; private set; }
    private const float Duration = 3f;
    private const float BlackHold = 0.35f;
    private CanvasGroup curtain;
    private float elapsed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        IsPlaying = false;
    }

    public static void Play()
    {
        if (IsPlaying) return;

        var root = new GameObject("Main Startup Fade", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32750;
        var fade = root.AddComponent<MainStartupFade>();
        fade.curtain = root.GetComponent<CanvasGroup>();
        fade.curtain.alpha = 1;
        var panel = new GameObject("Black", typeof(RectTransform), typeof(Image));
        var rect = panel.GetComponent<RectTransform>();
        rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = Color.black;
        IsPlaying = true;
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01((elapsed - BlackHold) / Duration);
        curtain.alpha = 1 - Mathf.SmoothStep(0, 1, t);
        if (t < 1) return;
        IsPlaying = false;
        Destroy(gameObject);
    }

    private void OnDestroy() { IsPlaying = false; }
}
