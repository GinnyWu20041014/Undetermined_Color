using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Moster22SoundEffect))]
[AddComponentMenu("Koto/Combat/Moster2-2 血量與攻擊控制")]
public sealed class Moster22BossController : MonoBehaviour
{
    private enum BossState { Idle, Charging, Dashing, DashFinishing, Braking, Dead }

    [Header("血量與攻擊")]
    [SerializeField, Min(1), InspectorName("Boss 最大血量")] private int maxHealth = 300;
    [SerializeField, Min(1), InspectorName("攻擊傷害")] private int attackDamage = 30;
    [SerializeField, Min(0.1f), InspectorName("攻擊範圍／衝刺長度")] private float dashLength = 8f;
    [SerializeField, Min(0.1f), InspectorName("直線攻擊寬度")] private float attackWidth = 2f;
    [SerializeField, Min(0f), InspectorName("攻擊後冷卻秒數")] private float attackCooldown = 2f;
    [SerializeField, Min(0.01f), InspectorName("衝刺速度")] private float dashSpeed = 12f;
    [SerializeField, Min(0f), InspectorName("玩家攻擊受擊範圍")] private float playerAttackHitRadius = 2f;
    [SerializeField, InspectorName("引導線顏色")] private Color guideColor = new Color(1f, 0.08f, 0.08f, 0.38f);
    [SerializeField, InspectorName("地板 Tag")] private string floorTag = "floor";
    [SerializeField, Min(0f), InspectorName("離地板表面高度")] private float guideSurfaceOffset = 0.04f;
    [SerializeField, Range(0f, 1f), InspectorName("預警線透明度")] private float guideTransparency = 0.35f;
    [SerializeField, Range(0.1f, 0.5f), InspectorName("頭尾漸變比例")] private float guideFadeFraction = 0.45f;
    [SerializeField, Min(0.2f), InspectorName("箭頭顯示長度")] private float guideLength = 2.5f;
    [SerializeField, Range(1, 8), InspectorName("箭頭數量")] private int arrowCount = 3;
    [SerializeField, Min(0.1f), InspectorName("箭頭循環速度")] private float arrowSpeed = 2f;
    [SerializeField, Range(0, 60), InspectorName("微粒數量")] private int guideParticleCount = 18;
    [SerializeField, Min(0.001f), InspectorName("微粒大小")] private float guideParticleSize = 0.025f;
    [SerializeField, Range(0f, 1f), InspectorName("微粒不透明度倍率")] private float guideParticleOpacity = 0.65f;

    private int currentHealth;
    private BossState state;
    private Moster22AnimationController animationController;
    private Moster22SoundEffect soundEffect;
    private MeshRenderer guide;
    private Vector3 attackDirection;
    private Vector3 dashStart;
    private Vector3 lockedTargetPosition;
    private float currentDashDistance;
    private float dashTravelled;
    private float nextAttackTime;
    private PlayerHealth player;
    private PlayerShadowCompanion shadowTarget;
    private bool hitPlayerThisDash;
    private Quaternion fixedRotation;
    private Mesh guideMesh;
    private Material guideMaterial;
    private float guideSurfaceY;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    private void Awake()
    {
        currentHealth = maxHealth;
        animationController = GetComponent<Moster22AnimationController>();
        soundEffect = GetComponent<Moster22SoundEffect>();
        if (soundEffect == null) soundEffect = gameObject.AddComponent<Moster22SoundEffect>();
        fixedRotation = transform.rotation;
        CreateGuide();
    }

    private void Update()
    {
        if (state == BossState.Dead) return;
        // 已開始的衝刺與收尾完整播放，待機時才檢查是否開始下一次攻擊。
        if (state == BossState.Idle && !EnemyProximityActivation.IsNear(this)) return;
        transform.rotation = fixedRotation;
        if (player == null || player.IsDead) player = FindPlayer();
        shadowTarget = FindNearestShadow();
        if (state == BossState.Idle && Time.time >= nextAttackTime && CurrentTargetTransform != null)
            BeginAttack();
        else if (state == BossState.Dashing) MoveCharge();

        if (state == BossState.Charging && animationController != null && animationController.IsChargeActive)
        {
            if (!guide.enabled) ShowGuide(true);
            UpdateGuideFill(animationController.ChargeProgress);
        }
    }

