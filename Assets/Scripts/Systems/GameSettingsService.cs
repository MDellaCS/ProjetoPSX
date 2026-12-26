using System;
using UnityEngine;

[Serializable]
public sealed class GameSettingsData
{
    [HideInInspector] public int version = 2;
    [Header("Áudio")]
    [Range(0f, 1f)] [Tooltip("Volume inicial geral do jogo.")]
    public float masterVolume = 1f;
    [Range(0f, 1f)] [Tooltip("Volume inicial dos efeitos sonoros.")]
    public float effectsVolume = 1f;
    [Range(0f, 1f)] [Tooltip("Volume inicial da interface.")]
    public float uiVolume = 1f;
    [Header("Vídeo")]
    [Tooltip("Inicia em tela cheia.")]
    public bool fullScreen;
    [Tooltip("Sincroniza os frames com a atualização do monitor.")]
    public bool verticalSync;
    [Range(0, 240)] [Tooltip("Limite inicial de FPS; zero deixa sem limite explícito.")]
    public int frameRateCap;
    [Tooltip("Índice inicial da qualidade gráfica nas configurações do Unity.")]
    public int qualityLevel;
    [Header("Controles e interface")]
    [Range(.2f, 3f)] [Tooltip("Sensibilidade inicial da câmera.")]
    public float cameraSensitivity = 1f;
    [Tooltip("Inverte o eixo vertical da câmera.")]
    public bool invertCameraY;
    [Range(0f, 1f)] [Tooltip("Intensidade inicial da vibração da câmera.")]
    public float cameraShake = 1f;
    [Range(.8f, 1.4f)] [Tooltip("Escala inicial dos menus.")]
    public float menuScale = 1f;

    public GameSettingsData Copy() => (GameSettingsData)MemberwiseClone();
}

/// <summary>Guarda preferÃªncias, aplica prÃ©vias e valida dados antigos ou invÃ¡lidos.</summary>
[Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
public static class GameSettingsService
{
    private const string SaveKey = "ProjetoPSX.Settings.V1";
    private static GameSettingsData applied;
    private static GameSettingsData defaults;
    private static GameSettingsProfile profile;

    public static event Action Changed;
    public static GameSettingsData Applied
    {
        get
        {
            EnsureLoaded();
            return applied;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeSession()
    {
        applied = null;
        defaults = null;
        profile = null;
        Changed = null;
        EnsureLoaded();
    }

    public static GameSettingsData CreateDefaults()
    {
        EnsureDefaults();
        return defaults.Copy();
    }

    public static GameSettingsData Snapshot() => Applied.Copy();

    public static void Preview(GameSettingsData value)
    {
        EnsureLoaded();
        applied = Normalize(value);
        ApplyRuntime();
        Changed?.Invoke();
    }

    public static void Save(GameSettingsData value)
    {
        Preview(value);
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(applied));
        PlayerPrefs.Save();
    }

    /// <summary>Aplica as configuracoes padrao da sessao apos apagar todos os dados salvos.</summary>
    public static void ResetToDefaults()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        applied = null;
        EnsureLoaded();
        Changed?.Invoke();
    }

    private static void EnsureDefaults()
    {
        if (defaults != null)
            return;
        profile = Resources.Load<GameSettingsProfile>("GameSettingsProfile");
        defaults = profile != null ? profile.CreateDefaults() : new GameSettingsData
        {
            fullScreen = Screen.fullScreen,
            verticalSync = QualitySettings.vSyncCount > 0,
            qualityLevel = QualitySettings.GetQualityLevel()
        };
    }

    private static void EnsureLoaded()
    {
        if (applied != null)
            return;

        EnsureDefaults();
        GameSettingsData loaded = null;
        string json = PlayerPrefs.GetString(SaveKey, string.Empty);
        if (!string.IsNullOrEmpty(json))
        {
            try { loaded = JsonUtility.FromJson<GameSettingsData>(json); }
            catch (ArgumentException) { /* Dados invÃ¡lidos voltam ao padrÃ£o. */ }
        }
        if (loaded != null && loaded.version == 1)
        {
            loaded.uiVolume = 1f;
            loaded.version = 2;
        }

        applied = Normalize(loaded != null && loaded.version == 2
            ? loaded : defaults);
        ApplyRuntime();
    }

    private static GameSettingsData Normalize(GameSettingsData value)
    {
        GameSettingsData result = (value ?? defaults).Copy();
        result.version = 2;
        result.masterVolume = ClampFinite(result.masterVolume, 0f, 1f, 1f);
        result.effectsVolume = ClampFinite(result.effectsVolume, 0f, 1f, 1f);
        result.uiVolume = ClampFinite(result.uiVolume, 0f, 1f, 1f);
        result.cameraSensitivity = ClampFinite(result.cameraSensitivity, .2f, 3f, 1f);
        result.cameraShake = ClampFinite(result.cameraShake, 0f, 1f, 1f);
        result.menuScale = ClampFinite(result.menuScale, .8f, 1.4f, 1f);
        result.frameRateCap = Mathf.Clamp(result.frameRateCap, 0, 240);
        result.qualityLevel = Mathf.Clamp(result.qualityLevel, 0,
            Mathf.Max(0, QualitySettings.names.Length - 1));
        return result;
    }

    private static float ClampFinite(float value, float minimum, float maximum,
        float fallback) => float.IsNaN(value) || float.IsInfinity(value)
            ? fallback : Mathf.Clamp(value, minimum, maximum);

    private static void ApplyRuntime()
    {
        AudioListener.volume = applied.masterVolume;
        AudioModule.RefreshAllVolumes();
        if (Screen.fullScreen != applied.fullScreen)
            Screen.fullScreen = applied.fullScreen;
        QualitySettings.SetQualityLevel(applied.qualityLevel, true);
        QualitySettings.vSyncCount = applied.verticalSync ? 1 : 0;
        Application.targetFrameRate = applied.frameRateCap == 0
            ? -1 : applied.frameRateCap;
    }
}

