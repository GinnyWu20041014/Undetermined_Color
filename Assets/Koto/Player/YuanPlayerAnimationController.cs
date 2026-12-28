using UnityEngine;

/// <summary>
/// 將 yuan Animator 的待機、移動、攻擊與死亡動畫連接至現有玩家系統。
/// 本元件只負責動畫，不處理移動、生命或輸入。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
[AddComponentMenu("Koto/Player/Yuan 玩家動畫控制")]
public sealed class YuanPlayerAnimationController : MonoBehaviour
{
    [Header("功能連結")]
    [InspectorName("Yuan 動畫控制器")]
    [Tooltip("放入 yuan 物件上的 Animator；未指定時會自動尋找。")]
    [SerializeField] private Animator yuanAnimator = null;

    [InspectorName("玩家移動腳本")]
    [Tooltip("放入控制此角色的 PlayerMovement；未指定時會自動尋找父物件與子物件。")]
    [SerializeField] private PlayerMovement playerMovement = null;

    [InspectorName("玩家生命腳本")]
    [Tooltip("放入控制此角色生命的 PlayerHealth；未指定時會自動尋找父物件與子物件。")]
    [SerializeField] private PlayerHealth playerHealth = null;

    [InspectorName("玩家攻擊腳本")]
    [SerializeField] private PlayerAttack playerAttack = null;

    [Header("攻擊動畫")]
    [InspectorName("攻擊動畫狀態名称")]
    [SerializeField] private string attackStateName = "Base Layer.attack1";
    [InspectorName("第二段攻擊動畫狀態名稱")]
    [SerializeField] private string secondAttackStateName = "Base Layer.attack2";
    [InspectorName("第三段攻擊動畫狀態名稱")]
    [SerializeField] private string thirdAttackStateName = "Base Layer.attack3";
    [InspectorName("連段輸入時間（秒）")]
    [SerializeField, Min(0f)] private float attackComboInputWindow = 5f;
    private PlayerAttack subscribedAttack;
    private PlayerHealth subscribedHealth;
    [Header("受擊動畫")]
    [InspectorName("受擊動畫狀態名稱")]
    [SerializeField] private string hitStateName = "Base Layer.hit yuan";
    private bool isPlayingHit;
    private bool isPlayingAttack;
    private int queuedAttackCount;
    private int attackStartedFrame;
    private int nextAttackIndex;
    private float comboInputDeadline;
    private int lastAttackRequestFrame = -1;
    private int lastAttackPlaybackFrame = -1;
    public int LastRequestedAttackIndex { get; private set; }

    public Animator BodyAnimator => yuanAnimator;

    public void ShowTutorialIdle()
    {
        if (yuanAnimator == null) return;
        int state = Animator.StringToHash(idleStateName);
        if (yuanAnimator.HasState(0, state))
        {
            yuanAnimator.Play(state, 0, 0f);
            yuanAnimator.Update(0f);
        }
    }

    private void OnEnable()
    {
        BindAttack();
        BindHealth();
    }

    private void BindHealth()
    {
        ResolveReferences();
        if (subscribedHealth != null) subscribedHealth.DamageReceived -= PlayHitAnimation;
        subscribedHealth = playerHealth;
        if (subscribedHealth != null) subscribedHealth.DamageReceived += PlayHitAnimation;
    }

    private void PlayHitAnimation(int damage)
    {
        if (damage <= 0 || yuanAnimator == null || !yuanAnimator.isActiveAndEnabled ||
            (playerHealth != null && playerHealth.IsDead)) return;
        int hash = Animator.StringToHash(hitStateName);
        if (!yuanAnimator.HasState(0, hash))
        {
            Debug.LogWarning($"【Yuan 動畫】找不到受擊狀態「{hitStateName}」。", this);
            return;
        }
        isPlayingAttack = false;
        queuedAttackCount = 0;
        hasMovementState = false;
        isPlayingHit = true;
        yuanAnimator.Play(hash, 0, 0f);
    }

    private void BindAttack()
    {
        ResolveReferences();
        if (subscribedAttack != null) subscribedAttack.AttackAnimationRequested -= PlayAttackAnimation;
        subscribedAttack = playerAttack;
        if (subscribedAttack != null) subscribedAttack.AttackAnimationRequested += PlayAttackAnimation;
    }

