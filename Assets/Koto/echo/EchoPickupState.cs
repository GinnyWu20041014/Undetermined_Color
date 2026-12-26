using UnityEngine;

[DisallowMultipleComponent]
public sealed class EchoPickupState : MonoBehaviour
{
    [SerializeField, HideInInspector] private bool isInInventory;
    [SerializeField, HideInInspector] private bool isConsumed;
    [SerializeField, HideInInspector] private bool hasBeenPickedUp;

    public bool HasBeenPickedUp => hasBeenPickedUp;
    public bool IsInInventory => isInInventory;
    public bool IsConsumed => isConsumed;

    public bool TryPickUp()
    {
        if (isInInventory || isConsumed) return false;
        isInInventory = true;
        hasBeenPickedUp = true;
        return true;
    }

    public void MarkPlaced() => isInInventory = false;

    public void MarkConsumed()
    {
        isInInventory = false;
        isConsumed = true;
    }

    public static bool ShouldHideFromScan(GameObject target)
    {
        if (target == null) return false;
        foreach (EchoPickupState state in target.GetComponentsInParent<EchoPickupState>(true))
            if (state.IsInInventory || state.IsConsumed) return true;
        foreach (EchoPickupState state in target.GetComponentsInChildren<EchoPickupState>(true))
            if (state.IsInInventory || state.IsConsumed) return true;
        return false;
    }
}
