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
    [Tooltip("攻擊點朝目標方向延伸的距離（世界單位）。")]
    [SerializeField, Min(0f)] private float attackPointForwardOffset = 0.35f;
    [Header("生命與攻擊")]
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField, Min(1)] private int firstAttackDamage = 10;
    [SerializeField, Min(1)] private int secondAttackDamage = 15;
    [SerializeField, Min(1)] private int thirdAttackDamage = 25;
    [SerializeField, Min(0f)] private float comboCooldown = 2f;

    private Transform player;
    private ShadowCloneAnimation animations;
    private int currentHealth;
    private float nextComboTime;
    private bool dead;
    private bool recalling;
    private float lockedY;
    private Coroutine attackRoutine;
    private Object reservedTarget;
    private static readonly Dictionary<Object, ShadowCloneAI> TargetOwners = new Dictionary<Object, ShadowCloneAI>();

    public bool IsDead => dead;
    public bool CanAttractEnemies => !dead && !recalling && isActiveAndEnabled && gameObject.activeInHierarchy;
    public float HitRadius => Mathf.Max(0.1f, attackRadius);

    public void Initialize(Transform playerTransform, ShadowCloneAnimation animationDriver, float fixedY)
    {
        player = playerTransform;
        animations = animationDriver;
        currentHealth = Mathf.Max(1, maxHealth);
        lockedY = fixedY;
        if (attackPoint == null) attackPoint = transform;
        PlayerMovement movement = playerTransform.GetComponentInParent<PlayerMovement>();
        animations?.SetFacingRight(movement != null ? movement.IsFacingRight : playerTransform.lossyScale.x < 0f);
    }

    private void Update()
    {
        if (dead || recalling || player == null) return;

        // 召喚時鎖定玩家當下的世界 Y，之後不隨索敵或移動改變。
        Vector3 clonePosition = transform.position;
        if (!Mathf.Approximately(clonePosition.y, lockedY))
            transform.position = new Vector3(clonePosition.x, lockedY, clonePosition.z);
        if (animations != null && animations.IsPlayingSummon) return;

        Object target = FindTarget(out Vector3 targetPosition);
        if (reservedTarget != null && reservedTarget != target &&
            TargetOwners.TryGetValue(reservedTarget, out ShadowCloneAI previousOwner) && previousOwner == this)
            TargetOwners.Remove(reservedTarget);
        reservedTarget = target;
        if (target != null) TargetOwners[target] = this;
        if (target == null)
        {
            animations?.SetMoving(false);
            return;
        }
        FaceTarget(targetPosition);
        if (attackRoutine != null) return;

        targetPosition.y = lockedY;
        Vector3 attackPosition = GetAttackPointPosition(targetPosition);
        Vector3 toTarget = Vector3.ProjectOnPlane(targetPosition - attackPosition, Vector3.up);
        float distance = toTarget.magnitude;
        float desiredDistance = Mathf.Max(0.1f, Mathf.Min(attackRange * 0.6f, attackRadius + 0.15f));
        if (distance > desiredDistance)
        {
            Vector3 direction = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : Vector3.right;
            Vector3 attackPointOffset = Vector3.ProjectOnPlane(attackPosition - transform.position, Vector3.up);
            Vector3 desiredAttackPoint = targetPosition - direction * desiredDistance;
            Vector3 destination = desiredAttackPoint - attackPointOffset;
            destination.y = lockedY;
            transform.position = Vector3.MoveTowards(transform.position, destination, moveSpeed * Time.deltaTime);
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
                float d = HorizontalSqrDistance(enemy.Body.transform.position, player.position);
                if (d < bestDistance) { best = enemy; position = enemy.Body.transform.position; bestDistance = d; }
            }
        }
        foreach (Monster32StateHealth enemy in FindObjectsByType<Monster32StateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated) continue;
            if (enemy.BodyCanBeHit && enemy.Body != null && IsAvailable(enemy))
            {
                float d = HorizontalSqrDistance(enemy.Body.transform.position, player.position);
                if (d < bestDistance) { best = enemy; position = enemy.Body.transform.position; bestDistance = d; }
            }
        }
        if (best != null) return best;

        bestDistance = float.PositiveInfinity;
        foreach (EnemyStateHealth enemy in FindObjectsByType<EnemyStateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated || !IsAvailable(enemy)) continue;
            Transform target = enemy.Entity != null ? enemy.Entity.transform : enemy.transform;
            float d = HorizontalSqrDistance(target.position, player.position);
            if (d < bestDistance) { best = enemy; position = target.position; bestDistance = d; }
        }
        foreach (Monster32StateHealth enemy in FindObjectsByType<Monster32StateHealth>(FindObjectsSortMode.None))
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated || !IsAvailable(enemy)) continue;
            Transform target = enemy.Entity != null ? enemy.Entity.transform : enemy.transform;
            float d = HorizontalSqrDistance(target.position, player.position);
            if (d < bestDistance) { best = enemy; position = target.position; bestDistance = d; }
        }
        return best;
    }

    private bool IsAvailable(Object target) => !TargetOwners.TryGetValue(target, out ShadowCloneAI owner) || owner == null || owner == this || owner.dead;

    private Vector3 GetAttackPointPosition(Vector3 targetPosition)
    {
        Vector3 basePosition = attackPoint != null ? attackPoint.position : transform.position;
        Vector3 direction = Vector3.ProjectOnPlane(targetPosition - basePosition, Vector3.up);
        if (direction.sqrMagnitude <= 0.0001f || attackPointForwardOffset <= 0f) return basePosition;
        return basePosition + direction.normalized * attackPointForwardOffset;
    }

    private void FaceTarget(Vector3 targetPosition)
    {
        Vector3 toTarget = Vector3.ProjectOnPlane(targetPosition - transform.position, Vector3.up);
        Camera camera = Camera.main;
        Vector3 screenRight = camera != null
            ? Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized
            : Vector3.right;
        float horizontalDirection = Vector3.Dot(toTarget, screenRight);
        if (Mathf.Abs(horizontalDirection) > 0.001f)
            animations?.SetFacingRight(horizontalDirection > 0f);
    }

    private static float HorizontalSqrDistance(Vector3 first, Vector3 second) =>
        Vector3.ProjectOnPlane(first - second, Vector3.up).sqrMagnitude;

    private IEnumerator AttackCombo(Object target)
    {
        TargetOwners[target] = this;
        int[] damages = { firstAttackDamage, secondAttackDamage, thirdAttackDamage };
        for (int i = 0; i < damages.Length; i++)
        {
            if (dead || !TargetStillHostile(target)) break;
            float attackDuration = animations != null ? animations.PlayAttack(i) : 0.6f;
            yield return new WaitForSeconds(attackDuration * 0.4f);
            if (TargetStillHostile(target)) ApplyDamage(target, damages[i]);
            yield return new WaitForSeconds(attackDuration * 0.6f);
        }
        nextComboTime = Time.time + comboCooldown;
        if (TargetOwners.TryGetValue(target, out ShadowCloneAI owner) && owner == this) TargetOwners.Remove(target);
        if (reservedTarget == target) reservedTarget = null;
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
        Vector3 targetPosition = GetTargetPosition(target);
        Vector3 origin = GetAttackPointPosition(targetPosition);
        if ((Vector3.ProjectOnPlane(targetPosition - origin, Vector3.up)).sqrMagnitude > (attackRange + attackRadius) * (attackRange + attackRadius)) return;
        if (target is EnemyStateHealth enemy) enemy.TryReceivePlayerAttack(damage, origin, attackRadius, transform.position);
        else if (target is Monster32StateHealth monster) monster.TryReceivePlayerAttack(damage, origin, attackRadius, transform.position);
    }

    private static Vector3 GetTargetPosition(Object target)
    {
        if (target is EnemyStateHealth enemy)
            return enemy.BodyCanBeHit && enemy.Body != null ? enemy.Body.transform.position : (enemy.Entity != null ? enemy.Entity.transform.position : enemy.transform.position);
        if (target is Monster32StateHealth monster)
            return monster.BodyCanBeHit && monster.Body != null ? monster.Body.transform.position : (monster.Entity != null ? monster.Entity.transform.position : monster.transform.position);
        return Vector3.zero;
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
