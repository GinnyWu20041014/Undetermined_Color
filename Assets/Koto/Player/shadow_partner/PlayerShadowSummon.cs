using System.Collections.Generic;
using UnityEngine;

/// <summary>玩家以 H 召喚與回收 yuan_shadow，並管理可調整的能量花費。</summary>
[DisallowMultipleComponent]
public sealed class PlayerShadowSummon : MonoBehaviour
{
    [Header("分身召喚")]
    [InspectorName("每隻分身召喚能量")][SerializeField, Min(0f)] private float summonEnergyCost = 20f;
    [InspectorName("回收返還能量")][SerializeField, Min(0f)] private float recallEnergyRefund = 10f;
    [InspectorName("分身最多數量")][SerializeField, Range(1, 2)] private int maxShadows = 2;
    [InspectorName("召喚位置間距")][SerializeField, Min(0f)] private float summonSpacing = 1f;
    [InspectorName("長按回收秒數")][SerializeField, Min(0.2f)] private float longPressSeconds = 0.55f;
    [InspectorName("分身 Prefab")][SerializeField] private GameObject shadowPrefab;

    private readonly List<PlayerShadowCompanion> companions = new List<PlayerShadowCompanion>();
    private Transform shadowTemplate;
    private playerlight energy;
    private PlayerHealth health;
    private float hPressedAt = -1f;
    private bool handledPress;

    private void Awake()
    {
        energy = GetComponentInParent<playerlight>();
        if (energy == null) energy = GetComponentInChildren<playerlight>(true);
        health = GetComponentInParent<PlayerHealth>();
        if (health == null) health = GetComponentInChildren<PlayerHealth>(true);

        GameObject childShadow = FindChildShadow();
        if (childShadow != null)
        {
            shadowTemplate = childShadow.transform;
            childShadow.SetActive(false);
            if (shadowPrefab == null) shadowPrefab = childShadow;
        }
        if (shadowPrefab == null) shadowPrefab = Resources.Load<GameObject>("yuan_shadow");
    }

    /// <summary>由玩家攻擊腳本輪詢分身召喚與回收輸入。</summary>
    public void HandlePlayerInput()
    {
        if (!isActiveAndEnabled) return;
        if (health != null && health.IsDead) return;
        if (Input.GetKeyDown(KeyCode.H)) { hPressedAt = Time.time; handledPress = false; }
        if (hPressedAt >= 0f && Input.GetKey(KeyCode.H) && !handledPress && Time.time - hPressedAt >= longPressSeconds)
        { RecallAll(); handledPress = true; }
        if (Input.GetKeyUp(KeyCode.H))
        {
            if (!handledPress) Summon();
            hPressedAt = -1f;
        }
    }

    private void Summon()
    {
        Prune();
        if (companions.Count >= Mathf.Clamp(maxShadows, 1, 2) || shadowPrefab == null || energy == null ||
            !energy.TrySpendEnergy(summonEnergyCost)) return;

        int slot = companions.Count;
        Vector3 right = transform.right * (transform.localScale.x < 0f ? -1f : 1f);
        Vector3 spawn = shadowTemplate != null
            ? shadowTemplate.position
            : transform.position + right * (slot == 0 ? -summonSpacing : summonSpacing);
        Quaternion spawnRotation = shadowTemplate != null ? shadowTemplate.rotation : transform.rotation;
        GameObject instance = Instantiate(shadowPrefab, spawn, spawnRotation);
        if (!instance.activeSelf) instance.SetActive(true);
        PlayerShadowCompanion companion = instance.GetComponent<PlayerShadowCompanion>();
        if (companion == null) companion = instance.AddComponent<PlayerShadowCompanion>();
        companion.Initialize(transform, slot);
        // Spawned companions are world roots, so match the disabled child template's
        // world scale instead of inheriting the prefab's default or player scale.
        if (shadowTemplate != null) instance.transform.localScale = shadowTemplate.lossyScale;
        companions.Add(companion);
    }

    public void RecallAll()
    {
        Prune();
        if (companions.Count == 0) return;
        int recalled = 0;
        foreach (PlayerShadowCompanion companion in companions)
        {
            if (companion != null && companion.IsAlive)
            {
                companion.Recall();
                recalled++;
            }
        }
        if (energy != null) energy.RestoreEnergy(recallEnergyRefund * recalled);
        companions.Clear();
    }

    private void Prune() => companions.RemoveAll(c => c == null || !c.IsAlive);

    private GameObject FindChildShadow()
    {
        foreach (Transform child in GetComponentsInChildren<Transform>(true))
        {
            if (child == transform || child.name != "yuan_shadow") continue;
            return child.gameObject;
        }
        return null;
    }
}