    private void OnDisable()
    {
        if (dodgeRotationApplied && dodgeSprite != null)
            dodgeSprite.transform.localRotation = dodgeBaseRotation;
        dodgeRotationApplied = false;
        wasDodging = false;
        if (subscribedAttack != null) subscribedAttack.AttackAnimationRequested -= PlayAttackAnimation;
        subscribedAttack = null;
        if (subscribedHealth != null) subscribedHealth.DamageReceived -= PlayHitAnimation;
        subscribedHealth = null;
        isPlayingAttack = false;
        isPlayingHit = false;
        queuedAttackCount = 0;
        hasMovementState = false;
    }

    public void PlayAttackAnimation()
    {
        if ((playerMovement != null && playerMovement.IsDodging) || yuanAnimator == null || !yuanAnimator.isActiveAndEnabled ||
            (playerHealth != null && playerHealth.IsDead)) return;

        // A duplicated event subscription or multiple input callbacks in one frame
        // must not restart the current strike or enqueue an unintended extra strike.
        if (lastAttackRequestFrame == Time.frameCount) return;
        lastAttackRequestFrame = Time.frameCount;

        // Buffer up to the remaining two strikes in the three-part combo.
        if (isPlayingAttack)
        {
            LastRequestedAttackIndex = (nextAttackIndex + queuedAttackCount) % 3;
            queuedAttackCount = Mathf.Min(2, queuedAttackCount + 1);
            return;
        }
        if (nextAttackIndex > 0 && Time.time > comboInputDeadline) nextAttackIndex = 0;

        string stateName = GetAttackStateName(nextAttackIndex);
        if (string.IsNullOrWhiteSpace(stateName)) return;
        int hash = Animator.StringToHash(stateName);
        if (!yuanAnimator.HasState(0, hash))
        {
            Debug.LogWarning($"【Yuan 動畫】找不到攻擊狀態「{stateName}」。", this);
            return;
        }
        if (lastAttackPlaybackFrame == Time.frameCount) return;
        TrySetBool(movingParameterName, false);
        // Attack states are started directly below. Clear the legacy state-machine
        // trigger so it cannot route back into attack1 and restart the same strike.
        if (HasParameter("attack1", AnimatorControllerParameterType.Trigger))
            yuanAnimator.ResetTrigger("attack1");
        yuanAnimator.Play(hash, 0, 0f);
        lastAttackPlaybackFrame = Time.frameCount;
        LastRequestedAttackIndex = nextAttackIndex;
        isPlayingAttack = true;
        attackStartedFrame = Time.frameCount;
        nextAttackIndex = (nextAttackIndex + 1) % 3;
        hasMovementState = false;
    }

    private string GetAttackStateName(int index)
    {
        switch (index)
        {
            case 1: return secondAttackStateName;
            case 2: return thirdAttackStateName;
            default: return attackStateName;
        }
    }

    [Header("Animator 參數名稱")]
    [InspectorName("移動參數名稱")]
    [Tooltip("yuan Animator 內控制待機與走路的 Bool 參數。")]
    [SerializeField] private string movingParameterName = "isMoving";

    [InspectorName("死亡參數名稱")]
    [Tooltip("yuan Animator 內播放死亡動畫的 Trigger 參數。")]
    [SerializeField] private string deathParameterName = "Die";

    [Header("備用動畫狀態名稱")]
    [InspectorName("待機動畫狀態名稱")]
    [Tooltip("移動參數不存在或玩家復活時使用的完整 Animator 狀態名稱。")]
    [SerializeField] private string idleStateName = "Base Layer.stand";

    private const string RunStateName = "Base Layer.run";

    [InspectorName("死亡動畫狀態名稱")]
    [Tooltip("死亡 Trigger 不存在時使用的完整 Animator 狀態名稱。")]
    [SerializeField] private string deathStateName = "Base Layer.die yuan";

    private bool wasDead;
    private bool hasMovementState;
    private bool lastMoving;

    [Header("閃避動畫")]
    [SerializeField, InspectorName("前閃避狀態名稱")] private string frontDodgeState = "Base Layer.frontduck";
    [SerializeField, InspectorName("後閃避狀態名稱")] private string backDodgeState = "Base Layer.backduck";
    [SerializeField, Range(0f, 60f), InspectorName("無閃避動畫時的傾斜角度")] private float dodgeTilt = 25f;
    private SpriteRenderer dodgeSprite;
    private Quaternion dodgeBaseRotation;
    private bool wasDodging;
    private bool usedDodgeState;
    private bool dodgeRotationApplied;

