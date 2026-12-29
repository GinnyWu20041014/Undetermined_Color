using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class TemporaryEscapeToMain : MonoBehaviour
{
    private const string MainScenePath = "Assets/Scenes/Main.unity";
    private static TemporaryEscapeToMain instance;
    private bool loading;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        if (instance != null) return;
        var host = new GameObject(nameof(TemporaryEscapeToMain));
        instance = host.AddComponent<TemporaryEscapeToMain>();
        DontDestroyOnLoad(host);
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => loading = false;

    private void Update()
    {
        if (loading || SceneManager.GetActiveScene().path == MainScenePath) return;
        if (!Input.GetKeyDown(KeyCode.Escape)) return;

        loading = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(MainScenePath, LoadSceneMode.Single);
    }
}
