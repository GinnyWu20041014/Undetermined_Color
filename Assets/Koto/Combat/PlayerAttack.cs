using UnityEngine;
using UnityEngine.Serialization;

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
    [SerializeField] private PlayerShadowSummon shadowSummon;

    [Header("攻擊中心")]
    [Tooltip("指定圓形攻擊範圍的中心位置。")]
    [SerializeField] private Transform attackDirection = null;

    [Header("攻擊判定")]
    [Header("三段攻擊傷害")]
    [InspectorName("第一段攻擊傷害")]
    [SerializeField, Min(1), FormerlySerializedAs("attackDamage")] private int attackDamage1 = 20;
    [InspectorName("第二段攻擊傷害")]
    [SerializeField, Min(1)] private int attackDamage2 = 25;
    [InspectorName("第三段攻擊傷害")]
    [SerializeField, Min(1)] private int attackDamage3 = 30;
    [Tooltip("以攻擊方向物件為中心的圓形攻擊範圍半徑。")]
    [SerializeField, Min(0.01f)] private float attackRange = 2f;
    [SerializeField, Min(0f)] private float attackCooldown = 0.35f;

    private float nextAttackTime;
    private YuanPlayerAnimationController animationController;
    public event System.Action AttackStarted;
    public event System.Action AttackAnimationRequested;

    /// <summary>提供其他玩家系統使用與攻擊相同的圓形範圍半徑。</summary>
    public float AttackRange => attackRange;

    private void Awake()
    {
        // The spike sprites are animated frame by frame. The particle companion
        // watches their active state so effects fire on the exact visible frame.
        if (GetComponent<SpikeAttackParticleEffects>() == null)
            gameObject.AddComponent<SpikeAttackParticleEffects>();

        if (shadowSummon == null) shadowSummon = GetComponent<PlayerShadowSummon>();
        if (shadowSummon == null) shadowSummon = gameObject.AddComponent<PlayerShadowSummon>();
        animationController = GetComponentInChildren<YuanPlayerAnimationController>(true);
        if (scanningSystem == null)
        {
            scanningSystem = GetComponent<ScanningSystem>();
        }

        if (GetComponent<PlayerHealth>() == null)
        {
            gameObject.AddComponent<PlayerHealth>();
        }
    }

    private void Update()
    {
        if (shadowSummon != null) shadowSummon.HandlePlayerInput();
        if (Input.GetKeyDown(attackKey))
        {
            TryAttack();
        }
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

        if (animationController == null)
            animationController = GetComponentInChildren<YuanPlayerAnimationController>(true);
        int damageIndex = animationController != null ? animationController.LastRequestedAttackIndex : 0;
        int damage = GetAttackDamage(damageIndex);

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

            if (enemy.TryReceivePlayerAttack(damage, origin, attackRange, transform.position))
                energy?.RestoreEnergyFromAttack(enemy.IsEntityDefeated || enemy.IsFriendly);
        }

        foreach (Monster32StateHealth enemy in FindObjectsByType<Monster32StateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || enemy.transform.root == transform.root) continue;
            if (enemy.TryReceivePlayerAttack(damage, origin, attackRange, transform.position))
                energy?.RestoreEnergyFromAttack(enemy.IsEntityDefeated || enemy.IsFriendly);
        }

        foreach (Moster22BossController boss in FindObjectsByType<Moster22BossController>(FindObjectsSortMode.None))
        {
            if (boss == null || boss.transform.root == transform.root) continue;
            if (boss.TryReceivePlayerAttack(damage, origin, attackRange, transform.position))
                energy?.RestoreEnergyFromAttack(false);
        }

        // 分裂小球只有命中回能，即使致命一擊也不領取擊敗獎勵。
        foreach (SmallMonsterCombat enemy in FindObjectsByType<SmallMonsterCombat>(FindObjectsSortMode.None))
        {
            if (enemy.TryReceivePlayerAttack(damage, origin, attackRange, transform.position))
                energy?.RestoreEnergyFromAttack(false);
        }

        Debug.Log("【攻擊系統】已使用圓形範圍發動攻擊。", this);
    }

    private int GetAttackDamage(int index)
    {
        switch (index)
        {
            case 1: return attackDamage2;
            case 2: return attackDamage3;
            default: return attackDamage1;
        }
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
