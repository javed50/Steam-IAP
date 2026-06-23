// PlayFabLoginBootstrapper.cs
// Attach to ONE persistent GameObject in your first/main scene.
// Handles PlayFab login ONCE at game start via Steam.
// All IAPButtonSteam / IAPButtonATMSteam buttons just wait for IsLoginComplete.
// DontDestroyOnLoad — stays active across scene changes.

using UnityEngine;
using System.Collections;
using PlayFab;

public class PlayFabLoginBootstrapper : MonoBehaviour
{
    public static PlayFabLoginBootstrapper Instance { get; private set; }

    /// <summary>True once PlayFab login has succeeded.</summary>
    public static bool IsLoginComplete { get; private set; } = false;

    /// <summary>True if PlayFab login failed — buttons should abort waiting.</summary>
    public static bool IsLoginFailed   { get; private set; } = false;

    [Header("Optional UI")]
    [Tooltip("Assign a TMP_Text to show login status on screen (optional).")]
    public TMPro.TMP_Text statusText;

    // ────────────────────────────────────────────
    // LIFECYCLE
    // ────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // Reset static flags on each play session (important for editor hot-reload)
        IsLoginComplete = false;
        IsLoginFailed   = false;
    }

    void Start()
    {
        // Already logged in (editor recompile / domain reload case)
        if (PlayFabClientAPI.IsClientLoggedIn())
        {
            Log("Already logged in to PlayFab.");
            IsLoginComplete = true;
            return;
        }

        StartCoroutine(WaitForManagersThenLogin());
    }

    // ────────────────────────────────────────────
    // LOGIN FLOW
    // ────────────────────────────────────────────

    IEnumerator WaitForManagersThenLogin()
    {
        Log("Waiting for managers...");

        // Wait for both managers to be ready
        while (IAPManagerPF.Instance == null || PlayFabManager.Instance == null)
            yield return null;

#if UNITY_STANDALONE
        // Wait for SteamManager to initialize
        while (!SteamManager.Initialized)
        {
            Log("Waiting for Steam...");
            yield return new WaitForSeconds(0.5f);
        }
        Log("Steam ready. Logging in to PlayFab...");
#endif

        IAPManagerPF.Instance.Initialize(
            onReady: () =>
            {
                IsLoginComplete = true;
                IsLoginFailed   = false;
                Log("PlayFab login successful. IAP buttons are ready.");
            },
            onError: err =>
            {
                IsLoginComplete = false;
                IsLoginFailed   = true;
                Log($"PlayFab login FAILED: {err}");
            }
        );
    }

    // ────────────────────────────────────────────
    // HELPER
    // ────────────────────────────────────────────

    void Log(string msg)
    {
        Debug.Log($"[PlayFabLoginBootstrapper] {msg}");
        if (statusText != null) statusText.text = msg;
    }
}