    private void BeginAttack()
    {
        Transform target = CurrentTargetTransform;
        if (target == null) return;
        dashStart = transform.position;
        lockedTargetPosition = target.position;
        attackDirection = lockedTargetPosition - dashStart;
        attackDirection.y = 0f;
        if (attackDirection.sqrMagnitude < 0.0001f) attackDirection = Vector3.right;
        else attackDirection.Normalize();
        if (animationController != null) animationController.FaceTarget(target);
        currentDashDistance = dashLength;
        lockedTargetPosition = dashStart + attackDirection * currentDashDistance;
        dashTravelled = 0f;
        hitPlayerThisDash = false;
        state = BossState.Charging;
        soundEffect.PlayRoar();
        ShowGuide(false);
        if (animationController != null) animationController.PlayCharge(FinishCharge);
        else FinishCharge();
    }

    private void FinishCharge()
    {
        if (state != BossState.Charging) return;
        UpdateGuideFill(1f);
        if (animationController != null) StartCoroutine(HideGuideAfterChargeFrame());
        else ShowGuide(false);
        if (animationController != null)
            animationController.PlayDashAttack(currentDashDistance / dashSpeed);
        state = BossState.Dashing;
        soundEffect.PlayAttack();
    }

    private IEnumerator HideGuideAfterChargeFrame()
    {
        yield return new WaitForEndOfFrame();
        ShowGuide(false);
    }

    private void MoveCharge()
    {
        float step = Mathf.Min(dashSpeed * Time.deltaTime, currentDashDistance - dashTravelled);
        Vector3 oldPosition = transform.position;
        transform.position += attackDirection * step;
        dashTravelled += step;
        Transform target = CurrentTargetTransform;
        if (!hitPlayerThisDash && target != null &&
            IsTargetContactedThisStep(oldPosition, step, target.position))
        {
            hitPlayerThisDash = true;
            if (shadowTarget != null)
                shadowTarget.TryReceiveEnemyAttack(attackDamage, transform.position, attackWidth * 0.5f, dashStart);
            else if (player != null && !player.IsDead && !player.TryReceiveEnemyAttack(attackDamage, transform.position, attackWidth * 0.5f, dashStart))
                player.ReceiveDamageOverTime(attackDamage);
        }
        if (dashTravelled >= currentDashDistance)
        {
            transform.position = lockedTargetPosition;
            EndDash();
        }
    }

    private bool IsPlayerInAttackLane(Vector3 position)
    {
        Vector3 offset = position - dashStart;
        offset.y = 0f;
        float forward = Vector3.Dot(offset, attackDirection);
        if (forward < 0f || forward > currentDashDistance + CurrentTargetRadius) return false;
        Vector3 sideDirection = new Vector3(-attackDirection.z, 0f, attackDirection.x);
        return Mathf.Abs(Vector3.Dot(offset, sideDirection)) <= attackWidth * 0.5f + CurrentTargetRadius;
    }

    private bool IsTargetContactedThisStep(Vector3 stepStart, float stepLength, Vector3 position)
    {
        Vector3 offset = position - stepStart;
        offset.y = 0f;
        float along = Vector3.Dot(offset, attackDirection);
        float side = Mathf.Abs(Vector3.Dot(offset, new Vector3(-attackDirection.z, 0f, attackDirection.x)));
        float radius = CurrentTargetRadius;
        return along >= -radius && along <= stepLength + radius &&
               side <= attackWidth * 0.5f + radius && IsPlayerInAttackLane(position);
    }

    private void EndDash()
    {
        state = BossState.DashFinishing;
        StartCoroutine(BrakeThenIdle());
    }

    private IEnumerator BrakeThenIdle()
    {
        while (animationController != null && !animationController.IsDashAttackComplete)
            yield return null;
        if (state != BossState.DashFinishing) yield break;
        soundEffect.StopPhase();
        if (animationController != null) animationController.PlayBrake();
        state = BossState.Braking;
        while (animationController != null && !animationController.IsBrakeAnimationComplete)
            yield return null;
        if (state == BossState.Braking)
        {
            nextAttackTime = Time.time + attackCooldown;
            state = BossState.Idle;
            if (animationController != null) animationController.PlayIdle();
            soundEffect.PlayIdle();
        }
    }

