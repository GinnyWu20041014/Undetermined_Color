using UnityEngine;

/// <summary>透過物理空間索引檢查腳下地板，避免逐一搜尋場景地板。</summary>
public static class EnemyFloorQuery
{
    private static readonly RaycastHit[] hits = new RaycastHit[32];

    public static bool HasFloor(Vector3 position, float probeDistance)
    {
        float probe = Mathf.Max(0.1f, probeDistance);
        Ray ray = new Ray(position + Vector3.up * probe, Vector3.down);
        int count = Physics.RaycastNonAlloc(ray, hits, probe * 2f, ~0, QueryTriggerInteraction.Ignore);
        // 緩衝區滿時仍需檢查所有命中，避免漏掉被其他碰撞體遮住的地板。
        if (count == hits.Length)
        {
            RaycastHit[] all = Physics.RaycastAll(ray, probe * 2f, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in all)
                if (IsFloor(hit)) return true;
            return false;
        }
        for (int i = 0; i < count; i++)
            if (IsFloor(hits[i])) return true;
        return false;
    }

    private static bool IsFloor(RaycastHit hit) =>
        hit.collider != null && hit.collider.CompareTag("floor") && hit.normal.y > 0.3f;
}
