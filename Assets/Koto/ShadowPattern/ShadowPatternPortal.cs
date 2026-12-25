using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
[AddComponentMenu("Koto/Shadow Pattern Portal")]
public sealed class ShadowPatternPortal : MonoBehaviour
{
    [Header("點位設定")]
    [Tooltip("吸收中心與偵測位置。未指定時使用此物件的位置。")]
    [SerializeField] private Transform absorptionPoint;
    [Tooltip("此 Shadow Pattern 作為目的地時的出口位置。未指定時使用物件前方距離。")]
    [SerializeField] private Transform teleportExitPoint;

    [Header("傳送設定")]
    [SerializeField, Min(0.1f)] private float detectionRadius = 1.5f;
    [SerializeField, Min(0.1f)] private float transferTime = 3f;
    [SerializeField, Min(0f)] private float cooldownTime = 5f;
    [SerializeField, Min(0f)] private float exitDistance = 1.5f;
    [SerializeField, Min(0.01f)] private float fadeOutTime = 0.5f;

    private static readonly List<ShadowPatternPortal> portals = new();
    private static ShadowPatternPortal activeTransfer;
    private readonly Collider[] overlaps = new Collider[64];
    private ParticleSystem[] particles;
    private float readyAt;
    private Coroutine transfer;
    private Rigidbody heldBody;
    private bool bodyWasKinematic;
    private readonly List<Behaviour> suspended = new();
    private Canvas fadeCanvas;
    private Image fadeImage;

    private Vector3 AbsorptionPosition => absorptionPoint != null ? absorptionPoint.position : transform.position;
    private Vector3 ExitPosition => teleportExitPoint != null
        ? teleportExitPoint.position
        : transform.position + transform.forward * exitDistance;

    private void Awake() => particles = GetComponentsInChildren<ParticleSystem>(true);

    private void OnEnable()
    {
        if (!portals.Contains(this)) portals.Add(this);
    }

    private void OnDisable()
    {
        portals.Remove(this);
        if (transfer != null) StopCoroutine(transfer);
        transfer = null;
        ReleaseTarget();
        if (activeTransfer == this) activeTransfer = null;
        RemoveFade();
    }

    private void Update()
    {
        bool cooling = Time.time < readyAt;
        SetParticles(!cooling);
        if (cooling || activeTransfer != null) return;

        int count = Physics.OverlapSphereNonAlloc(AbsorptionPosition, detectionRadius, overlaps,
            ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            Transform target = FindCreature(overlaps[i].transform);
            if (target == null) continue;
            ShadowPatternPortal destination = PickDestination();
            if (destination == null) return;
            activeTransfer = this;
            readyAt = Time.time + transferTime + cooldownTime;
            destination.readyAt = Mathf.Max(destination.readyAt, readyAt);
            transfer = StartCoroutine(Transfer(target, destination));
            return;
        }
    }

    private static Transform FindCreature(Transform part)
    {
        PlayerMovement player = part.GetComponentInParent<PlayerMovement>();
        if (player != null) return player.transform;
        EnemyStateHealth enemy = part.GetComponentInParent<EnemyStateHealth>();
        if (enemy != null) return enemy.transform;
        for (Transform current = part; current != null; current = current.parent)
        {
            if (current.CompareTag("Player") || current.CompareTag("Enemy") ||
                current.GetComponent<PlayerMovement>() != null ||
                current.GetComponent<EnemyStateHealth>() != null)
                return current;
        }
        return null;
    }

    private ShadowPatternPortal PickDestination()
    {
        // Reservoir sampling keeps every available destination equally likely.
        ShadowPatternPortal result = null;
        int count = 0;
        foreach (ShadowPatternPortal portal in portals)
        {
            if (portal == this || !portal.isActiveAndEnabled || Time.time < portal.readyAt) continue;
            if (Random.Range(0, ++count) == 0) result = portal;
        }
        return result;
    }

