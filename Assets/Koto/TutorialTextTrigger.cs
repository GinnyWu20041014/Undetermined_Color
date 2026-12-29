using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>玩家進入觸發區後顯示一次教學。依 Pages 索引記錄已顯示的頁面。</summary>
[DisallowMultipleComponent]
public sealed class TutorialTextTrigger : MonoBehaviour
{
    [SerializeField, TextArea(2, 6)] private string[] pages;
    [SerializeField, InspectorName("觸發點清單")] private List<Transform> triggerPoints = new List<Transform>();
    [SerializeField, HideInInspector] private Transform triggerPoint;
    [SerializeField, Min(0.1f)] private float triggerRadius = 2f;
    [SerializeField] private GameObject tutorialPanel;
    [SerializeField] private TMP_Text tutorialText;
    [SerializeField] private TMP_FontAsset font;

    private static TutorialTextTrigger owner;
    public static bool IsShowing => owner != null;
    private readonly List<Behaviour> suspended = new List<Behaviour>();
    private bool pending;
    private bool showing;
    private int page;
    private int openedFrame;
    private float previousScale;
    private GameObject generatedPanel;
    private CanvasGroup panelGroup;
    private PlayerMovement player;
    private readonly Dictionary<Renderer, bool> rendererStates = new Dictionary<Renderer, bool>();


