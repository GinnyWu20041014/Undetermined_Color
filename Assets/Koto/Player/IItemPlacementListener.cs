using UnityEngine;

/// <summary>接收物品放置與取回通知。</summary>
public interface IItemPlacementListener
{
    void OnItemPlaced(GameObject placementTarget);
    void OnItemPickedUp();
}
