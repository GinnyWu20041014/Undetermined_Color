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
    [SerializeField, InspectorName("攻擊動畫片段")] private AnimationClip attackClip;
    [SerializeField, Min(0), InspectorName("畜力起始影格")] private int chargeStartFrame = 61;
    [SerializeField, Min(0), InspectorName("畜力結束影格")] private int chargeEndFrame = 55;
    [SerializeField, Min(1), InspectorName("動畫影格率")] private int frameRate = 60;
    [SerializeField, Min(0f), InspectorName("衝刺前畜力秒數")] private float chargeDuration = 2f;

    private float originalAnimatorSpeed = 1f;
    private Coroutine sequence;
    private Quaternion fixedRotation;
    private bool holdChargePose;
    private float dashAttackFinishTime;

    public bool IsDashAttackComplete => Time.time >= dashAttackFinishTime;

    private void Awake()
    {
        if (bossAnimator == null) bossAnimator = GetComponentInChildren<Animator>(true);
        if (bossAnimator != null) originalAnimatorSpeed = bossAnimator.speed;
        fixedRotation = transform.rotation;
    }

    private void LateUpdate()
    {
        if (transform.rotation != fixedRotation) transform.rotation = fixedRotation;
        if (holdChargePose && attackClip != null)
            attackClip.SampleAnimation(bossAnimator.gameObject, chargeEndFrame / (float)frameRate);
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

    public void PlayAttackCharge(System.Action onChargeReady)
    {
        StopSequence();
        sequence = StartCoroutine(ChargeSequence(onChargeReady));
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
        float clipLength = attackClip != null ? attackClip.length : GetAttackClipLength();
        dashAttackFinishTime = Time.time + clipLength / Mathf.Max(0.01f, bossAnimator.speed);
    }

    private float GetAttackClipLength()
    {
        if (bossAnimator == null || bossAnimator.runtimeAnimatorController == null) return 1f;
        foreach (AnimationClip clip in bossAnimator.runtimeAnimatorController.animationClips)
            if (clip.name == attackState.Substring(attackState.LastIndexOf('.') + 1)) return clip.length;
        return 1f;
    }

    private IEnumerator ChargeSequence(System.Action onChargeReady)
    {
        if (bossAnimator == null) { onChargeReady?.Invoke(); yield break; }
        holdChargePose = false;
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
        if (attackClip != null)
        {
            for (int frame = chargeStartFrame; frame >= chargeEndFrame; frame--)
            {
                attackClip.SampleAnimation(bossAnimator.gameObject, frame / (float)frameRate);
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
            transform.rotation = fixedRotation;
            yield return null;
        }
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
