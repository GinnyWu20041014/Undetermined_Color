using UnityEngine;

/// <summary>敵人靠近玩家時才執行戰鬥與移動。未掛此元件時使用預設距離。</summary>
[DisallowMultipleComponent]
[AddComponentMenu("Koto/Combat/敵人啟動距離")]
public sealed class EnemyProximityActivation : MonoBehaviour
{
    private const float DefaultDistance = 15f;
    [SerializeField, Min(0.1f), InspectorName("玩家啟動距離")] private float activationDistance = DefaultDistance;

    private static PlayerHealth[] players = new PlayerHealth[0];
    private static float nextRefresh;
    private static PlayerShadowCompanion[] shadows = new PlayerShadowCompanion[0];
    private static float nextShadowRefresh;

    public static PlayerHealth[] GetPlayers()
    {
        if (Time.unscaledTime >= nextRefresh)
        {
            players = Object.FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None);
            nextRefresh = Time.unscaledTime + 0.5f;
        }
        return players;
    }

    public static PlayerShadowCompanion[] GetShadows()
    {
        if (Time.unscaledTime >= nextShadowRefresh)
        {
            shadows = Object.FindObjectsByType<PlayerShadowCompanion>(FindObjectsSortMode.None);
            nextShadowRefresh = Time.unscaledTime + 0.25f;
        }
        return shadows;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCache()
    {
        players = new PlayerHealth[0];
        nextRefresh = 0f;
        shadows = new PlayerShadowCompanion[0];
        nextShadowRefresh = 0f;
    }

    public static bool IsNear(Component source)
    {
        if (source == null) return false;
        float distance = source.TryGetComponent(out EnemyProximityActivation settings)
            ? Mathf.Max(0.1f, settings.activationDistance) : DefaultDistance;
        return IsNear(source, distance);
    }

    public static bool IsNear(Component source, float distance)
    {
        if (source == null) return false;
        distance = Mathf.Max(0.1f, distance);
        foreach (PlayerHealth player in GetPlayers())
        {
            if (player == null || !player.isActiveAndEnabled || player.IsDead ||
                player.gameObject.scene != source.gameObject.scene) continue;
            Vector3 offset = player.transform.position - source.transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude <= distance * distance) return true;
        }
        return false;
    }
}