    private string PageKey(int index)
    {
        // 以文字內容識別頁面，跨場景共用紀錄。
        string text = (pages[index] ?? string.Empty).Trim().Replace("\r\n", "\n");
        using (var hash = System.Security.Cryptography.SHA256.Create())
        {
            string digest = System.Convert.ToBase64String(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text)));
            return "Koto.Tutorial.Content." + PlayerPrefs.GetString("Koto.Tutorial.Run", "initial") + "." + digest;
        }
    }

    private bool IsAtTriggerPoint()
    {
        if (player == null) return false;
        float radius = Mathf.Max(0.1f, triggerRadius);
        if (triggerPoints != null)
        {
            foreach (Transform point in triggerPoints)
                if (point != null && IsNear(point.position, radius)) return true;
        }
        return triggerPoint != null && IsNear(triggerPoint.position, radius);
    }

    private bool IsNear(Vector3 point, float radius)
    {
        Vector3 offset = player.transform.position - point;
        offset.y = 0f;
        return offset.sqrMagnitude <= radius * radius;
    }

    private void OnValidate()
    {
        if (triggerPoints == null) triggerPoints = new List<Transform>();
        if (triggerPoint != null && !triggerPoints.Contains(triggerPoint))
            triggerPoints.Add(triggerPoint);
        if (triggerPoint != null) triggerPoint = null;
    }
    private int NextUnseenPage(int start)
    {
        if (pages == null) return -1;
        for (int i = start; i < pages.Length; i++)
            if (!string.IsNullOrWhiteSpace(pages[i]) && PlayerPrefs.GetInt(PageKey(i), 0) == 0)
                return i;
        return -1;
    }

    private void ShowPage(int index)
    {
        page = index;
        tutorialText.text = pages[index];
        PlayerPrefs.SetInt(PageKey(index), 1);
        PlayerPrefs.Save();
    }
    public static void StartNewGame()
    {
        PlayerPrefs.SetString("Koto.Tutorial.Run", System.Guid.NewGuid().ToString("N"));
        PlayerPrefs.Save();
    }

    private void Awake()
    {
        if (tutorialPanel == null) tutorialPanel = gameObject;
        if (tutorialPanel == gameObject)
        {
            panelGroup = GetComponent<CanvasGroup>();
            if (panelGroup == null) panelGroup = gameObject.AddComponent<CanvasGroup>();
            if (tutorialText == null) tutorialText = GetComponentInChildren<TMP_Text>(true);
        }
        // 獨立於 Canvas 的場景 Panel 需要 Overlay Canvas。
        if (tutorialPanel.GetComponentInParent<Canvas>(true) == null)
        {
            Canvas canvas = tutorialPanel.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            if (tutorialPanel.GetComponent<CanvasScaler>() == null) tutorialPanel.AddComponent<CanvasScaler>();
            if (tutorialPanel.GetComponent<GraphicRaycaster>() == null) tutorialPanel.AddComponent<GraphicRaycaster>();
        }
        SetPanelVisible(false);
    }

    private void SetPanelVisible(bool visible)
    {
        if (panelGroup != null)
        {
            panelGroup.alpha = visible ? 1f : 0f;
            panelGroup.interactable = visible;
            panelGroup.blocksRaycasts = visible;
        }
        else if (tutorialPanel != null) tutorialPanel.SetActive(visible);
    }

    private void LateUpdate()
    {
        if (showing)
        {
            if (Time.frameCount == openedFrame) return;
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0))
            {
                int next = NextUnseenPage(page + 1);
                if (next < 0) Close();
                else ShowPage(next);
            }
            return;
        }

        // 等待場景定位及故事暫停流程完成，再判斷初始位置。
        if (SceneEntryProtection.IsLoading(gameObject.scene)) return;
        if (NextUnseenPage(0) < 0) return;
        if (!pending)
        {
            if (player == null) player = FindFirstObjectByType<PlayerMovement>();
            if (player == null) return;

            if (IsAtTriggerPoint()) pending = true;
        }
        if (!pending || owner != null || pages == null || pages.Length == 0) return;

        if (ConversationPause.IsPaused || StoryTextTrigger.IsShowing || Time.timeScale == 0f) return;
        foreach (ConversationController conversation in FindObjectsOfType<ConversationController>())
            if (conversation.isActiveAndEnabled) return;
        Open();
    }

    private void Open()
    {
        if (tutorialPanel == null) CreatePanel();
        if (tutorialText == null)
        {
            Debug.LogWarning("教學 Panel 尚未指定文字元件。", this);
            pending = false;
            return;
        }

        owner = this;
        showing = true;
        pending = false;

        openedFrame = Time.frameCount;
        previousScale = Time.timeScale;
        Time.timeScale = 0f;

        // 與故事對話一致，鎖住玩家與敵人的腳本、Animator 和 NavMeshAgent。
        SuspendActors("Player");
        SuspendActors("Enemy");
        ShowPage(NextUnseenPage(0));
        SetPanelVisible(true);
    }

    private void SuspendActors(string tag)
    {
        foreach (GameObject actor in GameObject.FindGameObjectsWithTag(tag))
        {
            foreach (Behaviour behaviour in actor.GetComponentsInChildren<Behaviour>(true))
            {
                if (behaviour == null || !behaviour.enabled || behaviour == this ||
                    behaviour is ConversationPause || behaviour is ConversationController ||
                    behaviour is ConversationTypewriter || behaviour is UnityEngine.EventSystems.UIBehaviour ||
                    suspended.Contains(behaviour))
                    continue;
                if (!(behaviour is MonoBehaviour || behaviour is Animator ||
                      behaviour is UnityEngine.AI.NavMeshAgent))
                    continue;
                suspended.Add(behaviour);
                behaviour.enabled = false;
            }
        }
    }

    private void CreatePanel()
    {
        generatedPanel = new GameObject("Tutorial Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = generatedPanel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        generatedPanel.GetComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(generatedPanel.transform, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.15f, 0.25f);
        rect.anchorMax = new Vector2(0.85f, 0.75f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        panel.GetComponent<Image>().color = new Color(0.08f, 0.08f, 0.1f, 0.95f);
        GameObject label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(panel.transform, false);
        tutorialText = label.GetComponent<TextMeshProUGUI>();
        if (font != null) tutorialText.font = font;
        tutorialText.fontSize = 28;
        tutorialText.color = Color.white;
        tutorialText.alignment = TextAlignmentOptions.Center;
        RectTransform textRect = tutorialText.rectTransform;
        textRect.anchorMin = new Vector2(0.06f, 0.08f);
        textRect.anchorMax = new Vector2(0.94f, 0.92f);
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        tutorialPanel = generatedPanel;
        tutorialPanel.SetActive(false);
    }

    private void Close()
    {
        if (!showing) return;
        showing = false;
        owner = null;
        SetPanelVisible(false);
        Time.timeScale = previousScale;
        foreach (var entry in rendererStates)
            if (entry.Key != null) entry.Key.enabled = entry.Value;
        rendererStates.Clear();
        foreach (Behaviour behaviour in suspended)
            if (behaviour != null) behaviour.enabled = true;
        suspended.Clear();
    }

    private void OnDisable()
    {
        if (showing) Close();
    }

    private void OnDestroy()
    {
        Close();
        if (generatedPanel != null) Destroy(generatedPanel);
    }
}















