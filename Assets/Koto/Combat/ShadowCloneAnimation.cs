using DragonBones;
using UnityEngine;

/// <summary>控制影分身 DragonBones 動畫；骨架目前提供 appear、idle、move 與三段 attack 動畫。</summary>
[DisallowMultipleComponent]
public sealed class ShadowCloneAnimation : MonoBehaviour
{
    [SerializeField] private UnityArmatureComponent armature;
    [SerializeField] private string summonAnimation = "appear";
    [Tooltip("appear 動畫播放時間（秒）。DragonBones 素材目前每秒 24 格。")]
    [SerializeField, Min(0.01f)] private float summonAnimationDuration = 34f / 24f;
    [SerializeField] private string idleAnimation = "idle";
    [SerializeField] private string moveAnimation = "move";
    [SerializeField] private string[] attackAnimations = { "attack1", "attack2", "attack3" };
    [Tooltip("對應三段攻擊動畫的長度（秒）。DragonBones 素材目前每秒 24 格。" )]
    [SerializeField, Min(0.01f)] private float[] attackAnimationDurations = { 16f / 24f, 11f / 24f, 19f / 24f };
    [SerializeField] private string deathAnimation = "SpecialAttack";
    private string currentAnimation;
    private bool facingRight;
    private float summonAnimationEndTime;

    public bool IsPlayingSummon => Time.time < summonAnimationEndTime;

    private void Awake()
    {
        if (armature == null) armature = GetComponent<UnityArmatureComponent>();
    }

    private void LateUpdate()
    {
        Vector3 scale = transform.localScale;
        float facingScaleX = Mathf.Abs(scale.x) * (facingRight ? -1f : 1f);
        if (!Mathf.Approximately(scale.x, facingScaleX))
        {
            scale.x = facingScaleX;
            transform.localScale = scale;
        }

        if (armature != null && armature.armature != null)
            armature.armature.flipX = false;
    }

    public void SetFacingRight(bool value) => facingRight = value;

    public void PlaySummon()
    {
        Play(summonAnimation, 1);
        summonAnimationEndTime = Time.time + Mathf.Max(0.01f, summonAnimationDuration);
    }
    public void SetMoving(bool moving) => Play(moving ? moveAnimation : idleAnimation, 0);
    public float PlayAttack(int stage)
    {
        if (attackAnimations == null || attackAnimations.Length == 0) return 0.6f;
        int index = Mathf.Clamp(stage, 0, attackAnimations.Length - 1);
        Play(attackAnimations[index], 1);
        return attackAnimationDurations != null && index < attackAnimationDurations.Length
            ? Mathf.Max(0.01f, attackAnimationDurations[index])
            : 0.6f;
    }

    public void PlayDeath()
    {
        // 目前骨架沒有獨立死亡動畫，使用現有的 SpecialAttack 作為退場動畫。
        Play(deathAnimation, 1);
    }

    private void Play(string animationName, int playTimes)
    {
        if (armature == null) armature = GetComponent<UnityArmatureComponent>();
        if (armature == null || armature.animation == null || string.IsNullOrEmpty(animationName) || currentAnimation == animationName) return;
        currentAnimation = animationName;
        armature.animation.Play(animationName, playTimes);
    }
}
