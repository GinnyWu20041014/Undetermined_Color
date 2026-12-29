using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>在編輯場景中為主鏡頭補上跟隨元件。</summary>
[InitializeOnLoad]
public static class CameraFollowEditor
{
    private static bool queued;

    static CameraFollowEditor()
    {
        EditorApplication.hierarchyChanged += Queue;
        EditorSceneManager.sceneOpened += (scene, mode) => Queue();
        Queue();
    }

    private static void Queue()
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += EnsureFollow;
    }

    private static void EnsureFollow()
    {
        queued = false;
        if (EditorApplication.isPlayingOrWillChangePlaymode ||
            PrefabStageUtility.GetCurrentPrefabStage() != null) return;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene) ||
                SceneSetupController.FindTaggedRoots(scene, "Player").Count == 0) continue;
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                    if (camera.CompareTag("MainCamera") && camera.GetComponent<CameraFollow>() == null)
                        Undo.AddComponent<CameraFollow>(camera.gameObject);
        }
    }
}
