using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
[AddComponentMenu("Koto/Combat/Moster2-2 動畫控制")]
public sealed class Moster22AnimationController : MonoBehaviour
{
    [SerializeField, InspectorName("Boss Animator")] private Animator bossAnimator;
    [SerializeField, InspectorName("待機狀態名稱")] private string idleState = "Base Layer.Moster2 stand";
    [SerializeField, InspectorName("咆哮狀態名稱")] private string roarState = "Base Layer.Moster2 roar";
    [SerializeField, InspectorName("攻擊動畫狀態名稱")] private string attackState = "Base Layer.Moster2 attack";
    [SerializeField, InspectorName("煞車動畫狀態名稱")] private string brakeState = "Base Layer.Moster2 brake";
    [SerializeField, InspectorName("畜力動畫片段")] private AnimationClip chargeClip;
    [SerializeField, InspectorName("攻擊動畫片段")] private AnimationClip attackClip;
    [SerializeField, Min(0), InspectorName("畜力起始影格")] private int chargeStartFrame = 51;
    [SerializeField, Min(0), InspectorName("畜力結束影格")] private int chargeEndFrame = 45;
    [SerializeField, Min(1), InspectorName("動畫影格率")] private int frameRate = 60;
    [SerializeField, Min(0f), InspectorName("衝刺前畜力秒數")] private float chargeDuration = 2f;
    [SerializeField, InspectorName("視覺根節點")] private Transform visualRoot;
    [SerializeField, InspectorName("正 X 縮放時面向右方")] private bool visualFacesRightWhenScaleXPositive = true;

    private float originalAnimatorSpeed = 1f;
    private Coroutine sequence;
    private Quaternion fixedRotation;
    private bool holdChargePose;
    private float dashAttackFinishTime;
    private float brakeFinishTime;
    private bool isChargeActive;
    private float chargeProgress;
    private Vector3 visualRootOriginalScale;

    public bool IsDashAttackComplete => Time.time >= dashAttackFinishTime;
    public bool IsBrakeAnimationComplete => Time.time >= brakeFinishTime;
    public bool IsChargeActive => isChargeActive;
    public float ChargeProgress => chargeProgress;

    private void Awake()
    {
        if (bossAnimator == null) bossAnimator = GetComponentInChildren<Animator>(true);
        if (bossAnimator != null) originalAnimatorSpeed = bossAnimator.speed;
        if (visualRoot == null) visualRoot = transform;
        visualRootOriginalScale = visualRoot.localScale;
        fixedRotation = transform.rotation;
    }

    public void FaceTarget(Transform target)
    {
        if (target == null || visualRoot == null) return;
        float horizontalOffset = target.position.x - transform.position.x;
        if (Mathf.Abs(horizontalOffset) < 0.001f) return;
        SetFacingRight(horizontalOffset > 0f);
    }

    private void SetFacingRight(bool faceRight)
    {
        Vector3 scale = visualRootOriginalScale;
        bool positiveXFacesRight = faceRight == visualFacesRightWhenScaleXPositive;
        scale.x = Mathf.Abs(scale.x) * (positiveXFacesRight ? 1f : -1f);
        visualRoot.localScale = scale;
    }

    private void LateUpdate()
    {
        if (transform.rotation != fixedRotation) transform.rotation = fixedRotation;
        if (holdChargePose && chargeClip != null)
            chargeClip.SampleAnimation(bossAnimator.gameObject, chargeEndFrame / (float)frameRate);
    }

    public void PlayIdle()
    {
        StopSequence();
        holdChargePose = false;
        if (bossAnimator != null)
        {
            bossAnimator.speed = originalAnimatorSpeed;
            bossAnimator.Play(idleState, 0, 0f);
        }
    }

    public void PlayCharge(System.Action onChargeReady)
    {
        StopSequence();
        isChargeActive = false;
        chargeProgress = 0f;
        sequence = StartCoroutine(ChargeSequence(onChargeReady));
    }

    public void PlayBrake()
    {
        StopSequence();
        holdChargePose = false;
        if (bossAnimator == null) return;
        bossAnimator.speed = originalAnimatorSpeed;
        bossAnimator.Play(brakeState, 0, 0f);
        brakeFinishTime = Time.time + GetStateClipLength(brakeState) / Mathf.Max(0.01f, Mathf.Abs(originalAnimatorSpeed));
    }

    /// <summary>Play the complete attack clip during the dash, scaled to its duration.</summary>
    public void PlayDashAttack(float expectedDuration)
    {
        StopSequence();
        holdChargePose = false;
        if (bossAnimator == null) return;
        bossAnimator.Play(attackState, 0, 0f);
        bossAnimator.speed = attackClip != null && expectedDuration > 0f
            ? attackClip.length / expectedDuration
            : originalAnimatorSpeed;
        float clipLength = attackClip != null ? attackClip.length : GetStateClipLength(attackState);
        dashAttackFinishTime = Time.time + clipLength / Mathf.Max(0.01f, bossAnimator.speed);
    }

    private float GetStateClipLength(string stateName)
    {
        if (bossAnimator == null || bossAnimator.runtimeAnimatorController == null) return 1f;
        string clipName = stateName.Substring(stateName.LastIndexOf('.') + 1);
        foreach (AnimationClip clip in bossAnimator.runtimeAnimatorController.animationClips)
            if (clip.name == clipName) return clip.length;
        return 1f;
    }

    private IEnumerator ChargeSequence(System.Action onChargeReady)
    {
        if (bossAnimator == null) { onChargeReady?.Invoke(); yield break; }
        holdChargePose = false;
        isChargeActive = false;
        chargeProgress = 0f;
        fixedRotation = transform.rotation;
        bossAnimator.speed = originalAnimatorSpeed;
        bossAnimator.Play(roarState, 0, 0f);
        yield return null;
        while (bossAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime < 0.98f)
        {
            transform.rotation = fixedRotation;
            yield return null;
        }
        float chargeStartedAt = Time.time;
        isChargeActive = true;
        if (chargeClip != null)
        {
            for (int frame = chargeStartFrame; frame >= chargeEndFrame; frame--)
            {
                chargeClip.SampleAnimation(bossAnimator.gameObject, frame / (float)frameRate);
                transform.rotation = fixedRotation;
                // Sample after Animator evaluation so its normal state update cannot
                // overwrite this frame before it is rendered.
                yield return new WaitForEndOfFrame();
            }
            holdChargePose = true;
        }
        else
        {
            // Animator state playback fallback for manually configured controllers.
            float totalFrames = Mathf.Max(1, chargeStartFrame);
            bossAnimator.Play(attackState, 0, chargeStartFrame / totalFrames);
            bossAnimator.Update(0f);
            while (bossAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime > chargeEndFrame / totalFrames)
            {
                transform.rotation = fixedRotation;
                yield return null;
            }
            bossAnimator.speed = 0f;
        }
        while (Time.time - chargeStartedAt < chargeDuration)
        {
            chargeProgress = chargeDuration > 0f
                ? Mathf.Clamp01((Time.time - chargeStartedAt) / chargeDuration)
                : 1f;
            transform.rotation = fixedRotation;
            yield return null;
        }
        chargeProgress = 1f;
        isChargeActive = false;
        bossAnimator.speed = originalAnimatorSpeed;
        sequence = null;
        onChargeReady?.Invoke();
    }

    private void StopSequence()
    {
        if (sequence != null) StopCoroutine(sequence);
        sequence = null;
        if (bossAnimator != null) bossAnimator.speed = originalAnimatorSpeed;
    }

    private void OnDisable() => StopSequence();
}
