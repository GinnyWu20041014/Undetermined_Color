using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>影分身自動索敵、接近與三段攻擊。</summary>
[DisallowMultipleComponent]
public sealed class ShadowCloneAI : MonoBehaviour
{
    [Header("移動與攻擊點")]
    [SerializeField] private Transform attackPoint;
    [SerializeField, Min(0.1f)] private float moveSpeed = 3f;
    [SerializeField, Min(0.1f)] private float attackRange = 1.5f;
    [SerializeField, Min(0.01f)] private float attackRadius = 0.7f;
    [SerializeField, Min(0f)] private float orbitSpacing = 0.8f;
    [Header("生命與攻擊")]
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField, Min(1)] private int firstAttackDamage = 10;
    [SerializeField, Min(1)] private int secondAttackDamage = 15;
    [SerializeField, Min(1)] private int thirdAttackDamage = 25;
    [SerializeField, Min(0f)] private float comboCooldown = 2f;
    [SerializeField, Range(0f, 1f)] private float enemyAttractionChance = 0.25f;

    private Transform player;
    private List<ShadowCloneAI> siblingClones;
    private ShadowCloneAnimation animations;
    private int currentHealth;
    private float nextComboTime;
    private bool dead;
    private bool recalling;
    private float lockedY;
    private float lockedZ;
    private Coroutine attackRoutine;
    private static readonly Dictionary<Object, ShadowCloneAI> TargetOwners = new Dictionary<Object, ShadowCloneAI>();

    public bool IsDead => dead;
    public bool CanAttractEnemies => !dead && !recalling && isActiveAndEnabled && gameObject.activeInHierarchy;
    public float EnemyAttractionChance => Mathf.Clamp01(enemyAttractionChance);
    public float HitRadius => Mathf.Max(0.1f, attackRadius);

    public void Initialize(Transform playerTransform, List<ShadowCloneAI> siblings, ShadowCloneAnimation animationDriver,
        float fixedY, float fixedZ)
    {
        player = playerTransform;
        siblingClones = siblings;
        animations = animationDriver;
        currentHealth = Mathf.Max(1, maxHealth);
        lockedY = fixedY;
        lockedZ = fixedZ;
        if (attackPoint == null) attackPoint = transform;
        animations?.PlaySummon();
    }

    private void Update()
    {
        if (dead || recalling || player == null) return;
        Object target = FindTarget(out Vector3 targetPosition);
        if (target == null)
        {
            animations?.SetMoving(false);
            return;
        }

        targetPosition.y = lockedY;
        targetPosition.z = lockedZ;
        float distance = Mathf.Abs(targetPosition.x - transform.position.x);
        Vector3 destination = new Vector3(targetPosition.x, lockedY, lockedZ);
        if (siblingClones != null)
        {
            int index = siblingClones.IndexOf(this);
            if (index > 0) destination.x += orbitSpacing * index;
        }
        if (distance > attackRange * 0.8f)
        {
            float x = Mathf.MoveTowards(transform.position.x, destination.x, moveSpeed * Time.deltaTime);
            transform.position = new Vector3(x, lockedY, lockedZ);
            animations?.SetMoving(true);
            return;
        }

        animations?.SetMoving(false);
        if (attackRoutine == null && Time.time >= nextComboTime) attackRoutine = StartCoroutine(AttackCombo(target));
    }

    private Object FindTarget(out Vector3 position)
    {
        position = default;
        // 敵方本體是高優先目標；其中選擇離玩家最近且尚未被其他分身預約者。
        Object best = null;
        float bestDistance = float.PositiveInfinity;
        foreach (EnemyStateHealth enemy in FindObjectsByType<EnemyStateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated) continue;
            if (enemy.BodyCanBeHit && enemy.Body != null && IsAvailable(enemy))
            {
                float d = (enemy.Body.transform.position - player.position).sqrMagnitude;
                if (d < bestDistance) { best = enemy; position = enemy.Body.transform.position; bestDistance = d; }
            }
        }
        foreach (Monster32StateHealth enemy in FindObjectsByType<Monster32StateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated) continue;
            if (enemy.BodyCanBeHit && enemy.Body != null && IsAvailable(enemy))
            {
                float d = (enemy.Body.transform.position - player.position).sqrMagnitude;
                if (d < bestDistance) { best = enemy; position = enemy.Body.transform.position; bestDistance = d; }
            }
        }
        if (best != null) return best;

        bestDistance = float.PositiveInfinity;
        foreach (EnemyStateHealth enemy in FindObjectsByType<EnemyStateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated || !IsAvailable(enemy)) continue;
            Transform target = enemy.Entity != null ? enemy.Entity.transform : enemy.transform;
            float d = (target.position - player.position).sqrMagnitude;
            if (d < bestDistance) { best = enemy; position = target.position; bestDistance = d; }
        }
        foreach (Monster32StateHealth enemy in FindObjectsByType<Monster32StateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated || !IsAvailable(enemy)) continue;
            Transform target = enemy.Entity != null ? enemy.Entity.transform : enemy.transform;
            float d = (target.position - player.position).sqrMagnitude;
            if (d < bestDistance) { best = enemy; position = target.position; bestDistance = d; }
        }
        return best;
    }

    private bool IsAvailable(Object target) => !TargetOwners.TryGetValue(target, out ShadowCloneAI owner) || owner == null || owner == this || owner.dead;

    private IEnumerator AttackCombo(Object target)
    {
        TargetOwners[target] = this;
        int[] damages = { firstAttackDamage, secondAttackDamage, thirdAttackDamage };
        for (int i = 0; i < damages.Length; i++)
        {
            if (dead || !TargetStillHostile(target)) break;
            animations?.PlayAttack(i);
            yield return new WaitForSeconds(0.25f);
            if (TargetStillHostile(target)) ApplyDamage(target, damages[i]);
            if (i < damages.Length - 1) yield return new WaitForSeconds(0.2f);
        }
        nextComboTime = Time.time + comboCooldown;
        if (TargetOwners.TryGetValue(target, out ShadowCloneAI owner) && owner == this) TargetOwners.Remove(target);
        attackRoutine = null;
    }

    private bool TargetStillHostile(Object target)
    {
        if (target is EnemyStateHealth e) return e != null && e.isActiveAndEnabled && !e.IsFriendly && !e.IsEntityDefeated;
        if (target is Monster32StateHealth m) return m != null && m.isActiveAndEnabled && !m.IsFriendly && !m.IsEntityDefeated;
        return false;
    }

    private void ApplyDamage(Object target, int damage)
    {
        Vector3 origin = attackPoint != null ? attackPoint.position : transform.position;
        Vector3 targetPosition = target is EnemyStateHealth e ? (e.BodyCanBeHit && e.Body != null ? e.Body.transform.position : e.Entity.transform.position) :
            target is Monster32StateHealth m ? (m.BodyCanBeHit && m.Body != null ? m.Body.transform.position : m.Entity.transform.position) : origin;
        if ((Vector3.ProjectOnPlane(targetPosition - origin, Vector3.up)).sqrMagnitude > (attackRange + attackRadius) * (attackRange + attackRadius)) return;
        if (target is EnemyStateHealth enemy) enemy.TryReceivePlayerAttack(damage, origin, attackRadius, transform.position);
        else if (target is Monster32StateHealth monster) monster.TryReceivePlayerAttack(damage, origin, attackRadius, transform.position);
    }

    public void TakeDamage(int damage)
    {
        if (dead || damage <= 0) return;
        currentHealth -= damage;
        if (currentHealth <= 0) Die();
    }

    public void Recall()
    {
        if (dead) return;
        recalling = true;
        Die();
    }

    private void Die()
    {
        if (dead) return;
        dead = true;
        if (attackRoutine != null) StopCoroutine(attackRoutine);
        foreach (Object key in new List<Object>(TargetOwners.Keys))
            if (TargetOwners[key] == this) TargetOwners.Remove(key);
        animations?.PlayDeath();
        // Unity cannot start a coroutine on a disabled GameObject. An inactive
        // clone cannot display its exit animation, so remove it immediately.
        if (!isActiveAndEnabled || !gameObject.activeInHierarchy)
        {
            Destroy(gameObject);
            return;
        }
        StartCoroutine(DeathAnimation());
    }

    private IEnumerator DeathAnimation()
    {
        Vector3 initialScale = transform.localScale;
        float elapsed = 0f;
        while (elapsed < 0.6f)
        {
            elapsed += Time.deltaTime;
            transform.localScale = Vector3.Lerp(initialScale, Vector3.zero, Mathf.Clamp01(elapsed / 0.6f));
            yield return null;
        }
        Destroy(gameObject);
    }

    private void OnDisable()
    {
        foreach (Object key in new List<Object>(TargetOwners.Keys))
            if (TargetOwners[key] == this) TargetOwners.Remove(key);
    }
}