    private IEnumerator Transfer(Transform target, ShadowPatternPortal destination)
    {
        bool player = target.CompareTag("Player") || target.GetComponent<PlayerMovement>() != null;
        SuspendTarget(target);
        Vector3 start = target.position;
        if (player) CreateFade();
        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, transferTime);
        while (elapsed < duration && target != null && destination != null && destination.isActiveAndEnabled)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            float eased = Mathf.SmoothStep(0f, 1f, progress);
            Vector3 center = AbsorptionPosition;
            center.y = start.y;
            SetTargetPosition(target, Vector3.Lerp(start, center, eased));
            if (player && fadeImage != null) SetFade(Mathf.SmoothStep(0f, 1f, progress * 2f));
            yield return null;
        }

        if (target != null && destination != null && destination.isActiveAndEnabled)
        {
            Vector3 exit = destination.ExitPosition;
            exit.y = start.y;
            SetTargetPosition(target, exit);
            // 出口從實際抵達時開始冷卻，避免剛離開就被再次吸入。
            destination.readyAt = Mathf.Max(destination.readyAt, Time.time + destination.cooldownTime);
            readyAt = Mathf.Max(readyAt, Time.time + cooldownTime);
            Physics.SyncTransforms();
            // Allow CameraFollow's LateUpdate to catch up while the screen is dark.
            if (player) yield return new WaitForEndOfFrame();
        }
        ReleaseTarget();
        if (player && fadeImage != null)
        {
            elapsed = 0f;
            while (elapsed < fadeOutTime)
            {
                elapsed += Time.deltaTime;
                SetFade(1f - Mathf.Clamp01(elapsed / fadeOutTime));
                yield return null;
            }
        }
        RemoveFade();
        transfer = null;
        if (activeTransfer == this) activeTransfer = null;
    }

    private void SuspendTarget(Transform target)
    {
        foreach (PlayerMovement movement in target.GetComponentsInChildren<PlayerMovement>())
            Suspend(movement);
        foreach (EnemyAreaMovement movement in target.GetComponentsInChildren<EnemyAreaMovement>())
            Suspend(movement);
        heldBody = target.GetComponent<Rigidbody>();
        if (heldBody != null)
        {
            bodyWasKinematic = heldBody.isKinematic;
            if (!bodyWasKinematic)
            {
                heldBody.linearVelocity = Vector3.zero;
                heldBody.angularVelocity = Vector3.zero;
            }
            heldBody.isKinematic = true;
        }
    }

    private void Suspend(Behaviour behaviour)
    {
        if (!behaviour.enabled) return;
        suspended.Add(behaviour);
        behaviour.enabled = false;
    }

    private void ReleaseTarget()
    {
        if (heldBody != null) heldBody.isKinematic = bodyWasKinematic;
        heldBody = null;
        foreach (Behaviour behaviour in suspended)
            if (behaviour != null) behaviour.enabled = true;
        suspended.Clear();
    }

    private void SetTargetPosition(Transform target, Vector3 position)
    {
        target.position = position;
        if (heldBody != null) heldBody.position = position;
    }

    private void SetParticles(bool play)
    {
        if (particles == null) return;
        foreach (ParticleSystem particle in particles)
        {
            if (particle == null) continue;
            if (play && !particle.isPlaying) particle.Play(false);
            else if (!play && (particle.isPlaying || particle.particleCount > 0))
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void CreateFade()
    {
        GameObject root = new GameObject("Shadow Pattern Fade", typeof(Canvas));
        fadeCanvas = root.GetComponent<Canvas>();
        fadeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        fadeCanvas.sortingOrder = short.MaxValue;
        GameObject panel = new GameObject("Black", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(root.transform, false);
        RectTransform rect = (RectTransform)panel.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        fadeImage = panel.GetComponent<Image>();
        fadeImage.raycastTarget = false;
        SetFade(0f);
    }

    private void SetFade(float alpha)
    {
        if (fadeImage != null) fadeImage.color = new Color(0f, 0f, 0f, alpha);
    }

    private void RemoveFade()
    {
        if (fadeCanvas != null) Destroy(fadeCanvas.gameObject);
        fadeCanvas = null;
        fadeImage = null;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.55f, 0.2f, 1f, 0.7f);
        Gizmos.DrawWireSphere(AbsorptionPosition, detectionRadius);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(ExitPosition, 0.2f);
        Gizmos.DrawLine(AbsorptionPosition, ExitPosition);
    }
}
