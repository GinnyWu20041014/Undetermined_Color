using UnityEngine;
using System.Collections;

/// <summary>分身追蹤並攻擊最近的敵人；死亡不返還召喚能量。</summary>
public sealed class PlayerShadowCompanion : MonoBehaviour
{
    [SerializeField, Min(0f)] private float moveSpeed = 3f;
    [SerializeField, Min(0.1f)] private float attackInterval = 1.1f;
    [SerializeField, Min(0.01f)] private float attackRange = 1.25f;
    [SerializeField, InspectorName("攻擊點位"), Tooltip("分身會移動到此點位能觸及敵人的位置；留空時使用分身根物件。")]
    private Transform attackPoint;
    [SerializeField, Min(1)] private int attackDamage = 10;
    [SerializeField, Min(1)] private int heavyAttackDamage = 20;
    [SerializeField, Min(0.01f)] private float hitRadius = 0.65f;
    [SerializeField, Range(0f, 1f), InspectorName("每段攻擊傷害判定動畫進度")] private float hitTiming = 0.35f;
    [SerializeField, Min(1)] private int maxHealth = 60;
    [SerializeField] private string awakeState = "Base Layer.yuan_shadow awake";
    [SerializeField] private string idleState = "Base Layer.yuan_shadow idle ";
    [SerializeField] private string moveState = "Base Layer.yuan_shadow move";
    [SerializeField] private string movingParameterName = "isMoving";
    [SerializeField] private string attackingParameterName = "isAttacking";
    [SerializeField] private string[] attackStates = { "Base Layer.yuan_shadow attack1", "Base Layer.yuan_shadow attack2", "Base Layer.yuan_shadow attack3", "Base Layer.yuan_shadow hardhit" };

    private Transform owner;
    private Animator animator;
    [SerializeField, InspectorName("正 X 縮放時面向右方")]
    private bool positiveScaleFacesRight = true;
    private bool hasMovingParameter;
    private bool hasAttackingParameter;
    private int health;
    private float nextAttack;
    private float awakeUntil;
    private bool recalled;
    private Coroutine attackRoutine;
    private Transform AttackPoint => attackPoint != null ? attackPoint : transform;
    public bool IsAlive => health > 0 && !recalled;
    public float HitRadius => hitRadius;

    public bool TryReceiveEnemyAttack(int damage, Vector3 attackPosition, float attackRadius, Vector3? attackerPosition = null)
    {
        if (!IsAlive || damage <= 0) return false;
        Vector3 offset = transform.position - attackPosition;
        offset.y = 0f;
        float reach = Mathf.Max(0f, attackRadius) + HitRadius;
        if (offset.sqrMagnitude > reach * reach) return false;
        ReceiveDamage(damage);
        return true;
    }