    private void Awake()
    {
        ResolveReferences();
        dodgeSprite = yuanAnimator != null ? yuanAnimator.GetComponentInChildren<SpriteRenderer>() : null;
        if (dodgeSprite != null) dodgeBaseRotation = dodgeSprite.transform.localRotation;
    }

    private void Start()
    {
        BindAttack();
        wasDead = playerHealth != null && playerHealth.IsDead;

        if (wasDead)
        {
            PlayDeathAnimation();
        }
        else
        {
            UpdateMovementAnimation(true);
        }
    }

    private void Update()
    {
        if (yuanAnimator == null)
        {
            ResolveReferences();
            if (yuanAnimator == null)
            {
                return;
            }
        }

        bool isDead = playerHealth != null && playerHealth.IsDead;
        if (isDead != wasDead)
        {
            wasDead = isDead;
            if (isDead)
            {
                PlayDeathAnimation();
            }
            else
            {
                PlayRespawnAnimation();
            }
        }

        bool dodging = !isDead && playerMovement != null && playerMovement.IsDodging;
        if (dodging)
        {
            if (!wasDodging)
            {
                string stateName = playerMovement.IsForwardDodge ? frontDodgeState : backDodgeState;
                int hash = Animator.StringToHash(stateName ?? string.Empty);
                if (!yuanAnimator.HasState(0, hash))
                {
                    stateName = playerMovement.IsForwardDodge ? "Base Layer.frontduck yuan" : "Base Layer.backduck yuan";
                    hash = Animator.StringToHash(stateName);
                }
                usedDodgeState = !string.IsNullOrWhiteSpace(stateName) && yuanAnimator.HasState(0, hash);
                if (usedDodgeState) yuanAnimator.Play(hash, 0, 0f);
            }
            wasDodging = true;
            return;
        }
        if (wasDodging)
        {
            wasDodging = false;
            usedDodgeState = false;
            hasMovementState = false;
            if (!isDead && !isPlayingHit && !isPlayingAttack)
                PlayState(playerMovement != null && playerMovement.IsMoving ? RunStateName : idleStateName, "閃避結束");
        }

        if (!isDead && isPlayingHit)
        {
            AnimatorStateInfo hitState = yuanAnimator.GetCurrentAnimatorStateInfo(0);
            if (hitState.fullPathHash == Animator.StringToHash(hitStateName) && hitState.normalizedTime < 1f)
                return;
            isPlayingHit = false;
            hasMovementState = false;
        }

        if (!isDead)
        {
            if (isPlayingAttack)
            {
                if (playerMovement != null && playerMovement.IsMoving)
                {
                    InterruptAttackForMovement();
                    return;
                }

                if (Time.frameCount == attackStartedFrame) return;
                AnimatorStateInfo state = yuanAnimator.GetCurrentAnimatorStateInfo(0);
                string currentAttackState = GetAttackStateName((nextAttackIndex + 2) % 3);
                if (state.fullPathHash == Animator.StringToHash(currentAttackState) && state.normalizedTime < 1f)
                    return;
                isPlayingAttack = false;
                comboInputDeadline = Time.time + attackComboInputWindow;
                if (queuedAttackCount > 0)
                {
                    queuedAttackCount--;
                    PlayAttackAnimation();
                    return;
                }
                bool moving = playerMovement != null && playerMovement.IsMoving;
                PlayState(moving ? RunStateName : idleStateName, moving ? "跑步" : "待機");
                hasMovementState = false;
            }
            UpdateMovementAnimation(false);
        }
    }

    private void LateUpdate()
    {
        if (dodgeSprite == null || dodgeSprite.transform == transform) return;
        if (wasDodging && !usedDodgeState && playerMovement != null)
        {
            float progress = playerMovement.DodgeProgress;
            dodgeSprite.transform.localRotation = dodgeBaseRotation *
                Quaternion.Euler(0f, 0f, -dodgeTilt * Mathf.Sin(progress * Mathf.PI));
            dodgeRotationApplied = true;
        }
        else if (dodgeRotationApplied)
        {
            dodgeSprite.transform.localRotation = dodgeBaseRotation;
            dodgeRotationApplied = false;
        }
    }

