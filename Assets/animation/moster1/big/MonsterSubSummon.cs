using UnityEngine;

public class MonsterSubSummon : MonoBehaviour
{
    [Header("炸彈物件與位置")]
    public GameObject summonChild;      // 怪物底下的炸彈子物件
    public Transform spawnOrigin;       // 預設起點（可放怪物身上或上方空物件）
    public Transform targetPoint;       // 目標點（可選，例如玩家或落點標記）

    [Header("落下設定")]
    public Vector2 fallDirection = new Vector2(0f, -1f); // 預設垂直往下，可改成斜向如 (-0.3f, -1f)
    public float fallSpeed = 8f;
    public float fallDuration = 0.6f;   // 落下時間上限（也可改由碰撞/爆炸結束）
    public bool detachWhileFalling = true;
    public bool alignRotationToDirection = true;

    private Transform originalParent;
    private Vector3 originalLocalPos;
    private Quaternion originalLocalRot;
    private Vector3 activeDirection;
    private bool isFalling;
    private float fallTimer;

    private void Awake()
    {
        if (summonChild != null)
        {
            originalParent = summonChild.transform.parent;
            originalLocalPos = summonChild.transform.localPosition;
            originalLocalRot = summonChild.transform.localRotation;
        }
    }

    // 外部 AI 或怪物腳本可在放招前呼叫，動態改方向/目標
    public void SetFallDirection(Vector2 newDirection)
    {
        if (newDirection.sqrMagnitude > 0.001f)
            fallDirection = newDirection.normalized;
    }

    // 給 attack1 的 Animation Event 呼叫（維持無參數）
    public void ActivateAttack2()
    {
        if (summonChild == null) return;

        Transform t = summonChild.transform;
        activeDirection = fallDirection.sqrMagnitude > 0.001f
            ? new Vector3(fallDirection.x, fallDirection.y, 0f).normalized
            : Vector3.down;

        if (detachWhileFalling)
            t.SetParent(null);

        if (targetPoint != null)
            t.position = targetPoint.position - activeDirection * 3f; // 從目標的反方向（上方/斜上方）開始掉
        else if (spawnOrigin != null)
            t.position = spawnOrigin.position;

        if (alignRotationToDirection)
        {
            float angle = Mathf.Atan2(activeDirection.y, activeDirection.x) * Mathf.Rad2Deg + 90f;
            t.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        // 先關再開，確保 attack2 從第 0 幀重播
        summonChild.SetActive(false);
        summonChild.SetActive(true);

        fallTimer = fallDuration;
        isFalling = true;
    }

    private void Update()
    {
        if (!isFalling || summonChild == null) return;

        summonChild.transform.position += activeDirection * (fallSpeed * Time.deltaTime);
        fallTimer -= Time.deltaTime;

        if (fallTimer <= 0f)
        {
            FinishBomb();
        }
    }

    // 撞到地面或時間到時收尾（若炸彈自己有碰撞腳本也能呼叫它）
    public void FinishBomb()
    {
        isFalling = false;

        if (summonChild == null) return;

        if (detachWhileFalling && originalParent != null)
        {
            Transform t = summonChild.transform;
            t.SetParent(originalParent);
            t.localPosition = originalLocalPos;
            t.localRotation = originalLocalRot;
        }
    }
}