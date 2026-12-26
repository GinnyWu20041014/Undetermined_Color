using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>清除舊版強制 Main 的設定，讓 Play 使用目前開啟的場景。</summary>
[InitializeOnLoad]
public static class MainPlayModeScene
{
    static MainPlayModeScene()
    {
        EditorApplication.delayCall += Configure;
    }

    private static void Configure()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var startScene = EditorSceneManager.playModeStartScene;
        if (startScene != null && AssetDatabase.GetAssetPath(startScene) == "Assets/Scenes/Main.unity")
            EditorSceneManager.playModeStartScene = null;
    }
}
