using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>以 dormitory 的鏡頭配置跟隨同場景玩家。</summary>
[ExecuteAlways, DisallowMultipleComponent, DefaultExecutionOrder(100)]
public sealed class CameraFollow : MonoBehaviour
{
    public static Vector3 DormitoryOffset => new Vector3(7.15f, 8.37f, -6.32f);
    public static Quaternion DormitoryRotation => Quaternion.Euler(35f, -45f, 0f);

    public Transform player;
    private float fixedHeight;
    private Transform heightTarget;
    private float nextSearch;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += SceneLoaded;
        SceneManager.sceneUnloaded += SceneUnloaded;
        nextSearch = 0f;
        heightTarget = null;
        if (Application.IsPlaying(gameObject) && GetComponent<CameraOcclusionFade>() == null)
            gameObject.AddComponent<CameraOcclusionFade>();
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneUnloaded -= SceneUnloaded;
    }

    private void SceneLoaded(Scene scene, LoadSceneMode mode) => nextSearch = 0f;
    private void SceneUnloaded(Scene scene) => nextSearch = 0f;

    private void LateUpdate()
    {
        Scene scene = gameObject.scene;
        if (!scene.IsValid() || !scene.isLoaded) return;
        if (player == null || player.gameObject.scene != scene || !player.gameObject.activeInHierarchy)
        {
            player = null;
            if (Application.IsPlaying(gameObject) && Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.25f;
            foreach (GameObject candidate in GameObject.FindGameObjectsWithTag("Player"))
            {
                if (candidate.scene != scene) continue;
                player = candidate.transform;
                break;
            }
        }
        if (player == null) return;

        if (heightTarget != player)
        {
            heightTarget = player;
            fixedHeight = player.position.y + DormitoryOffset.y;
        }

        Vector3 position = player.position + DormitoryOffset;
        // 執行時固定世界高度，編輯時維持完整的相對偏移。
        if (Application.IsPlaying(gameObject)) position.y = fixedHeight;
        Quaternion rotation = DormitoryRotation;
        if ((transform.position - position).sqrMagnitude > 0.000001f ||
            Quaternion.Angle(transform.rotation, rotation) > 0.01f)
            transform.SetPositionAndRotation(position, rotation);
    }

    // 場景可能只有 MainCamera，載入時補上跟隨元件。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InstallSceneHandler()
    {
        SceneManager.sceneLoaded -= EnsureFollow;
        SceneManager.sceneLoaded += EnsureFollow;
    }

    private static void EnsureFollow(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Camera camera in root.GetComponentsInChildren<Camera>(true))
                if (camera.CompareTag("MainCamera") && camera.GetComponent<CameraFollow>() == null)
                    camera.gameObject.AddComponent<CameraFollow>();
    }
}
