using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>在編輯器按 Play 時由 Main 開始。</summary>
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
        var main = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Main.unity");
        if (main != null) EditorSceneManager.playModeStartScene = main;
    }
}
