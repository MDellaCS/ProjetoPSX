using System;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Spawn temporario de desenvolvimento: F8 grava a pose atual do Player e
/// segurar F8 apaga. O GameSceneLoader usa o ponto ao entrar no Play.
/// Fica em PlayerPrefs, separado dos saves do jogo.
/// </summary>
public sealed class DebugSpawnPoint : MonoBehaviour
{
    private const string Key = "ProjetoPSX.Debug.SpawnPoint";
    private const float ClearHoldSeconds = .6f;

    [Serializable]
    internal sealed class Data
    {
        public string scenePath;
        public Vector3 position;
        public Quaternion rotation;
    }

    private bool pressing;
    private float pressedAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (!Debug.isDebugBuild || FindAnyObjectByType<DebugSpawnPoint>() != null)
            return;
        GameObject host = new("Debug Spawn Point (Persistent)");
        DontDestroyOnLoad(host);
        host.AddComponent<DebugSpawnPoint>();
    }

    internal static bool TryLoad(out Data data)
    {
        data = null;
        if (!Debug.isDebugBuild) return false;
        string json = PlayerPrefs.GetString(Key, string.Empty);
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            data = JsonUtility.FromJson<Data>(json);
        }
        catch (ArgumentException exception)
        {
            Debug.LogWarning("[Debug Spawn] Dados invalidos ignorados: " + exception.Message);
        }
        return data != null && !string.IsNullOrWhiteSpace(data.scenePath);
    }

    private void Update()
    {
        if (GameInput.DebugSpawnPointPressed)
        {
            pressing = true;
            pressedAt = Time.unscaledTime;
        }
        if (!pressing) return;

        if (GameInput.DebugSpawnPointHeld)
        {
            if (Time.unscaledTime - pressedAt < ClearHoldSeconds) return;
            pressing = false;
            Clear();
            return;
        }

        pressing = false;
        Save();
    }

    private static void Save()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null || PauseMenuHUD.IsMainMenuOpen || CutsceneController.IsPlaying ||
            (player.TryGetComponent(out PlayerState state) && state.IsDead()))
        {
            Debug.LogWarning("[Debug Spawn] Nao e possivel criar o spawn agora.");
            return;
        }

        Data data = new()
        {
            scenePath = SceneManager.GetActiveScene().path,
            position = player.transform.position,
            rotation = player.transform.rotation
        };
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        Debug.Log($"[Debug Spawn] Criado em {data.position} ({data.scenePath}).");
    }

    private static void Clear()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
        Debug.Log("[Debug Spawn] Removido.");
    }
}
