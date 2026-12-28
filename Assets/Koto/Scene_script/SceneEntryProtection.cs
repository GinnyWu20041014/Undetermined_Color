using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>轉場期間保護目標場景的玩家，並於載入後定位出生點。</summary>
public static class SceneEntryProtection
{
    private static string loadingPath;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        loadingPath = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    public static void Begin(string path)
    {
        loadingPath = path;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static bool IsLoading(Scene scene) => !string.IsNullOrEmpty(loadingPath) && scene.path == loadingPath;

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single || !IsLoading(scene)) return;
        Transform spawn = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (SceneSpawnPoint point in root.GetComponentsInChildren<SceneSpawnPoint>())
                if (point.isActiveAndEnabled) { spawn = point.transform; break; }
            if (spawn != null) break;
        }
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (PlayerHealth player in root.GetComponentsInChildren<PlayerHealth>())
                player.ApplySceneEntrySpawn(spawn);
    }

    public static void Complete()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (IsLoading(scene))
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (PlayerHealth player in root.GetComponentsInChildren<PlayerHealth>())
                    player.GrantEntryProtection();
        Cancel();
    }

    public static void Cancel()
    {
        loadingPath = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
}


