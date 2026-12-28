using System.Collections.Generic;
using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [Header("移動設定")]
    public float moveSpeed = 5f;
    public float ThornSpeedMultiplier { get; set; } = 1f;
    private readonly Dictionary<MovingRainHazard, float> rainSlows = new Dictionary<MovingRainHazard, float>();

    public void SetRainSlow(MovingRainHazard source, float multiplier)
    {
        if (multiplier < 1f) rainSlows[source] = Mathf.Clamp01(multiplier);
        else rainSlows.Remove(source);
    }

    [Header("受擊擊退")]
    [SerializeField, Min(0f)] private float knockbackDistance = 0.8f;
    [SerializeField, Min(0.01f)] private float knockbackDuration = 0.2f;
    private Vector3 knockbackDirection;
    private float knockbackElapsed;
    private bool isKnockedBack;

    [Header("閃避")]
    [SerializeField, Min(0.01f)] private float dodgeDuration = 0.3f;
    [SerializeField, Min(0f)] private float dodgeSpeed = 12f;
    [SerializeField, Min(0f)] private float dodgeCooldown = 0.6f;
    private Vector3 dodgeDirection;
    private float dodgeRemaining;
    private float nextDodgeTime;
    private int facingSign = -1;
    public bool IsDodging => enabled && dodgeRemaining > 0f;
    public bool IsForwardDodge { get; private set; }
    public float DodgeProgress => 1f - Mathf.Clamp01(dodgeRemaining / Mathf.Max(0.01f, dodgeDuration));

    [Header("組件連結 (不填會自動抓)")]
    public Rigidbody rb;
    public Animator animator;

    [Tooltip("移動方向參考的攝影機；未指定時自動使用標記為 MainCamera 的攝影機。")]
    [SerializeField] private Camera movementCamera;

    [Tooltip("舊角色 Animator 的移動 Bool 參數；Animator 沒有此參數時會略過，由獨立動畫腳本控制。")]
    [SerializeField] private string movingAnimationParameter = "is walking";

    private Vector3 movement;
    private bool isFacingRight = false;
    private bool hasMovingAnimationParameter;
    /// <summary>供玩家動畫腳本讀取目前是否有移動輸入。</summary>
    public bool IsMoving => enabled && movement.sqrMagnitude > 0.0001f;

    void Start()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (animator == null) animator = GetComponent<Animator>();
        hasMovingAnimationParameter = HasBoolParameter(animator, movingAnimationParameter);

        if (rb != null)
        {
            rb.freezeRotation = true;
        }
    }

    void Update()
    {
        // 1. 移動輸入 (WASD / 方向鍵)
        float moveX = Input.GetAxisRaw("Horizontal");
        float moveZ = Input.GetAxisRaw("Vertical");
        movement = GetCameraRelativeMovement(moveX, moveZ);

        if (Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift))
            TryDodge();

        // 2. 保留舊角色動畫；yuan 沒有 is walking，因此會交由獨立動畫腳本控制。
        if (hasMovingAnimationParameter)
        {
            animator.SetBool(movingAnimationParameter, IsMoving);
        }

        // 3. 左右轉向翻轉
        if (moveX > 0 && !isFacingRight)
        {
            Flip();
        }
        else if (moveX < 0 && isFacingRight)
        {
            Flip();
        }
    }

    void FixedUpdate()
    {
        if (rb == null) return;

        if (IsDodging && !isKnockedBack)
        {
            Vector3 velocity = dodgeDirection * dodgeSpeed;
            rb.linearVelocity = new Vector3(velocity.x, rb.linearVelocity.y, velocity.z);
            dodgeRemaining = Mathf.Max(0f, dodgeRemaining - Time.fixedDeltaTime);
            return;
        }

        // 進行物理平滑移動 (保留原本 Y 軸速度以維持自然重力/貼地)
        float rainMultiplier = 1f;
        foreach (float multiplier in rainSlows.Values)
            rainMultiplier = Mathf.Min(rainMultiplier, multiplier);
        Vector3 targetVelocity = movement * moveSpeed * Mathf.Clamp01(ThornSpeedMultiplier) * rainMultiplier;
        if (isKnockedBack)
        {
            float duration = Mathf.Max(0.01f, knockbackDuration);
            float before = Mathf.Clamp01(knockbackElapsed / duration);
            knockbackElapsed += Time.fixedDeltaTime;
            float after = Mathf.Clamp01(knockbackElapsed / duration);
            float distance = knockbackDistance * ((1f - before) * (1f - before) - (1f - after) * (1f - after));
            targetVelocity = knockbackDirection * (distance / Time.fixedDeltaTime);
            isKnockedBack = after < 1f;
        }
        rb.linearVelocity = new Vector3(targetVelocity.x, rb.linearVelocity.y, targetVelocity.z);
    }

    private void OnCollisionStay(Collision collision)
    {
        if (rb == null || rb.isKinematic || rb.linearVelocity.y <= 0f) return;
        // 側牆碰撞可能將水平速度轉成向上速度，避免角色沿建築爬升。
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 normal = collision.GetContact(i).normal;
            if (Mathf.Abs(normal.y) >= 0.65f) continue;
            Vector3 velocity = rb.linearVelocity;
            velocity.y = 0f;
            rb.linearVelocity = velocity;
            return;
        }
    }

    public void ApplyKnockback(Vector3 attackerPosition)
    {
        dodgeRemaining = 0f;
        knockbackDirection = Vector3.ProjectOnPlane(transform.position - attackerPosition, Vector3.up).normalized;
        if (knockbackDirection.sqrMagnitude < 0.0001f) knockbackDirection = Vector3.back;
        knockbackElapsed = 0f;
        isKnockedBack = knockbackDistance > 0f;
    }

    private void OnDisable()
    {
        ThornSpeedMultiplier = 1f;
        rainSlows.Clear();
        isKnockedBack = false;
        dodgeRemaining = 0f;
        movement = Vector3.zero;
        if (rb != null && !rb.isKinematic)
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
    }

    private Vector3 GetCameraRelativeMovement(float horizontal, float vertical)
    {
        if (movementCamera == null)
        {
            movementCamera = Camera.main;
        }

        // 沒有攝影機時維持世界座標移動，避免角色無法操作。
        if (movementCamera == null)
        {
            return new Vector3(horizontal, 0f, vertical).normalized;
        }

        // 將攝影機前方向投影至玩家移動的 XZ 地面，不讓俯角影響速度或高度。
        Transform cameraTransform = movementCamera.transform;
        Vector3 forward = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
        {
            // 攝影機垂直俯視時，以畫面上方作為前進方向。
            forward = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
        }

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        return (right * horizontal + forward * vertical).normalized;
    }

    void Flip()
    {
        isFacingRight = !isFacingRight;
        facingSign = isFacingRight ? 1 : -1;
        Vector3 currentScale = transform.localScale;
        currentScale.x *= -1f;
        transform.localScale = currentScale;
    }

    private void TryDodge()
    {
        if (rb == null || isKnockedBack || IsDodging || Time.time < nextDodgeTime) return;
        IsForwardDodge = movement.sqrMagnitude > 0.0001f;
        if (IsForwardDodge)
            dodgeDirection = movement.normalized;
        else
            dodgeDirection = GetCameraRelativeMovement(-facingSign, 0f);
        dodgeRemaining = dodgeDuration;
        nextDodgeTime = Time.time + dodgeDuration + dodgeCooldown;
    }

    private static bool HasBoolParameter(Animator targetAnimator, string parameterName)
    {
        if (targetAnimator == null || targetAnimator.runtimeAnimatorController == null ||
            string.IsNullOrWhiteSpace(parameterName))
        {
            return false;
        }

        foreach (AnimatorControllerParameter parameter in targetAnimator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool && parameter.name == parameterName)
            {
                return true;
            }
        }

        return false;
    }
}
