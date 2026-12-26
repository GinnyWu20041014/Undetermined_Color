using UnityEngine;

public sealed class SaveThumbnailLifetime : MonoBehaviour
{
    public Texture2D texture;
    private void OnDestroy() { if (texture != null) Destroy(texture); }
}
