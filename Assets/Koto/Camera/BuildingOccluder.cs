using UnityEngine;

[DisallowMultipleComponent]
public sealed class BuildingOccluder : MonoBehaviour
{
    private void OnEnable() => CameraOcclusionFade.RequestRefresh();
    private void OnDisable() => CameraOcclusionFade.RequestRefresh();
}
