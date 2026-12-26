using UnityEngine;
using UnityEngine.UI;

public class playerlight : MonoBehaviour
{
    [Header("光源與能量顯示")]
    [InspectorName("玩家光源")]
    [SerializeField] private Light playerLight;
    [InspectorName("能量 Slider")]
    [SerializeField] private Slider energySlider;

    [Header("光照範圍提示")]
    [InspectorName("外圍粒子特效子物件")]
    [SerializeField] private Transform rangeIndicator;
    [InspectorName("關燈後收回時間")]
    [SerializeField, Min(0.01f)] private float rangeIndicatorTransitionTime = 0.45f;
    [InspectorName("特效粒子錐體長度")]
    [SerializeField, Min(0.01f)] private float rangeIndicatorBaseLength = 5f;

    [Header("能量設定")]
    [InspectorName("初始能量")]
    [SerializeField, Min(0f)] private float initialEnergy = 100f;
    [InspectorName("每秒消耗能量")]
    [SerializeField, Min(0f)] private float energyConsumptionPerSecond = 10f;

    [Header("攻擊回復能量")]
    [InspectorName("命中敵人回復能量")]
    [Tooltip("每成功命中一名敵人時回復的能量。")]
    [SerializeField, Min(0f)] private float energyRestoredOnHit = 5f;
    [InspectorName("擊敗敵人額外回復能量")]
    [Tooltip("實體血量歸零或擊敗本體轉為 NPC 時，額外回復的能量；會與命中回復相加。")]
    [SerializeField, Min(0f)] private float energyRestoredOnDefeat = 30f;

    private float currentEnergy;
    private bool isLightOn;
    private ScanningSystem scanningSystem;
    private Transform rangeIndicatorTransform;
    private ParticleSystem[] rangeIndicatorParticles = System.Array.Empty<ParticleSystem>();
    private float rangeIndicatorProgress;

    public Light ActiveLight => isLightOn && playerLight != null && playerLight.isActiveAndEnabled ? playerLight : null;

    private void Awake()
    {
        scanningSystem = GetComponent<ScanningSystem>();
        currentEnergy = Mathf.Max(0f, initialEnergy);
        InitializeRangeIndicator();
        SetLight(false);

        if (energySlider != null)
        {
            energySlider.transition = UnityEngine.UI.Selectable.Transition.None;
            energySlider.interactable = false;
            InitializeEnergyOpacity();
            energySlider.minValue = 0f;
            energySlider.maxValue = currentEnergy;
            energySlider.wholeNumbers = false;
            energySlider.SetValueWithoutNotify(currentEnergy);
        }
    }

    private void InitializeEnergyOpacity()
    {
        if (energySlider == null) return;
        foreach (var graphic in energySlider.GetComponentsInChildren<Graphic>(true))
        {
            var color = graphic.color;
            color.a = 1f;
            graphic.color = color;
            graphic.CrossFadeColor(Color.white, 0f, true, true);
        }
        foreach (var group in energySlider.GetComponentsInParent<CanvasGroup>(true))
            group.alpha = 1f;
        foreach (var group in energySlider.GetComponentsInChildren<CanvasGroup>(true))
            group.alpha = 1f;
    }

    private void Update()
    {
        UpdateRangeIndicator();

        if (scanningSystem == null) scanningSystem = GetComponent<ScanningSystem>();
        if (scanningSystem != null && scanningSystem.IsScanning)
        {
            TurnOffLight();
            return;
        }

        if (Input.GetKeyDown(KeyCode.E))
        {
            SetLight(!isLightOn && currentEnergy > 0f);
        }

        if (!isLightOn) return;

        currentEnergy = Mathf.Max(0f, currentEnergy - Mathf.Max(0f, energyConsumptionPerSecond) * Time.deltaTime);
        if (energySlider != null)
        {
            energySlider.SetValueWithoutNotify(currentEnergy);
        }

        if (currentEnergy <= 0f)
        {
            SetLight(false);
        }
    }

    private void OnDisable()
    {
        SetLight(false);
    }

    /// <summary>進入回想時立即關燈；結束回想後需由玩家重新開啟。</summary>
    public void TurnOffLight()
    {
        SetLight(false);
    }

