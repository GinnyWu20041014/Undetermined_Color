using UnityEngine;

/// <summary>
/// 使用與玩家相同的 Horizontal / Vertical 輸入移動攝影機，並固定攝影機的 Y 座標。
/// </summary>
public class CameraMovement : MonoBehaviour
{
    [SerializeField, Min(0f)] private float moveSpeed = 5f;

    private float fixedY;

    private void Awake()
    {
        fixedY = transform.position.y;
    }

    private void Update()
    {
        CameraFollow follow = GetComponent<CameraFollow>();
        if (follow != null && follow.enabled) return;
        float horizontal = Input.GetAxisRaw("Horizontal");
        float vertical = Input.GetAxisRaw("Vertical");

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.forward;
        forward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 movement = (right * horizontal + forward * vertical).normalized;
        Vector3 position = transform.position + movement * moveSpeed * Time.deltaTime;
        position.y = fixedY;
        transform.position = position;
    }
}
