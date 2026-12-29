using UnityEngine;

/// <summary>依玩家狀態播放音效。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public sealed class PlayerSoundEffect : MonoBehaviour
{
    [SerializeField] private PlayerMovement movement;
    [Header("移動音效")]
    [UnityEngine.Serialization.FormerlySerializedAs("runningClips")]
    [SerializeField, InspectorName("移動音效")] private AudioClip[] movementClips;
    [SerializeField, Min(0.05f)] private float stepInterval = 0.32f;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

    private AudioSource source;
    private float nextStep;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        if (movement == null) movement = GetComponentInParent<PlayerMovement>();
        if (movement == null) movement = GetComponentInChildren<PlayerMovement>(true);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || movement == null || !movement.isActiveAndEnabled ||
            !movement.IsMoving || movementClips == null || movementClips.Length == 0)
        {
            if (source.isPlaying) source.Stop();
            nextStep = 0f;
            return;
        }

        if (source.isPlaying || Time.time < nextStep) return;
        AudioClip clip = movementClips[Random.Range(0, movementClips.Length)];
        if (clip != null)
        {
            source.clip = clip;
            source.volume = volume;
            source.Play();
        }
        nextStep = Time.time + stepInterval;
    }

    private void OnDisable()
    {
        nextStep = 0f;
        if (source != null) source.Stop();
    }
}



