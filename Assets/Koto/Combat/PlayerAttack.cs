using UnityEngine;

/// <summary>
/// 玩家依指定方向物件攻擊。掃描模式啟用時不允許攻擊。
/// 將此元件掛在玩家物件上，並指定同一物件上的 ScanningSystem。
/// </summary>
public class PlayerAttack : MonoBehaviour
{
    [Header("攻擊輸入")]
    [Tooltip("按下此按鍵即可攻擊。")]
    [SerializeField] private KeyCode attackKey = KeyCode.F;
    [SerializeField] private ScanningSystem scanningSystem;

    [Header("分身召喚")]
    [SerializeField] private GameObject shadowClonePrefab;
    [Tooltip("玩家身上的 Armatureyuan_shadow_1 子物件；未指定時會自動尋找同名子物件。")]
    [SerializeField] private Transform shadowClonePlacement;
    [Tooltip("分身召喚時相對玩家目前世界 Y 座標的高度偏移；召喚後會固定在此高度。")]
    [SerializeField] private float shadowCloneHeightOffset = 2.1f;
    [SerializeField, Min(0f)] private float shadowSummonEnergyCost = 20f;
    [SerializeField, Min(0f)] private float shadowRecallEnergyRefund = 10f;
    [SerializeField, Min(1)] private int maxShadowClones = 2;
    [SerializeField] private KeyCode shadowSummonKey = KeyCode.H;
    [SerializeField, Min(0.1f)] private float shadowClearAllHoldDuration = 0.5f;
    private readonly System.Collections.Generic.List<ShadowCloneAI> shadowClones = new System.Collections.Generic.List<ShadowCloneAI>();
    private float shadowKeyHeldTime;
    private bool shadowKeyPressActive;
    private bool shadowLongPressHandled;

    [Header("攻擊中心")]
    [Tooltip("指定圓形攻擊範圍的中心位置。")]
    [SerializeField] private Transform attackDirection = null;

    [Header("攻擊判定")]
    [Tooltip("攻擊造成的傷害。")]
    [SerializeField, Min(1)] private int attackDamage = 20;
    [Tooltip("以攻擊方向物件為中心的圓形攻擊範圍半徑。")]
    [SerializeField, Min(0.01f)] private float attackRange = 2f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.35f;

    private float nextAttackTime;
    public event System.Action AttackStarted;
    public event System.Action AttackAnimationRequested;

    /// <summary>提供其他玩家系統使用與攻擊相同的圓形範圍半徑。</summary>
    public float AttackRange => attackRange;

    private void Awake()
    {
        if (scanningSystem == null)
        {
            scanningSystem = GetComponent<ScanningSystem>();
        }

        Transform embeddedClone = GetShadowCloneReference();
        if (embeddedClone != null && embeddedClone.gameObject.activeSelf)
        {
            embeddedClone.gameObject.SetActive(false);
        }

        if (GetComponent<PlayerHealth>() == null)
        {
            gameObject.AddComponent<PlayerHealth>();
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(shadowSummonKey))
        {
            shadowKeyPressActive = true;
            shadowKeyHeldTime = 0f;
            shadowLongPressHandled = false;
        }
        if (shadowKeyPressActive && !shadowLongPressHandled && Input.GetKey(shadowSummonKey))
        {
            shadowKeyHeldTime += Time.deltaTime;
            if (shadowKeyHeldTime >= shadowClearAllHoldDuration)
            {
                shadowLongPressHandled = true;
                RecallAllShadowClones();
            }
        }
        if (shadowKeyPressActive && Input.GetKeyUp(shadowSummonKey))
        {
            if (!shadowLongPressHandled) TrySummonShadowClone();
            shadowKeyPressActive = false;
        }
        if (Input.GetKeyDown(attackKey))
        {
            TryAttack();
        }
    }

    private void TrySummonShadowClone()
    {
        PlayerHealth health = GetComponentInParent<PlayerHealth>(true);
        if (health != null && health.IsDead) return;
        shadowClones.RemoveAll(clone => clone == null || clone.IsDead);
        if (shadowClones.Count >= maxShadowClones) return;
        if (shadowClonePrefab == null)
        {
            Debug.LogWarning("【分身】請在 PlayerAttack 指定 Armatureyuan_shadow_1 prefab。", this);
            return;
        }
        playerlight energy = GetPlayerEnergy();
        if (energy != null && !energy.TrySpendEnergy(shadowSummonEnergyCost)) return;

        PlayerMovement movement = GetComponentInParent<PlayerMovement>();
        Transform playerRoot = movement != null ? movement.transform : transform;
        Transform cloneReference = GetShadowCloneReference();
        float side = shadowClones.Count == 0 ? 1f : -1f;
        float spawnY = playerRoot.position.y + shadowCloneHeightOffset;
        Vector3 spawnPosition = playerRoot.position + Vector3.right * side * 1.2f;
        spawnPosition.y = spawnY;
        Vector3 cloneScale = shadowClonePrefab.transform.localScale;
        if (cloneReference != null)
        {
            cloneScale = cloneReference.lossyScale;
        }

        GameObject cloneObject = Instantiate(shadowClonePrefab, spawnPosition, Quaternion.Euler(35f, -45f, 0f));
        cloneObject.transform.localScale = new Vector3(
            Mathf.Abs(cloneScale.x), cloneScale.y, cloneScale.z);
        ShadowCloneAnimation animationDriver = cloneObject.GetComponent<ShadowCloneAnimation>();
        if (animationDriver == null) animationDriver = cloneObject.AddComponent<ShadowCloneAnimation>();
        animationDriver.SetFacingRight(movement != null ? movement.IsFacingRight : playerRoot.lossyScale.x < 0f);
        animationDriver.PlaySummon();
        ShadowCloneAI ai = cloneObject.GetComponent<ShadowCloneAI>();
        if (ai == null) ai = cloneObject.AddComponent<ShadowCloneAI>();
        ai.Initialize(playerRoot, animationDriver, spawnY);
        shadowClones.Add(ai);
    }

