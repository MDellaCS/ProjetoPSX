using System;
using UnityEngine;

/// <summary>Carteira persistente do jogador para recursos coletados no mundo.</summary>
[DisallowMultipleComponent]
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public sealed class PlayerCurrencyWallet : MonoBehaviour
{
    [Tooltip("Arquivo com as configuracoes deste componente do jogador.")]
    [SerializeField] private PlayerCurrencyWalletSettings settings;
    private PlayerCurrencyWalletSettings Settings => settings != null ? settings : DefaultSettings;
    private static PlayerCurrencyWalletSettings defaultSettings;
    private static PlayerCurrencyWalletSettings DefaultSettings
    {
        get
        {
            if (defaultSettings == null)
            {
                defaultSettings = ScriptableObject.CreateInstance<PlayerCurrencyWalletSettings>();
                defaultSettings.hideFlags = HideFlags.HideAndDontSave;
            }
            return defaultSettings;
        }
    }

    private const string SaveKey = "ProjetoPSX.PlayerCurrency.v1";

    private float collectRadius => Settings.collectRadius;
    private float attractionRadius => Settings.attractionRadius;
    private float playerCurrencyCenterHeightOffset => Settings.playerCurrencyCenterHeightOffset;
    private float attractionDelay => Settings.attractionDelay;
    private float attractionAcceleration => Settings.attractionAcceleration;
    private float attractionAccelerationRampDuration => Settings.attractionAccelerationRampDuration;
    private AnimationCurve attractionAccelerationCurve => Settings.attractionAccelerationCurve;
    private float maximumAttractionSpeed => Settings.maximumAttractionSpeed;

    /// <summary>Disparado quando a quantidade de currency muda.</summary>
    public event Action<int> Changed;

    public int Current { get; private set; }
    private bool hasUnsavedChanges;
    private float nextAutomaticSaveAt;
    public float CollectRadius => collectRadius;
    public float AttractionRadius => attractionRadius;
    public float PlayerCurrencyCenterHeightOffset => playerCurrencyCenterHeightOffset;
    public float AttractionDelay => attractionDelay;
    public float AttractionAcceleration => attractionAcceleration;
    public float MaximumAttractionSpeed => maximumAttractionSpeed;

    public float EvaluateAttractionAcceleration(float elapsedAttractionTime)
    {
        float normalizedTime = Mathf.Clamp01(elapsedAttractionTime /
            Mathf.Max(.01f, attractionAccelerationRampDuration));
        float curveMultiplier = attractionAccelerationCurve == null ||
            attractionAccelerationCurve.length == 0
            ? normalizedTime
            : Mathf.Max(0f, attractionAccelerationCurve.Evaluate(normalizedTime));
        return attractionAcceleration * curveMultiplier;
    }

    private void Awake()
    {
        Current = Mathf.Max(0, PlayerPrefs.GetInt(SaveKey, 0));
    }

    private void Update()
    {
        if (!hasUnsavedChanges || Time.unscaledTime < nextAutomaticSaveAt)
            return;
        SavePendingCurrency();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused)
            SavePendingCurrency();
    }

    private void OnApplicationQuit() => SavePendingCurrency();

    /// <summary>Encontra ou instala a carteira no Player atual.</summary>
    public static PlayerCurrencyWallet FindOrCreate()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
            return null;

        PlayerCurrencyWallet wallet = player.GetComponent<PlayerCurrencyWallet>();
        return wallet != null ? wallet : player.AddComponent<PlayerCurrencyWallet>();
    }

    /// <summary>Adiciona currency coletada e a persiste entre cenas e sessoes.</summary>
    public void Add(int amount)
    {
        if (amount <= 0)
            return;

        Current = Mathf.Max(0, Current + amount);
        PlayerPrefs.SetInt(SaveKey, Current);
        MarkCurrencyDirty();
        Changed?.Invoke(Current);
    }

    /// <summary>Retira todo o saldo em maos e o persiste imediatamente.</summary>
    public int TakeAll()
    {
        int amount = Current;
        if (amount <= 0) return 0;
        Current = 0;
        PlayerPrefs.SetInt(SaveKey, 0);
        hasUnsavedChanges = false;
        PlayerPrefs.Save();
        Changed?.Invoke(Current);
        return amount;
    }

    public void DebugSetCurrency(int amount)
    {
        if (!Debug.isDebugBuild) return;
        Current = Mathf.Max(0, amount);
        PlayerPrefs.SetInt(SaveKey, Current);
        hasUnsavedChanges = false;
        PlayerPrefs.Save();
        Changed?.Invoke(Current);
    }

    /// <summary>Tenta gastar currency. Retorna falso se o saldo nao for suficiente.</summary>
    public bool TrySpend(int amount)
    {
        if (amount < 0 || amount > Current)
            return false;

        Current -= amount;
        PlayerPrefs.SetInt(SaveKey, Current);
        hasUnsavedChanges = false;
        PlayerPrefs.Save();
        Changed?.Invoke(Current);
        return true;
    }

    /// <summary>Limpa o saldo em memoria apos o servico apagar os dados persistentes.</summary>
    public void ResetProgress()
    {
        Current = 0;
        PlayerPrefs.DeleteKey(SaveKey);
        hasUnsavedChanges = false;
        Changed?.Invoke(Current);
    }

    /// <summary>Restaura o saldo da campanha carregada e atualiza o espelho local.</summary>
    public void RestoreSaveValue(int amount)
    {
        Current = Mathf.Max(0, amount);
        PlayerPrefs.SetInt(SaveKey, Current);
        hasUnsavedChanges = false;
        PlayerPrefs.Save();
        Changed?.Invoke(Current);
    }

    private void MarkCurrencyDirty()
    {
        hasUnsavedChanges = true;
        if (nextAutomaticSaveAt <= Time.unscaledTime)
            nextAutomaticSaveAt = Time.unscaledTime + 1f;
    }

    private void SavePendingCurrency()
    {
        if (!hasUnsavedChanges)
            return;
        PlayerPrefs.Save();
        hasUnsavedChanges = false;
    }
}

