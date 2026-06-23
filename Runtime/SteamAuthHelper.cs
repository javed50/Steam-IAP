// SteamAuthHelper.cs
// Handles Steam auth ticket generation for PlayFab login and IAP.
// Attach to a persistent GameObject in your first scene.

using UnityEngine;
using System;

#if UNITY_STANDALONE
using Steamworks;
#endif

public class SteamAuthHelper : MonoBehaviour
{
    public static SteamAuthHelper Instance { get; private set; }

#if UNITY_STANDALONE
    private HAuthTicket _authTicket = HAuthTicket.Invalid;
#endif

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    // ────────────────────────────────────────────
    // PUBLIC API
    // ────────────────────────────────────────────

    /// <summary>
    /// Gets a Steam auth ticket as a hex string for PlayFab LoginWithSteam.
    /// Cancels any previously active ticket before requesting a new one.
    /// </summary>
    public void GetSteamAuthTicket(Action<string> onSuccess, Action<string> onError)
    {
#if UNITY_STANDALONE
        if (!SteamManager.Initialized)
        {
            onError?.Invoke("Steam is not initialized.");
            return;
        }

        // Cancel old ticket if one exists
        if (_authTicket != HAuthTicket.Invalid)
        {
            SteamUser.CancelAuthTicket(_authTicket);
            _authTicket = HAuthTicket.Invalid;
        }

        byte[] ticketData = new byte[1024];
        uint ticketLength = 0;
        SteamNetworkingIdentity steamNetworkingIdentity = new SteamNetworkingIdentity();

        _authTicket = SteamUser.GetAuthSessionTicket(ticketData, ticketData.Length, out ticketLength, ref steamNetworkingIdentity);

        if (_authTicket == HAuthTicket.Invalid || ticketLength == 0)
        {
            onError?.Invoke("Failed to get Steam auth ticket — invalid handle or zero length.");
            return;
        }

        // Convert to hex string (PlayFab format)
        string hexTicket = BitConverter.ToString(ticketData, 0, (int)ticketLength).Replace("-", "");
        Debug.Log($"[SteamAuthHelper] Auth ticket obtained. Length: {ticketLength}");
        onSuccess?.Invoke(hexTicket);
#else
        onError?.Invoke("Steam not supported on this platform.");
#endif
    }

    /// <summary>
    /// Cancels the active auth ticket. Call on logout or app quit.
    /// </summary>
    public void CancelAuthTicket()
    {
#if UNITY_STANDALONE
        if (_authTicket != HAuthTicket.Invalid)
        {
            SteamUser.CancelAuthTicket(_authTicket);
            _authTicket = HAuthTicket.Invalid;
            Debug.Log("[SteamAuthHelper] Auth ticket cancelled.");
        }
#endif
    }

    void OnDestroy()
    {
        CancelAuthTicket();
    }
}
