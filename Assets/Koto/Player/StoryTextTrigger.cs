using UnityEngine;

/// <summary>玩家走入範圍時啟用指定的劇情畫布。</summary>
[DisallowMultipleComponent]
public sealed class StoryTextTrigger : MonoBehaviour
{
    public static bool IsShowing
    {
        get
        {
            foreach (ConversationController controller in FindObjectsByType<ConversationController>(FindObjectsSortMode.None))
                if (controller.isActiveAndEnabled) return true;
            return false;
        }
    }
    [SerializeField, InspectorName("對話畫布（場景物件）")] private GameObject conversationCanvas;
    [SerializeField, InspectorName("觸發半徑"), Min(0.1f)] private float radius = 2f;
    [SerializeField, InspectorName("僅觸發一次")] private bool playOnce = true;

    private Transform player;
    private bool inside;
    private bool triggered;
    private float nextSearch;

    private void Update()
    {
        if (playOnce && triggered) return;
        if (player == null || !player.gameObject.activeInHierarchy || player.gameObject.scene != gameObject.scene)
        {
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.25f;
            player = null;
            foreach (GameObject candidate in GameObject.FindGameObjectsWithTag("Player"))
            {
                if (candidate.scene != gameObject.scene) continue;
                player = candidate.transform;
                break;
            }
        }
        if (player == null) return;
        Vector3 delta = player.position - transform.position;
        delta.y = 0f;
        bool near = delta.sqrMagnitude <= radius * radius;
        if (near && !inside && conversationCanvas != null && !conversationCanvas.activeSelf && !ConversationPause.IsPaused && !IsShowing)
        {
            conversationCanvas.SetActive(true);
            triggered = true;
        }
        inside = near;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
