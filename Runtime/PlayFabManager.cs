// PlayFabManager.cs
// Handles PlayFab title initialization and Steam login.
// Attach to a persistent GameObject in your first scene.

using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;
using System;

public class PlayFabManager : MonoBehaviour
{
    public static PlayFabManager Instance { get; private set; }

    public bool IsLoggedIn { get; private set; }

    [Header("PlayFab Settings")]
    [Tooltip("Your PlayFab Title ID from the dashboard")]
    [SerializeField] private string titleId = "18D8DE";

    [Header("Dev Settings")]
    [Tooltip("Enable ONLY in editor for testing without Steam. Must be FALSE in builds.")]
    [SerializeField] private bool useDevLogin = false;
    [SerializeField] private string devCustomId = "dev-test-001";

    // ────────────────────────────────────────────
    // LIFECYCLE
    // ────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        PlayFabSettings.staticSettings.TitleId = titleId;
    }

    // ────────────────────────────────────────────
    // LOGIN
    // ────────────────────────────────────────────

    /// <summary>
    /// Logs into PlayFab using a Steam auth ticket.
    /// Falls back to CustomID login if useDevLogin is true (editor only).
    /// </summary>
    public void LoginWithSteam(string steamTicket, Action onSuccess, Action<string> onFailure)
    {
        if (useDevLogin)
        {
            Debug.LogWarning("[PlayFabManager] DEV MODE: Using CustomID login instead of Steam. Disable for builds!");
            LoginWithCustomId(onSuccess, onFailure);
            return;
        }

        PlayFabClientAPI.LoginWithSteam(new LoginWithSteamRequest
        {
            SteamTicket   = steamTicket,
            CreateAccount = true
        },
        result =>
        {
            IsLoggedIn = true;
            Debug.Log($"[PlayFabManager] Steam login success. PlayFabId: {result.PlayFabId}");
            onSuccess?.Invoke();
        },
        error =>
        {
            IsLoggedIn = false;
            Debug.LogError($"[PlayFabManager] Steam login failed: {error.GenerateErrorReport()}");
            onFailure?.Invoke(error.GenerateErrorReport());
        });
    }

    // ────────────────────────────────────────────
    // DEV LOGIN (editor only)
    // ────────────────────────────────────────────

    private void LoginWithCustomId(Action onSuccess, Action<string> onFailure)
    {
        PlayFabClientAPI.LoginWithCustomID(new LoginWithCustomIDRequest
        {
            CustomId      = devCustomId,
            CreateAccount = true
        },
        result =>
        {
            IsLoggedIn = true;
            Debug.Log($"[PlayFabManager] Dev (CustomID) login success. PlayFabId: {result.PlayFabId}");
            onSuccess?.Invoke();
        },
        error =>
        {
            IsLoggedIn = false;
            Debug.LogError($"[PlayFabManager] Dev login failed: {error.GenerateErrorReport()}");
            onFailure?.Invoke(error.GenerateErrorReport());
        });
    }

    // ────────────────────────────────────────────
    // LOGOUT
    // ────────────────────────────────────────────

    public void Logout()
    {
        PlayFabClientAPI.ForgetAllCredentials();
        IsLoggedIn = false;
        Debug.Log("[PlayFabManager] Logged out.");
    }
}
