using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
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

    private int currentHealth;
    private BossState state;
    private Moster22AnimationController animationController;
    private LineRenderer guide;
    private Vector3 attackDirection;
    private Vector3 dashStart;
    private Vector3 lockedTargetPosition;
    private float currentDashDistance;
    private float dashTravelled;
    private float nextAttackTime;
    private PlayerHealth player;
    private bool hitPlayerThisDash;
    private Quaternion fixedRotation;
    private MeshFilter fillMeshFilter;
    private Mesh fillMesh;
    private Material guideMaterial;
    private Material fillMaterial;
    private float guideSurfaceY;

    public int CurrentHealth => currentHealth;
    public int MaxHealth => maxHealth;

    private void Awake()
    {
        currentHealth = maxHealth;
        animationController = GetComponent<Moster22AnimationController>();
        fixedRotation = transform.rotation;
        CreateGuide();
    }

    private void Update()
    {
        if (state == BossState.Dead) return;
        transform.rotation = fixedRotation;
        if (player == null || player.IsDead) player = FindPlayer();
        if (state == BossState.Idle && Time.time >= nextAttackTime && player != null && !player.IsDead)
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
        dashStart = transform.position;
        lockedTargetPosition = player.transform.position;
        attackDirection = lockedTargetPosition - dashStart;
        attackDirection.y = 0f;
        if (attackDirection.sqrMagnitude < 0.0001f) attackDirection = Vector3.right;
        else attackDirection.Normalize();
        currentDashDistance = dashLength;
        lockedTargetPosition = dashStart + attackDirection * currentDashDistance;
        dashTravelled = 0f;
        hitPlayerThisDash = false;
        state = BossState.Charging;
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
        if (!hitPlayerThisDash && player != null && !player.IsDead &&
            IsPlayerContactedThisStep(oldPosition, step, player.transform.position))
        {
            hitPlayerThisDash = true;
            if (!player.TryReceiveEnemyAttack(attackDamage, transform.position, attackWidth * 0.5f, dashStart))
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
        if (forward < 0f || forward > currentDashDistance + player.HitRadius) return false;
        Vector3 sideDirection = new Vector3(-attackDirection.z, 0f, attackDirection.x);
        return Mathf.Abs(Vector3.Dot(offset, sideDirection)) <= attackWidth * 0.5f + player.HitRadius;
    }

    private bool IsPlayerContactedThisStep(Vector3 stepStart, float stepLength, Vector3 position)
    {
        Vector3 offset = position - stepStart;
        offset.y = 0f;
        float along = Vector3.Dot(offset, attackDirection);
        float side = Mathf.Abs(Vector3.Dot(offset, new Vector3(-attackDirection.z, 0f, attackDirection.x)));
        float radius = player.HitRadius;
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
        if (animationController != null) animationController.PlayBrake();
        state = BossState.Braking;
        while (animationController != null && !animationController.IsBrakeAnimationComplete)
            yield return null;
        yield return new WaitForSeconds(0.2f);
        if (state == BossState.Braking)
        {
            nextAttackTime = Time.time + attackCooldown;
            state = BossState.Idle;
            if (animationController != null) animationController.PlayIdle();
        }
    }

    public bool TryReceivePlayerAttack(int damage, Vector3 attackPosition, float playerAttackRange, Vector3? attackerPosition = null)
    {
        if (state == BossState.Dead || damage <= 0) return false;
        Vector3 offset = transform.position - attackPosition;
        offset.y = 0f;
        float reach = playerAttackRange + playerAttackHitRadius;
        if (offset.sqrMagnitude > reach * reach) return false;
        currentHealth = Mathf.Max(0, currentHealth - damage);
        if (currentHealth == 0)
        {
            state = BossState.Dead;
            ShowGuide(false);
            gameObject.SetActive(false);
        }
        return true;
    }

    private PlayerHealth FindPlayer()
    {
        foreach (PlayerHealth candidate in FindObjectsByType<PlayerHealth>(FindObjectsSortMode.None))
            if (candidate != null && !candidate.IsDead) return candidate;
        return null;
    }

    private void CreateGuide()
    {
        GameObject guideObject = new GameObject("Boss attack guide");
        guideObject.transform.SetParent(transform, false);
        guide = guideObject.AddComponent<LineRenderer>();
        guide.useWorldSpace = true;
        guide.positionCount = 5;
        guide.startWidth = guide.endWidth = 0.035f;
        guideMaterial = new Material(Shader.Find("Sprites/Default"));
        guide.material = guideMaterial;
        Color translucentGuideColor = guideColor;
        translucentGuideColor.a = guideTransparency;
        guide.startColor = guide.endColor = translucentGuideColor;
        SpriteRenderer[] bossSprites = GetComponentsInChildren<SpriteRenderer>(true);
        int spriteSortingOrder = 0;
        if (bossSprites.Length > 0)
        {
            guide.sortingLayerID = bossSprites[0].sortingLayerID;
            spriteSortingOrder = bossSprites[0].sortingOrder;
            for (int i = 1; i < bossSprites.Length; i++)
                if (bossSprites[i].sortingLayerID == guide.sortingLayerID)
                    spriteSortingOrder = Mathf.Min(spriteSortingOrder, bossSprites[i].sortingOrder);
        }
        guide.sortingOrder = spriteSortingOrder - 1;
        guide.enabled = false;

        GameObject fillObject = new GameObject("Charge warning fill");
        fillObject.transform.SetParent(transform, false);
        fillMeshFilter = fillObject.AddComponent<MeshFilter>();
        fillMesh = new Mesh { name = "Boss charge warning fill" };
        fillMesh.MarkDynamic();
        fillMeshFilter.sharedMesh = fillMesh;
        MeshRenderer fillRenderer = fillObject.AddComponent<MeshRenderer>();
        fillMaterial = new Material(Shader.Find("Sprites/Default"));
        fillRenderer.sharedMaterial = fillMaterial;
        fillRenderer.sortingLayerID = guide.sortingLayerID;
        fillRenderer.sortingOrder = spriteSortingOrder - 2;
        fillObject.SetActive(false);
    }

    private void ShowGuide(bool visible)
    {
        if (guide == null) return;
        guide.enabled = visible;
        if (!visible)
        {
            if (fillMeshFilter != null) fillMeshFilter.gameObject.SetActive(false);
            return;
        }
        Vector3 start = dashStart;
        if (TryGetFloorHeight(dashStart, out float floorHeight))
            start.y = floorHeight + guideSurfaceOffset;
        else
            start.y += guideSurfaceOffset;
        guideSurfaceY = start.y;
        Vector3 end = start + attackDirection * currentDashDistance;
        Vector3 side = new Vector3(-attackDirection.z, 0f, attackDirection.x) * attackWidth * 0.5f;
        guide.SetPosition(0, start - side);
        guide.SetPosition(1, start + side);
        guide.SetPosition(2, end + side);
        guide.SetPosition(3, end - side);
        guide.SetPosition(4, start - side);

        Color translucentGuideColor = guideColor;
        translucentGuideColor.a = guideTransparency;
        guide.startColor = guide.endColor = translucentGuideColor;
        if (guideMaterial != null) guideMaterial.color = translucentGuideColor;
        if (fillMaterial != null) fillMaterial.color = translucentGuideColor;
        UpdateGuideFill(0f);
    }

    private void UpdateGuideFill(float progress)
    {
        if (fillMeshFilter == null || fillMesh == null) return;
        progress = Mathf.Clamp01(progress);
        if (progress <= 0f || !guide.enabled)
        {
            fillMeshFilter.gameObject.SetActive(false);
            return;
        }

        Vector3 start = dashStart;
        start.y = guideSurfaceY + 0.006f;
        Vector3 frontier = start + attackDirection * (currentDashDistance * progress);
        Vector3 side = new Vector3(-attackDirection.z, 0f, attackDirection.x) * attackWidth * 0.5f;
        Vector3[] vertices =
        {
            transform.InverseTransformPoint(start - side),
            transform.InverseTransformPoint(start + side),
            transform.InverseTransformPoint(frontier + side),
            transform.InverseTransformPoint(frontier - side)
        };
        fillMesh.Clear();
        fillMesh.vertices = vertices;
        fillMesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        fillMesh.RecalculateNormals();
        fillMesh.RecalculateBounds();
        fillMeshFilter.gameObject.SetActive(true);
    }

    private void OnDestroy()
    {
        if (fillMesh != null) Destroy(fillMesh);
        if (guideMaterial != null) Destroy(guideMaterial);
        if (fillMaterial != null) Destroy(fillMaterial);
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
