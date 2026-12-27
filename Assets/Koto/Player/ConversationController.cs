using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>播放 JSON 對話。啟用此物件即可開始播放。</summary>
[DisallowMultipleComponent]
public sealed class ConversationController : MonoBehaviour
{
    [Serializable]
    private sealed class DialogueLine
    {
        public string Name;
        public string imageId;
        [TextArea] public string text;
    }

    [Serializable]
    private sealed class DialogueFile
    {
        public DialogueLine[] lines;
    }

    [Serializable]
    private sealed class Portrait
    {
        public string id;
        public Sprite sprite;
    }

    [SerializeField, InspectorName("劇情 JSON")] private TextAsset dialogueJson;
    [SerializeField, InspectorName("角色圖片")] private Image portraitImage;
    [SerializeField, InspectorName("角色名稱文字")] private Graphic speakerText;
    [SerializeField, InspectorName("對話內容文字")] private Graphic dialogueText;
    [SerializeField, InspectorName("角色圖片對照")] private Portrait[] portraits;

    private DialogueLine[] lines;
    private int index;
    private int openedFrame;

    private void OnEnable()
    {
        index = 0;
        openedFrame = Time.frameCount;
        EnsureTextFields();
        TextAsset source = dialogueJson != null ? dialogueJson : Resources.Load<TextAsset>("Dialogue/Story");
        if (source == null)
        {
            Debug.LogWarning("找不到劇情 JSON。", this);
            gameObject.SetActive(false);
            return;
        }

        try
        {
            // JsonUtility 欄位名稱不能包含空格。
            string quote = ((char)34).ToString();
            string json = source.text.Replace(quote + "image id" + quote, quote + "imageId" + quote);
            DialogueFile data = JsonUtility.FromJson<DialogueFile>(json);
            lines = data != null ? data.lines : null;
        }
        catch (ArgumentException exception)
        {
            Debug.LogWarning($"劇情 JSON 格式錯誤：{exception.Message}", this);
            lines = null;
        }

        if (lines == null || lines.Length == 0)
        {
            gameObject.SetActive(false);
            return;
        }
        ShowLine();
    }

    private void Update()
    {
        if (Time.frameCount == openedFrame) return;
        if (!Input.GetMouseButtonDown(0) && !Input.GetKeyDown(KeyCode.Space)) return;
        index++;
        if (index >= lines.Length) gameObject.SetActive(false);
        else ShowLine();
    }

    private void ShowLine()
    {
        DialogueLine line = lines[index];
        if (line == null) return;
        SetText(speakerText, line.Name);
        SetText(dialogueText, line.text);
        if (portraitImage == null) return;
        Sprite sprite = FindPortrait(line.imageId);
        portraitImage.sprite = sprite;
        portraitImage.enabled = sprite != null;
        portraitImage.preserveAspect = true;
        portraitImage.color = Color.white;
        if (sprite == null)
            Debug.LogWarning($"找不到圖片 ID「{line.imageId}」。請檢查角色圖片對照或 Resources/Dialogue/Portraits。", this);
    }

    private Sprite FindPortrait(string characterName)
    {
        if (string.IsNullOrWhiteSpace(characterName)) return null;
        string key = characterName.Trim();
        if (portraits != null)
            foreach (Portrait portrait in portraits)
                if (portrait != null && string.Equals(portrait.id?.Trim(), key, StringComparison.OrdinalIgnoreCase)
                    && portrait.sprite != null)
                    return portrait.sprite;
        return Resources.Load<Sprite>("Dialogue/Portraits/" + key);
    }

    private static void SetText(Graphic target, string value)
    {
        if (target is TMP_Text tmp) tmp.text = value ?? string.Empty;
        else if (target is Text text) text.text = value ?? string.Empty;
    }

    private void EnsureTextFields()
    {
        if (speakerText != null && dialogueText != null) return;
        Transform panel = transform.Find("Panel");
        if (panel == null) panel = transform;
        Font font = Font.CreateDynamicFontFromOSFont(
            new[] { "Microsoft JhengHei", "Noto Sans CJK TC", "Arial" }, 24);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (speakerText == null) speakerText = CreateText(panel, "角色名稱", font, 0.72f, 0.96f, 24);
        if (dialogueText == null) dialogueText = CreateText(panel, "對話內容", font, 0.08f, 0.70f, 22);
    }

    private static Text CreateText(Transform parent, string name, Font font, float bottom, float top, int size)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Text));
        obj.transform.SetParent(parent, false);
        Text label = obj.GetComponent<Text>();
        RectTransform rect = label.rectTransform;
        rect.anchorMin = new Vector2(0.2f, bottom);
        rect.anchorMax = new Vector2(0.95f, top);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        label.font = font;
        label.fontSize = size;
        label.color = Color.black;
        label.alignment = TextAnchor.MiddleLeft;
        label.raycastTarget = false;
        return label;
    }
}