    public void Initialize(Transform player, int formationSlot)
    {
        owner = player; health = maxHealth;
        animator = GetComponentInChildren<Animator>();
        hasMovingParameter = false;
        hasAttackingParameter = false;
        if (animator != null)
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                if (parameter.name == movingParameterName && parameter.type == AnimatorControllerParameterType.Bool)
                    hasMovingParameter = true;
                if (parameter.name == attackingParameterName && parameter.type == AnimatorControllerParameterType.Bool)
                    hasAttackingParameter = true;
            }
        CurrentTarget = null;
        SetMoving(false);
        Play(awakeState);
        awakeUntil = Time.time + 0.7f;
    }

    private void Update()
    {
        if (!IsAlive || owner == null) return;
        if (Time.time < awakeUntil) return;
        if (attackRoutine != null) return;
        Transform target = FindTarget();
        if (target == null) { SetMoving(false); return; }
        Vector3 delta = target.position - AttackPoint.position; delta.y = 0f;
        FaceDirection(delta);
        float targetReach = attackRange + GetTargetRadius(target);
        if (delta.sqrMagnitude > targetReach * targetReach)
        {
            transform.position += delta.normalized * moveSpeed * Time.deltaTime;
            SetMoving(true);
        }
        else
        {
            SetMoving(false);
            if (Time.time >= nextAttack)
            {
                attackRoutine = StartCoroutine(PlayAttackCombo());
            }
        }
    }

    private IEnumerator PlayAttackCombo()
    {
        if (attackStates == null || attackStates.Length < 4)
        {
            attackRoutine = null;
            yield break;
        }

        SetMoving(false);
        SetAttacking(true);
        Play(attackStates[0]);
        Transform comboTarget = FindTarget();
        if (comboTarget != null) FaceDirection(comboTarget.position - AttackPoint.position);
        for (int i = 0; i < 4; i++)
        {
            if (string.IsNullOrEmpty(attackStates[i])) break;
            int stateHash = Animator.StringToHash(attackStates[i]);
            float stateDeadline = Time.time + 2f;
            while (animator != null && animator.GetCurrentAnimatorStateInfo(0).fullPathHash != stateHash && Time.time < stateDeadline)
            {
                if (!IsValidTarget(comboTarget)) { EndAttack(); yield break; }
                yield return null;
            }
            if (!IsValidTarget(comboTarget)) { EndAttack(); yield break; }

            Transform target = comboTarget;
            float duration = 0.6f;
            if (animator != null)
            {
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash == stateHash) duration = Mathf.Max(0.05f, state.length);
            }

            float hitProgress = Mathf.Clamp01(hitTiming);
            if (animator != null)
            {
                while (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == stateHash &&
                       animator.GetCurrentAnimatorStateInfo(0).normalizedTime < hitProgress)
                {
                    if (!IsValidTarget(comboTarget)) { EndAttack(); yield break; }
                    yield return null;
                }
            }
            else if (hitProgress > 0f) yield return new WaitForSeconds(duration * hitProgress);

            if (!IsValidTarget(target)) { EndAttack(); yield break; }
            if (IsAlive && FlatDistanceFromAttackPoint(target.position) <=
                Mathf.Pow(attackRange + GetTargetRadius(target), 2f))
                ApplyDamage(target, i == 3 ? heavyAttackDamage : attackDamage);

            if (i < 3)
            {
                // Do not leave this strike until its animation has completed once.
                if (animator != null)
                {
                    while (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == stateHash &&
                           animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
                    {
                        if (!IsValidTarget(comboTarget)) { EndAttack(); yield break; }
                        yield return null;
                    }
                }
                else
                {
                    float remaining = duration * (1f - hitProgress);
                    if (remaining > 0f) yield return new WaitForSeconds(remaining);
                }
                // The generic "attack" trigger in yuan_shadow.controller always
                // routes to attack1. Triggering it here replays the first strike
                // before the requested next combo state, so select that state
                // directly for each follow-up strike.
                if (!IsValidTarget(comboTarget)) { EndAttack(); yield break; }
                Play(attackStates[i + 1]);
            }
            else if (IsAlive && animator != null && hasAttackingParameter)
            {
                while (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == stateHash &&
                       animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
                    yield return null;
                SetAttacking(false);
                SetMoving(false);
                int idleHash = Animator.StringToHash(idleState);
                float idleDeadline = Time.time + 1f;
                while (Time.time < idleDeadline &&
                       (animator.GetCurrentAnimatorStateInfo(0).fullPathHash != idleHash || animator.IsInTransition(0)))
                    yield return null;
                if (animator.GetCurrentAnimatorStateInfo(0).fullPathHash != idleHash)
                    Play(idleState);
            }
            else if (IsAlive)
            {
                float remaining = Mathf.Max(0f, duration * (1f - hitProgress));
                if (remaining > 0f) yield return new WaitForSeconds(remaining);
                SetAttacking(false);
                Play(idleState);
            }
        }

        if (IsAlive) { SetAttacking(false); SetMoving(false); }
        attackRoutine = null;
        // Start the cooldown after the complete four-hit sequence has returned
        // to idle, so a long combo cannot immediately restart attack3.
        nextAttack = Time.time + Mathf.Max(0f, attackInterval);
    }

    private void EndAttack()
    {
        attackRoutine = null;
        CurrentTarget = null;
        SetAttacking(false);
        SetMoving(false);
        Play(idleState);
        nextAttack = Time.time + Mathf.Max(0f, attackInterval);
    }

    private static bool IsValidTarget(Transform target)
    {
        if (target == null || !target.gameObject.activeInHierarchy) return false;
        var enemy = target.GetComponentInParent<EnemyStateHealth>();
        if (enemy != null)
        {
            if (!enemy.isActiveAndEnabled || enemy.IsFriendly || enemy.IsEntityDefeated) return false;
            return (enemy.BodyCanBeHit && enemy.Body != null && target == enemy.Body.transform) ||
                   (enemy.Entity != null && enemy.Entity.activeInHierarchy && target == enemy.Entity.transform);
        }
        var monster = target.GetComponentInParent<Monster32StateHealth>();
        if (monster != null)
        {
            if (!monster.isActiveAndEnabled || monster.IsFriendly || monster.IsEntityDefeated) return false;
            return (monster.BodyCanBeHit && monster.Body != null && target == monster.Body.transform) ||
                   (monster.Entity != null && monster.Entity.activeInHierarchy && target == monster.Entity.transform);
        }
        var small = target.GetComponentInParent<SmallMonsterCombat>();
        if (small != null) return small.isActiveAndEnabled && !small.IsDead;
        var boss = target.GetComponentInParent<Moster22BossController>();
        return boss != null && boss.isActiveAndEnabled && boss.CurrentHealth > 0;
    }

    private Transform FindTarget(bool allowShared = false)
    {
        bool Available(Transform candidate) => allowShared || NotClaimed(candidate);
        // Visible enemy bodies take priority, each companion chooses a different one.
        Monster32StateHealth[] advanced = FindObjectsByType<Monster32StateHealth>(FindObjectsSortMode.None);
        Transform bestBody = null; float bodyDistance = float.PositiveInfinity;
        foreach (var e in advanced) if (e != null && !e.IsFriendly && !e.IsEntityDefeated && e.BodyCanBeHit && e.Body != null && IsValidTarget(e.Body.transform) && Available(e.Body.transform))
        { float d = FlatDistance(e.Body.transform.position); if (d < bodyDistance) { bodyDistance = d; bestBody = e.Body.transform; } }
        if (bestBody != null) return CurrentTarget = bestBody;
        EnemyStateHealth[] enemies = FindObjectsByType<EnemyStateHealth>(FindObjectsSortMode.None);
        Transform best = null; float distance = float.PositiveInfinity;
        foreach (var e in enemies) if (e != null && !e.IsFriendly && !e.IsEntityDefeated && e.BodyCanBeHit && e.Body != null && IsValidTarget(e.Body.transform) && Available(e.Body.transform))
        { float d = FlatDistance(e.Body.transform.position); if (d < distance) { distance = d; best = e.Body.transform; } }
        if (best != null) return CurrentTarget = best;
        foreach (var e in enemies) if (e != null && e.Entity != null && IsValidTarget(e.Entity.transform) && Available(e.Entity.transform))
        { float d = FlatDistance(e.Entity.transform.position); if (d < distance) { distance = d; best = e.Entity.transform; } }
        foreach (var e in advanced) if (e != null && e.Entity != null && IsValidTarget(e.Entity.transform) && Available(e.Entity.transform))
        { float d = FlatDistance(e.Entity.transform.position); if (d < distance) { distance = d; best = e.Entity.transform; } }
        foreach (var e in FindObjectsByType<SmallMonsterCombat>(FindObjectsSortMode.None))
            if (e != null && IsValidTarget(e.transform) && Available(e.transform))
            { float d = FlatDistance(e.transform.position); if (d < distance) { distance = d; best = e.transform; } }
        foreach (var e in FindObjectsByType<Moster22BossController>(FindObjectsSortMode.None))
            if (e != null && IsValidTarget(e.transform) && Available(e.transform))
            { float d = FlatDistance(e.transform.position); if (d < distance) { distance = d; best = e.transform; } }
        if (best == null && !allowShared) return FindTarget(true);
        return CurrentTarget = best;
    }

    private bool NotClaimed(Transform candidate)
    {
        foreach (var c in FindObjectsByType<PlayerShadowCompanion>(FindObjectsSortMode.None))
            if (c != this && c.IsAlive && c.CurrentTarget == candidate) return false;
        return true;
    }
    private Transform CurrentTarget { get; set; }
    private float FlatDistance(Vector3 p) { p.y = transform.position.y; return (p - transform.position).sqrMagnitude; }
    private float FlatDistanceFromAttackPoint(Vector3 p) { p.y = AttackPoint.position.y; return (p - AttackPoint.position).sqrMagnitude; }
    private static float GetTargetRadius(Transform target)
    {
        var shadow = target.GetComponentInParent<PlayerShadowCompanion>();
        if (shadow != null) return shadow.HitRadius;
        var health = target.GetComponentInParent<EnemyStateHealth>();
        if (health != null) return 0.75f;
        var monster = target.GetComponentInParent<Monster32StateHealth>();
        if (monster != null) return 0.75f;
        var small = target.GetComponentInParent<SmallMonsterCombat>();
        if (small != null) return 0.65f;
        var boss = target.GetComponentInParent<Moster22BossController>();
        if (boss != null) return 1f;
        return 0f;
    }
    private void ApplyDamage(Transform target, int damage)
    {
        if (!IsValidTarget(target)) return;
        CurrentTarget = target;
        var h = target.GetComponentInParent<EnemyStateHealth>(); if (h != null) { h.TryReceivePlayerAttack(damage, AttackPoint.position, attackRange, transform.position, false); return; }
        var m = target.GetComponentInParent<Monster32StateHealth>(); if (m != null) { m.TryReceivePlayerAttack(damage, AttackPoint.position, attackRange, transform.position, false); return; }
        var small = target.GetComponentInParent<SmallMonsterCombat>(); if (small != null) { small.TryReceivePlayerAttack(damage, AttackPoint.position, attackRange, transform.position, false); return; }
        var boss = target.GetComponentInParent<Moster22BossController>(); if (boss != null) boss.TryReceivePlayerAttack(damage, AttackPoint.position, attackRange, transform.position);
    }
    private void FaceDirection(Vector3 direction)
    {
        if (Mathf.Abs(direction.x) < 0.001f) return;
        Vector3 scale = transform.localScale;
        float sign = (direction.x > 0f) == positiveScaleFacesRight ? 1f : -1f;
        scale.x = Mathf.Abs(scale.x) * sign;
        transform.localScale = scale;
    }
    private void Play(string state)
    {
        if (animator == null || string.IsNullOrEmpty(state)) return;
        int hash = Animator.StringToHash(state);
        if (!animator.HasState(0, hash)) return;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        if (current.fullPathHash == hash) return;
        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == hash) return;
        animator.Play(hash, 0, 0f);
    }

    private void SetMoving(bool moving)
    {
        if (animator == null || !animator.isActiveAndEnabled) return;
        if (hasMovingParameter)
        {
            animator.SetBool(movingParameterName, moving);
            return;
        }

        // Fallback for a controller without the expected locomotion bool.
        Play(moving ? moveState : idleState);
    }

    private void SetAttacking(bool attacking)
    {
        if (animator != null && animator.isActiveAndEnabled && hasAttackingParameter)
            animator.SetBool(attackingParameterName, attacking);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(AttackPoint.position, attackRange);
    }

    public void ReceiveDamage(int damage) { if (damage <= 0 || !IsAlive) return; health -= damage; if (health <= 0) { health = 0; recalled = true; Destroy(gameObject); } }
    public void Recall() { if (!IsAlive) return; recalled = true; Destroy(gameObject); }
}