    public bool TryReceivePlayerAttack(int damage, Vector3 attackPosition, float playerAttackRange, Vector3? attackerPosition = null)
    {
        if (state == BossState.Dead || damage <= 0) return false;
        Vector3 offset = transform.position - attackPosition;
        offset.y = 0f;
        float reach = playerAttackRange + playerAttackHitRadius;
        if (offset.sqrMagnitude > reach * reach) return false;
        int actualDamage = Mathf.Min(currentHealth, damage);
        currentHealth = Mathf.Max(0, currentHealth - damage);
        AttackFeedbackController.NotifyBossHit(gameObject, actualDamage);
        if (currentHealth == 0)
        {
            state = BossState.Dead;
            soundEffect.PlayDeath();
            ShowGuide(false);
            StartCoroutine(DeactivateAfterHit());
        }
        return true;
    }

    private IEnumerator DeactivateAfterHit()
    {
        // 保留最後一擊的閃白時間。
        yield return new WaitForSecondsRealtime(0.1f);
        gameObject.SetActive(false);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector3 previous = transform.position + Vector3.right * playerAttackHitRadius;
        for (int i = 1; i <= 48; i++)
        {
            float angle = i * Mathf.PI * 2f / 48f;
            Vector3 next = transform.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * playerAttackHitRadius;
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }

    private Transform CurrentTargetTransform => shadowTarget != null && shadowTarget.IsAlive
        ? shadowTarget.transform
        : player != null && !player.IsDead ? player.transform : null;

    private float CurrentTargetRadius => shadowTarget != null && shadowTarget.IsAlive
        ? shadowTarget.HitRadius
        : player != null ? player.HitRadius : 0f;

    private PlayerShadowCompanion FindNearestShadow()
    {
        PlayerShadowCompanion nearest = null;
        float distance = float.PositiveInfinity;
        foreach (PlayerShadowCompanion candidate in EnemyProximityActivation.GetShadows())
        {
            if (candidate == null || !candidate.IsAlive || candidate.gameObject.scene != gameObject.scene) continue;
            Vector3 offset = candidate.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude < distance) { distance = offset.sqrMagnitude; nearest = candidate; }
        }
        return nearest;
    }

