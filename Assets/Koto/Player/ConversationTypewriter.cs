using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Reveal dialogue text after the conversation controller updates it.</summary>
[DisallowMultipleComponent]
public sealed class ConversationTypewriter : MonoBehaviour
{
    [SerializeField, Min(1f)] private float charactersPerSecond = 30f;
    private TMP_Text dialogue;
    private string previousText;
    private float revealed;
    private int characterCount;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Install;
        SceneManager.sceneLoaded += Install;
    }

    private static void Install(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (ConversationController controller in root.GetComponentsInChildren<ConversationController>(true))
            {
                if (controller.GetComponent<ConversationTypewriter>() == null)
                    controller.gameObject.AddComponent<ConversationTypewriter>();
            }
        }
    }

    private void Awake()
    {
        foreach (TMP_Text text in GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.gameObject.name == "Text (TMP) (1)")
            {
                dialogue = text;
                break;
            }
        }
        if (dialogue == null)
            Debug.LogWarning("Typewriter: dialogue TMP text was not found.", this);
    }

    private void OnEnable()
    {
        previousText = null;
    }

    private void LateUpdate()
    {
        if (dialogue == null) return;
        string current = dialogue.text;
        if (current != previousText)
        {
            previousText = current;
            dialogue.maxVisibleCharacters = int.MaxValue;
            dialogue.ForceMeshUpdate();
            characterCount = dialogue.textInfo.characterCount;
            revealed = 0f;
            dialogue.maxVisibleCharacters = 0;
        }

        if (revealed < characterCount)
        {
            revealed = Mathf.Min(characterCount, revealed + Time.unscaledDeltaTime * charactersPerSecond);
            dialogue.maxVisibleCharacters = Mathf.FloorToInt(revealed);
        }
    }

    private void OnDisable()
    {
        if (dialogue != null) dialogue.maxVisibleCharacters = int.MaxValue;
    }
}