    /// <summary>由玩家攻擊在確實命中後呼叫；擊敗時額外回復。</summary>
    public void RestoreEnergyFromAttack(bool defeatedEnemy)
    {
        float amount = Mathf.Max(0f, energyRestoredOnHit);
        if (defeatedEnemy) amount += Mathf.Max(0f, energyRestoredOnDefeat);
        currentEnergy = Mathf.Clamp(currentEnergy + amount, 0f, Mathf.Max(0f, initialEnergy));
        if (energySlider != null)
        {
            energySlider.SetValueWithoutNotify(currentEnergy);
        }
    }

    public bool TrySpendEnergy(float amount)
    {
        amount = Mathf.Max(0f, amount);
        if (currentEnergy < amount) return false;
        currentEnergy = Mathf.Max(0f, currentEnergy - amount);
        if (energySlider != null) energySlider.SetValueWithoutNotify(currentEnergy);
        if (currentEnergy <= 0f) SetLight(false);
        return true;
    }

    public void RestoreEnergy(float amount)
    {
        currentEnergy = Mathf.Clamp(currentEnergy + Mathf.Max(0f, amount), 0f, Mathf.Max(0f, initialEnergy));
        if (energySlider != null) energySlider.SetValueWithoutNotify(currentEnergy);
    }

    private void SetLight(bool enabled)
    {
        isLightOn = enabled && playerLight != null;
        if (playerLight != null)
        {
            playerLight.enabled = isLightOn;
        }

        if (isLightOn)
        {
            rangeIndicatorProgress = 1f;
            ApplyRangeIndicatorScale();

            foreach (ParticleSystem particle in rangeIndicatorParticles)
            {
                if (particle != null && !particle.isPlaying) particle.Play(true);
            }
        }
    }

    private void InitializeRangeIndicator()
    {
        if (rangeIndicator == null)
        {
            Transform[] childTransforms = GetComponentsInChildren<Transform>(true);
            foreach (Transform child in childTransforms)
            {
                if (child != transform && child.name == "light domain2")
                {
                    rangeIndicator = child;
                    break;
                }
            }
        }

        if (rangeIndicator == null) return;

        rangeIndicatorTransform = rangeIndicator;
        rangeIndicatorParticles = rangeIndicator.GetComponentsInChildren<ParticleSystem>(true);
        rangeIndicatorTransform.localScale = Vector3.zero;
        foreach (ParticleSystem particle in rangeIndicatorParticles)
        {
            if (particle != null) particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void UpdateRangeIndicator()
    {
        if (rangeIndicatorTransform == null || playerLight == null) return;

        if (isLightOn)
        {
            rangeIndicatorProgress = 1f;
        }
        else
        {
            float transitionTime = Mathf.Max(0.01f, rangeIndicatorTransitionTime);
            rangeIndicatorProgress = Mathf.MoveTowards(rangeIndicatorProgress, 0f, Time.deltaTime / transitionTime);
        }

        ApplyRangeIndicatorScale();

        if (!isLightOn && rangeIndicatorProgress <= 0f)
        {
            foreach (ParticleSystem particle in rangeIndicatorParticles)
            {
                if (particle != null && particle.isPlaying)
                    particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
    }

    private void ApplyRangeIndicatorScale()
    {
        if (rangeIndicatorTransform == null || playerLight == null) return;

        float parentScale = 1f;
        if (rangeIndicatorParticles.Length > 0 && rangeIndicatorParticles[0] != null &&
            rangeIndicatorParticles[0].main.scalingMode == ParticleSystemScalingMode.Hierarchy)
        {
            Vector3 lightScale = playerLight.transform.lossyScale;
            parentScale = Mathf.Max(0.01f, Mathf.Max(lightScale.x, Mathf.Max(lightScale.y, lightScale.z)));
        }

        float rangeScale = Mathf.Max(0f, playerLight.range) /
            (Mathf.Max(0.01f, rangeIndicatorBaseLength) * parentScale);
        rangeIndicatorTransform.localScale = Vector3.one * (rangeScale * rangeIndicatorProgress);
    }
}