    private PlayerHealth FindPlayer()
    {
        foreach (PlayerHealth candidate in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
            if (candidate != null && !candidate.IsDead) return candidate;
        return null;
    }

    private void CreateGuide()
    {
        var go = new GameObject("Boss direction arrows");
        go.transform.SetParent(transform, false);
        var filter = go.AddComponent<MeshFilter>();
        guideMesh = new Mesh { name = "Animated direction arrows" };
        guideMesh.MarkDynamic();
        filter.sharedMesh = guideMesh;
        guide = go.AddComponent<MeshRenderer>();
        guideMaterial = new Material(Shader.Find("Sprites/Default"));
        guide.sharedMaterial = guideMaterial;
        var sprites = GetComponentsInChildren<SpriteRenderer>(true);
        if (sprites.Length > 0) guide.sortingLayerID = sprites[0].sortingLayerID;
        guide.sortingOrder = short.MinValue;
        guide.enabled = false;
    }

    private void ShowGuide(bool visible)
    {
        if (guide == null) return;
        guide.enabled = visible;
        if (!visible) return;
        Vector3 start = dashStart;
        if (TryGetFloorHeight(start, out float floorHeight))
            start.y = floorHeight + guideSurfaceOffset;
        else start.y += guideSurfaceOffset;
        guideSurfaceY = start.y;
        UpdateGuideFill(0);
    }

    // 短距離折角箭頭沿攻擊方向循環，區段兩端逐漸透明。
    private void UpdateGuideFill(float progress)
    {
        if (guide == null || !guide.enabled) return;
        float length = Mathf.Min(guideLength, currentDashDistance);
        if (length <= 0) return;
        float spacing = length / Mathf.Max(1, arrowCount);
        float phase = Mathf.Repeat(Time.time * arrowSpeed, spacing);
        Vector3 side = new Vector3(-attackDirection.z, 0, attackDirection.x);
        var vertices = new System.Collections.Generic.List<Vector3>();
        var triangles = new System.Collections.Generic.List<int>();
        var colors = new System.Collections.Generic.List<Color>();
        for (int i = -2; i <= arrowCount + 1; i++)
        {
            float center = i * spacing + phase;
            // 兩臂從原本攻擊寬度的外側收向中央尖端。
            for (int arm = -1; arm <= 1; arm += 2)
            {
                int first = vertices.Count;
                const int sections = 8;
                for (int j = 0; j <= sections; j++)
                {
                    float t = j / (float)sections;
                    float lateral = arm * attackWidth * 0.5f * (1f - t);
                    float forward = center + Mathf.Lerp(-0.42f, 0.42f, t) * spacing;
                    AddGuideVertex(vertices, colors, side, lateral, forward - spacing * 0.42f, length);
                    AddGuideVertex(vertices, colors, side, lateral, forward, length);
                    if (j == 0) continue;
                    int v = first + j * 2;
                    triangles.AddRange(new[] { v-2, v-1, v, v-1, v+1, v });
                }
            }
        }
        AddGuideParticles(vertices, triangles, colors, side, length);
        guideMesh.Clear();
        guideMesh.SetVertices(vertices);
        guideMesh.SetTriangles(triangles, 0);
        guideMesh.SetColors(colors);
        guideMesh.RecalculateBounds();
    }

    private void AddGuideParticles(System.Collections.Generic.List<Vector3> vertices,
        System.Collections.Generic.List<int> triangles, System.Collections.Generic.List<Color> colors,
        Vector3 side, float length)
    {
        for (int i = 0; i < guideParticleCount; i++)
        {
            float seed = Mathf.Repeat(Mathf.Sin((i + 1) * 78.233f) * 43758.5453f, 1f);
            float lateralSeed = Mathf.Repeat(Mathf.Sin((i + 1) * 19.719f) * 24634.6345f, 1f);
            float life = Mathf.Repeat(Time.time * (0.45f + seed * 0.3f) + seed * 7.3f, 1f);
            float forward = Mathf.Repeat(seed * length + life * length * 0.22f, length);
            float lateral = (lateralSeed - 0.5f) * attackWidth * (0.7f + life * 0.4f);
            Vector3 center = dashStart + attackDirection * forward + side * lateral;
            center.y = guideSurfaceY + 0.012f;
            float edge = Mathf.Clamp01(Mathf.Min(forward, length - forward) / (length * guideFadeFraction));
            float alpha = Mathf.Sin(life * Mathf.PI) * edge * guideTransparency * guideParticleOpacity;
            float size = guideParticleSize * (0.55f + seed * 0.45f) * Mathf.Sin(life * Mathf.PI);
            int first = vertices.Count;
            vertices.Add(guide.transform.InverseTransformPoint(center + attackDirection * size));
            vertices.Add(guide.transform.InverseTransformPoint(center + side * size * 0.65f));
            vertices.Add(guide.transform.InverseTransformPoint(center - attackDirection * size));
            vertices.Add(guide.transform.InverseTransformPoint(center - side * size * 0.65f));
            triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            Color color = guideColor;
            color.a = alpha;
            for (int j = 0; j < 4; j++) colors.Add(color);
        }
    }

    private void AddGuideVertex(System.Collections.Generic.List<Vector3> vertices,
        System.Collections.Generic.List<Color> colors, Vector3 side, float lateral, float forward,
        float length)
    {
        float distance = Mathf.Clamp(forward, 0, length);
        Vector3 world = dashStart + attackDirection * distance + side * lateral;
        world.y = guideSurfaceY + 0.006f;
        vertices.Add(guide.transform.InverseTransformPoint(world));
        float fade = Mathf.SmoothStep(0, 1, Mathf.Clamp01(Mathf.Min(distance, length - distance) / (length * guideFadeFraction)));
        Color color = guideColor;
        color.a = guideTransparency * fade;
        colors.Add(color);
    }

    private void OnDestroy()
    {
        if (guideMesh != null) Destroy(guideMesh);
        if (guideMaterial != null) Destroy(guideMaterial);
    }

    private bool TryGetFloorHeight(Vector3 position, out float height)
    {
        height = 0f;
        if (string.IsNullOrWhiteSpace(floorTag)) return false;

        GameObject[] floors;
        try
        {
            floors = GameObject.FindGameObjectsWithTag(floorTag);
        }
        catch (UnityException)
        {
            return false;
        }

        float bestDistance = float.PositiveInfinity;
        bool found = false;
        foreach (GameObject floor in floors)
        {
            Renderer[] renderers = floor.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer floorRenderer in renderers)
            {
                Bounds bounds = floorRenderer.bounds;
                float closestX = Mathf.Clamp(position.x, bounds.min.x, bounds.max.x);
                float closestZ = Mathf.Clamp(position.z, bounds.min.z, bounds.max.z);
                float dx = position.x - closestX;
                float dz = position.z - closestZ;
                float distance = dx * dx + dz * dz;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                height = bounds.max.y;
                found = true;
            }
        }
        return found;
    }
}