    private void InterruptAttackForMovement()
    {
        // PlayerAttack applies its hit immediately when the attack starts, so stopping
        // this animation must not undo that already-resolved damage.
        isPlayingAttack = false;
        queuedAttackCount = 0;
        nextAttackIndex = 0;
        comboInputDeadline = 0f;

        TrySetBool(movingParameterName, true);
        PlayState(RunStateName, "跑步");
        hasMovementState = true;
        lastMoving = true;
    }

    private void ResolveReferences()
    {
        if (playerAttack == null)
        {
            playerAttack = GetComponentInParent<PlayerAttack>();
            if (playerAttack == null) playerAttack = GetComponentInChildren<PlayerAttack>();
        }
        if (yuanAnimator == null)
        {
            yuanAnimator = GetComponent<Animator>();
            if (yuanAnimator == null)
            {
                yuanAnimator = GetComponentInChildren<Animator>();
            }
        }

        if (playerMovement == null)
        {
            playerMovement = GetComponentInParent<PlayerMovement>();
            if (playerMovement == null)
            {
                playerMovement = GetComponentInChildren<PlayerMovement>();
            }
        }

        if (playerHealth == null)
        {
            playerHealth = GetComponentInParent<PlayerHealth>();
            if (playerHealth == null)
            {
                playerHealth = GetComponentInChildren<PlayerHealth>();
            }
        }
    }

    private void UpdateMovementAnimation(bool force)
    {
        bool isMoving = playerMovement != null && playerMovement.IsMoving;
        if (!force && hasMovementState && lastMoving == isMoving)
        {
            return;
        }

        hasMovementState = true;
        lastMoving = isMoving;

        if (TrySetBool(movingParameterName, isMoving))
        {
            return;
        }

        PlayState(isMoving ? RunStateName : idleStateName, isMoving ? "跑步" : "待機");
    }

    private void PlayDeathAnimation()
    {
        isPlayingHit = false;
        isPlayingAttack = false;
        queuedAttackCount = 0;
        nextAttackIndex = 0;
        TrySetBool(movingParameterName, false);
        hasMovementState = false;

        if (!TrySetTrigger(deathParameterName))
        {
            PlayState(deathStateName, "死亡");
        }

        Debug.Log("【Yuan 動畫】玩家死亡，播放死亡動畫。", this);
    }

    private void PlayRespawnAnimation()
    {
        if (HasParameter(deathParameterName, AnimatorControllerParameterType.Trigger))
        {
            yuanAnimator.ResetTrigger(deathParameterName);
        }

        TrySetBool(movingParameterName, false);
        PlayState(idleStateName, "復活待機");
        hasMovementState = false;
        Debug.Log("【Yuan 動畫】玩家復活，恢復待機動畫。", this);
    }

    private bool TrySetBool(string parameterName, bool value)
    {
        if (!HasParameter(parameterName, AnimatorControllerParameterType.Bool))
        {
            return false;
        }

        yuanAnimator.SetBool(parameterName, value);
        return true;
    }

    private bool TrySetTrigger(string parameterName)
    {
        if (!HasParameter(parameterName, AnimatorControllerParameterType.Trigger))
        {
            return false;
        }

        yuanAnimator.ResetTrigger(parameterName);
        yuanAnimator.SetTrigger(parameterName);
        return true;
    }

    private bool HasParameter(string parameterName, AnimatorControllerParameterType type)
    {
        if (yuanAnimator == null || yuanAnimator.runtimeAnimatorController == null ||
            string.IsNullOrWhiteSpace(parameterName))
        {
            return false;
        }

        foreach (AnimatorControllerParameter parameter in yuanAnimator.parameters)
        {
            if (parameter.type == type && parameter.name == parameterName)
            {
                return true;
            }
        }

        return false;
    }

    private void PlayState(string stateName, string label)
    {
        if (yuanAnimator == null || !yuanAnimator.isActiveAndEnabled || string.IsNullOrWhiteSpace(stateName))
        {
            return;
        }

        int stateHash = Animator.StringToHash(stateName);
        if (!yuanAnimator.HasState(0, stateHash))
        {
            Debug.LogWarning($"【Yuan 動畫】找不到{label}狀態「{stateName}」。", this);
            return;
        }

        yuanAnimator.CrossFadeInFixedTime(stateHash, 0.05f, 0, 0f);
    }
}


