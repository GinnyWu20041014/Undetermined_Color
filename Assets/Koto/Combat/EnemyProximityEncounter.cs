using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
[AddComponentMenu("Koto/Combat/靠近觸發一次性敵人")]
public sealed class EnemyProximityEncounter : MonoBehaviour
{
    [SerializeField, InspectorName("指定怪物")] private GameObject enemy;
    [SerializeField, Min(0.1f), InspectorName("觸發半徑")] private float radius = 5f;
    [SerializeField, InspectorName("玩家血量元件")] private PlayerHealth player;

    private static readonly HashSet<string> completed = new HashSet<string>();
    private bool triggered;
    private string encounterKey;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ResetForNewGame()
    {
        completed.Clear();
    }

    private void Awake()
    {
        encounterKey = BuildKey();
        if (enemy == null) return;
        if (enemy == gameObject || transform.IsChildOf(enemy.transform))
        {
            Debug.LogError("觸發器必須放在怪物以外的物件上。", this);
            enabled = false;
            return;
        }
        enemy.SetActive(false);
    }

    private void Update()
    {
        if (enemy == null || completed.Contains(encounterKey)) return;
        if (player == null)
        {
            foreach (PlayerHealth candidate in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
                if (candidate.gameObject.scene == gameObject.scene)
                {
                    player = candidate;
                    break;
                }
        }
        if (player == null) return;
        if (triggered)
        {
            if (player.IsDead)
            {
                completed.Add(encounterKey);
                enemy.SetActive(false);
                triggered = false;
            }
            return;
        }
        if (player.IsDead) return;
        Vector3 offset = player.transform.position - transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude > radius * radius) return;
        triggered = true;
        enemy.SetActive(true);
    }

    // Scene path and hierarchy indices remain stable when the death flow reloads the scene.
    private string BuildKey()
    {
        string hierarchy = "";
        for (Transform current = transform; current != null; current = current.parent)
            hierarchy = current.GetSiblingIndex() + "/" + hierarchy;
        return gameObject.scene.path + "|" + hierarchy;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
