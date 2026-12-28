using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class GameSaveData
{
    public int version = 1;
    public string scenePath;
    public string savedAt;
    public Vector3 position;
    public Quaternion rotation;
    public bool hasPlayer;
    public string[] eventKeys = Array.Empty<string>();
    public bool[] eventValues = Array.Empty<bool>();
}

public static class GameSaveService
{
    private static readonly Dictionary<string, bool> events = new Dictionary<string, bool>();
    private static GameSaveData pending;
    public static string Folder => Path.Combine(Application.persistentDataPath, "Saves");
    public static void SetEvent(string key, bool value) { events[key] = value; }
    public static bool GetEvent(string key) => events.TryGetValue(key, out bool value) && value;
    public static void NewGame()
    {
        events.Clear();
        pending = null;
        TutorialTextTrigger.StartNewGame();
        EnemyProximityEncounter.ResetForNewGame();
    }
    public static string[] Files()
    {
        if (!Directory.Exists(Folder)) return Array.Empty<string>();
        var files = Directory.GetFiles(Folder, "*.json");
        Array.Sort(files, (a,b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
        return files;
    }
    public static void Delete(string file)
    {
        string fullPath = Path.GetFullPath(file);
        string folderPath = Path.GetFullPath(Folder);
        if (!string.Equals(Path.GetDirectoryName(fullPath), folderPath, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetExtension(fullPath), ".json", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("無效的存檔路徑。");
        File.Delete(fullPath);
        string thumbnail = Path.ChangeExtension(fullPath, ".png");
        if (File.Exists(thumbnail)) File.Delete(thumbnail);
    }

    public static void Save()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.name == "Main") return;
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
        var data = new GameSaveData { scenePath = scene.path, savedAt = DateTime.Now.ToString("O"), hasPlayer = player != null };
        if (player != null) { data.position = player.transform.position; data.rotation = player.transform.rotation; }
        var keys = new List<string>(events.Keys);
        data.eventKeys = keys.ToArray();
        data.eventValues = keys.ConvertAll(k => events[k]).ToArray();
        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        File.WriteAllText(path + ".json", JsonUtility.ToJson(data, true));
        // Capture after the frame has rendered.
        var texture = ScreenCapture.CaptureScreenshotAsTexture();
        if (texture != null)
        {
            File.WriteAllBytes(path + ".png", texture.EncodeToPNG());
            UnityEngine.Object.Destroy(texture);
        }
    }
    public static bool Load(string file)
    {
        var data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(file));
        if (data == null || data.version != 1 || !Application.CanStreamedLevelBeLoaded(data.scenePath)) return false;
        events.Clear();
        if (data.eventKeys != null && data.eventValues != null)
            for (int i = 0; i < Math.Min(data.eventKeys.Length, data.eventValues.Length); i++)
                events[data.eventKeys[i]] = data.eventValues[i];
        pending = data;
        SceneManager.sceneLoaded -= Restore;
        SceneManager.sceneLoaded += Restore;
        SceneManager.LoadScene(data.scenePath);
        return true;
    }
    private static void Restore(Scene scene, LoadSceneMode mode)
    {
        if (pending == null || scene.path != pending.scenePath) return;
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerMovement>();
        if (player != null && pending.hasPlayer)
        {
            var controller = player.GetComponent<CharacterController>();
            bool enabled = controller != null && controller.enabled;
            if (enabled) controller.enabled = false;
            player.transform.SetPositionAndRotation(pending.position, pending.rotation);
            if (enabled) controller.enabled = true;
        }
        pending = null;
        SceneManager.sceneLoaded -= Restore;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { events.Clear(); pending = null; SceneManager.sceneLoaded -= Restore; }
}



