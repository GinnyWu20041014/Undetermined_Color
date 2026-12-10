using DragonBones;
using UnityEngine;

/// <summary>控制影分身 DragonBones 動畫；骨架目前提供 appear、idle、move 與三段 attack 動畫。</summary>
[DisallowMultipleComponent]
public sealed class ShadowCloneAnimation : MonoBehaviour
{
    [SerializeField] private UnityArmatureComponent armature;
    [SerializeField] private string summonAnimation = "appear";
    [SerializeField] private string idleAnimation = "idle";
    [SerializeField] private string moveAnimation = "move";
    [SerializeField] private string[] attackAnimations = { "attack1", "attack2", "attack3" };
    [SerializeField] private string deathAnimation = "SpecialAttack";
    private string currentAnimation;

    private void Awake()
    {
        if (armature == null) armature = GetComponent<UnityArmatureComponent>();
    }

    public void PlaySummon() => Play(summonAnimation, 1);
    public void SetMoving(bool moving) => Play(moving ? moveAnimation : idleAnimation, 0);
    public void PlayAttack(int stage)
    {
        if (attackAnimations == null || attackAnimations.Length == 0) return;
        Play(attackAnimations[Mathf.Clamp(stage, 0, attackAnimations.Length - 1)], 1);
    }

    public void PlayDeath()
    {
        // 骨架資料沒有獨立 die 動畫，使用最後一段特殊攻擊作為退場動作。
        Play(deathAnimation, 1);
    }

    private void Play(string animationName, int playTimes)
    {
        if (armature == null || armature.animation == null || string.IsNullOrEmpty(animationName) || currentAnimation == animationName) return;
        currentAnimation = animationName;
        armature.animation.Play(animationName, playTimes);
    }
}
