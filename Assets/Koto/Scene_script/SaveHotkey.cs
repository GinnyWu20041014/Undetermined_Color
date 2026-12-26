using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class SaveHotkey : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindFirstObjectByType<SaveHotkey>() != null) return;
        var go = new GameObject("Save Hotkey");
        DontDestroyOnLoad(go);
        go.AddComponent<SaveHotkey>();
    }

    private System.Collections.IEnumerator SaveAtEndOfFrame()
    {
        yield return new WaitForEndOfFrame();
        try { GameSaveService.Save(); }
        catch (System.Exception e) { Debug.LogWarning(e.Message); }
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool pressed = Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        bool pressed = Input.GetKeyDown(KeyCode.F12);
#else
        bool pressed = false;
#endif
        if (pressed) StartCoroutine(SaveAtEndOfFrame());
    }
}