    private void RecallAllShadowClones()
    {
        PlayerHealth health = GetComponentInParent<PlayerHealth>(true);
        if (health != null && health.IsDead) return;

        shadowClones.RemoveAll(clone => clone == null || clone.IsDead);
        playerlight energy = GetPlayerEnergy();
        for (int i = shadowClones.Count - 1; i >= 0; i--)
        {
            ShadowCloneAI clone = shadowClones[i];
            if (clone == null || clone.IsDead) continue;
            clone.Recall();
            energy?.RestoreEnergy(shadowRecallEnergyRefund);
        }
        shadowClones.Clear();
    }

    private Transform GetShadowCloneReference()
    {
        if (shadowClonePlacement != null) return shadowClonePlacement;
        Transform[] children = GetComponentsInChildren<Transform>(true);
        foreach (Transform child in children)
        {
            if (child != transform && child.name == "Armatureyuan_shadow_1")
            {
                shadowClonePlacement = child;
                break;
            }
        }
        return shadowClonePlacement;
    }

    private playerlight GetPlayerEnergy()
    {
        playerlight energy = GetComponentInParent<playerlight>();
        return energy != null ? energy : GetComponentInChildren<playerlight>(true);
    }

    /// <summary>可由動畫事件或其他腳本呼叫的攻擊入口。</summary>
    public void TryAttack()
    {
        if (!isActiveAndEnabled) return;
        PlayerHealth health = GetComponentInParent<PlayerHealth>(true);
        if (health != null && health.IsDead) return;
        if (scanningSystem != null && scanningSystem.IsScanning)
        {
            Debug.Log("【攻擊系統】掃描模式中，無法攻擊。", this);
            return;
        }

        if (Time.time < nextAttackTime)
        {
            return;
        }

        if (attackDirection == null)
        {
            Debug.LogWarning("【攻擊系統】請先在 Inspector 指定「攻擊方向」物件。", this);
            return;
        }

        // Animation input is accepted independently of the damage cooldown so rapid
        // presses can be buffered by the animation controller without speeding up hits.
        AttackAnimationRequested?.Invoke();

        nextAttackTime = Time.time + attackCooldown;
        AttackStarted?.Invoke();
        Vector3 origin = attackDirection.position;
        playerlight energy = GetComponentInParent<playerlight>();
        if (energy == null) energy = GetComponentInChildren<playerlight>(true);
        EnemyStateHealth[] enemies = FindObjectsByType<EnemyStateHealth>(FindObjectsSortMode.None);
        foreach (EnemyStateHealth enemy in enemies)
        {
            if (enemy == null || enemy.transform.root == transform.root)
            {
                continue;
            }

            if (enemy.TryReceivePlayerAttack(attackDamage, origin, attackRange, transform.position))
                energy?.RestoreEnergyFromAttack(enemy.IsEntityDefeated || enemy.IsFriendly);
        }

        foreach (Monster32StateHealth enemy in FindObjectsByType<Monster32StateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || enemy.transform.root == transform.root) continue;
            if (enemy.TryReceivePlayerAttack(attackDamage, origin, attackRange, transform.position))
                energy?.RestoreEnergyFromAttack(enemy.IsEntityDefeated || enemy.IsFriendly);
        }

        // 分裂小球只有命中回能，即使致命一擊也不領取擊敗獎勵。
        foreach (SmallMonsterCombat enemy in FindObjectsByType<SmallMonsterCombat>(FindObjectsSortMode.None))
        {
            if (enemy.TryReceivePlayerAttack(attackDamage, origin, attackRange, transform.position))
                energy?.RestoreEnergyFromAttack(false);
        }

        Debug.Log("【攻擊系統】已使用圓形範圍發動攻擊。", this);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        if (attackDirection == null)
        {
            return;
        }

        Vector3 origin = attackDirection.position;
        Gizmos.DrawWireSphere(origin, attackRange);
    }
}
