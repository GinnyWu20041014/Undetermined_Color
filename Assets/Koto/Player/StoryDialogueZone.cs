using UnityEngine;

/// <summary>玩家進入此物件的水平範圍時開啟 Conversation Canvas。</summary>
[DisallowMultipleComponent]
public sealed class StoryDialogueZone : MonoBehaviour
{
    [SerializeField, InspectorName("對話畫布")] private GameObject conversationCanvas;
    [SerializeField, InspectorName("觸發點（留空使用此物件）")] private Transform triggerPoint;
    [SerializeField, InspectorName("玩家（留空自動搜尋）")] private Transform playerTarget;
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
            player = playerTarget != null && playerTarget.gameObject.activeInHierarchy &&
                playerTarget.gameObject.scene == gameObject.scene ? playerTarget : null;
            if (player == null)
                foreach (GameObject candidate in GameObject.FindGameObjectsWithTag("Player"))
                    if (candidate.scene == gameObject.scene) { player = candidate.transform; break; }
            if (player == null)
                foreach (PlayerMovement candidate in FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None))
                    if (candidate.gameObject.scene == gameObject.scene) { player = candidate.transform; break; }
        }
        if (player == null) return;

        Vector3 offset = player.position - (triggerPoint != null ? triggerPoint.position : transform.position);
        offset.y = 0f;
        bool near = offset.sqrMagnitude <= radius * radius;
        if (!near) { inside = false; return; }
        if (inside || conversationCanvas == null || conversationCanvas.activeInHierarchy ||
            ConversationPause.IsPaused || TutorialTextTrigger.IsShowing ||
            FindFirstObjectByType<ConversationController>() != null) return;
        if (conversationCanvas.transform.parent != null && !conversationCanvas.transform.parent.gameObject.activeInHierarchy)
            return;

        conversationCanvas.SetActive(true);
        inside = true;
        triggered = true;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        const int segments = 48;
        Vector3 center = triggerPoint != null ? triggerPoint.position : transform.position;
        Vector3 previous = center + Vector3.right * radius;
        for (int i = 1; i <= segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector3 point = center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }
}
