// IAPManagerPF.cs
// Core IAP manager — handles Steam microtransactions via PlayFab + virtual currency purchases.
// Attach to a persistent GameObject in your first scene.

using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;
using System;
using System.Collections.Generic;

#if UNITY_STANDALONE
using Steamworks;
#endif

public class IAPManagerPF : MonoBehaviour
{
    public static IAPManagerPF Instance { get; private set; }

    private List<CatalogItem> _cachedCatalog;

#if UNITY_STANDALONE
    private Callback<MicroTxnAuthorizationResponse_t> _microTxnCallback;
    private string _pendingOrderId;
    private Action _pendingOnComplete;
    private Action<string> _pendingOnError;
#endif

    // ────────────────────────────────────────────
    // LIFECYCLE
    // ────────────────────────────────────────────

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

#if UNITY_STANDALONE
    void Update()
    {
        if (!SteamManager.Initialized) return;

        // Required every frame for Steam callbacks (including MicroTxn response)
        // Note: SteamManager also calls RunCallbacks — this is a safety net
        // BOverlayNeedsPresent is critical for VR overlay rendering
        if (SteamUtils.BOverlayNeedsPresent())
        {
            // Checking this flag signals Steam to present the overlay frame in VR
        }
    }
#endif

    // ────────────────────────────────────────────
    // INIT — Steam ticket → PlayFab login
    // ────────────────────────────────────────────

    public void Initialize(Action onReady, Action<string> onError)
    {
#if UNITY_STANDALONE
        if (!SteamManager.Initialized)
        {
            onError?.Invoke("Steam is not initialized.");
            return;
        }

        if (!SteamUtils.IsOverlayEnabled())
            Debug.LogWarning("[IAPManagerPF] Steam overlay is not enabled — purchase overlay may not appear in VR.");

        SteamAuthHelper.Instance.GetSteamAuthTicket(
            onSuccess: ticket =>
            {
                PlayFabManager.Instance.LoginWithSteam(ticket, onReady, onError);
            },
            onError: err => onError?.Invoke("Failed to get Steam ticket: " + err)
        );
#else
        onError?.Invoke("Steam IAP not supported on this platform.");
#endif
    }

    // ────────────────────────────────────────────
    // CATALOG
    // ────────────────────────────────────────────

    public void GetCatalogItems(string catalogVersion,
        Action<List<CatalogItem>> onSuccess, Action<string> onError)
    {
        PlayFabClientAPI.GetCatalogItems(
            new GetCatalogItemsRequest { CatalogVersion = catalogVersion },
            result => onSuccess?.Invoke(result.Catalog),
            error => onError?.Invoke(error.GenerateErrorReport())
        );
    }

    public void LoadCatalog(string catalogVersion, Action onReady, Action<string> onError)
    {
        GetCatalogItems(catalogVersion,
            items => { _cachedCatalog = items; onReady?.Invoke(); },
            onError
        );
    }

    // ────────────────────────────────────────────
    // VIRTUAL CURRENCY PURCHASE (GC)
    // ────────────────────────────────────────────

    public void PurchaseItemWithGC(string itemId, string catalogVersion,
        Action onComplete, Action<string> onError)
    {
        var item = _cachedCatalog?.Find(i => i.ItemId == itemId);
        if (item == null) { onError?.Invoke($"Item '{itemId}' not found in cached catalog."); return; }

        if (!item.VirtualCurrencyPrices.TryGetValue("GC", out uint price))
        {
            onError?.Invoke($"Item '{itemId}' has no GC price."); return;
        }

        PlayFabClientAPI.PurchaseItem(new PurchaseItemRequest
        {
            CatalogVersion = catalogVersion,
            ItemId = itemId,
            VirtualCurrency = "GC",
            Price = (int)price
        },
        result =>
        {
            Debug.Log($"[IAPManagerPF] GC purchase success: {itemId} for {price} GC");
            onComplete?.Invoke();
        },
        error =>
        {
            Debug.LogError($"[IAPManagerPF] GC purchase failed: {error.GenerateErrorReport()}");
            onError?.Invoke(error.GenerateErrorReport());
        });
    }

    // ────────────────────────────────────────────
    // REAL MONEY PURCHASE (Steam microtransaction)
    // ────────────────────────────────────────────

#if UNITY_STANDALONE
    public void BuyWithSteam(string itemId, string catalogVersion,
        Action onComplete, Action<string> onError)
    {
        // Overlay check — warn but don't block (overlay may still work in VR)
        if (!SteamUtils.IsOverlayEnabled())
            Debug.LogWarning("[IAPManagerPF] Steam overlay not enabled — purchase overlay may not appear.");

        // Register callback for when player approves/cancels in Steam overlay
        _microTxnCallback = Callback<MicroTxnAuthorizationResponse_t>.Create(OnMicroTxnResponse);

        StartSteamPurchase(itemId, catalogVersion,
            onOrderCreated: orderId =>
            {
                _pendingOrderId    = orderId;
                _pendingOnComplete = onComplete;
                _pendingOnError    = onError;

                PayWithSteam(orderId,
                    onSuccess: () =>
                    {
                        Debug.Log("[IAPManagerPF] PayForPurchase success — waiting for player to approve in Steam overlay...");
                    },
                    onError: err =>
                    {
                        CleanupPendingPurchase();
                        onError?.Invoke(err);
                    }
                );
            },
            onError: err =>
            {
                CleanupPendingPurchase();
                onError?.Invoke(err);
            }
        );
    }

    private void OnMicroTxnResponse(MicroTxnAuthorizationResponse_t response)
    {
        _microTxnCallback?.Dispose();
        _microTxnCallback = null;

        if (response.m_bAuthorized == 1)
        {
            Debug.Log("[IAPManagerPF] Player approved Steam payment — confirming with PlayFab...");
            ConfirmSteamPurchase(_pendingOrderId, _pendingOnComplete, _pendingOnError);
        }
        else
        {
            Debug.Log("[IAPManagerPF] Player cancelled Steam payment.");
            _pendingOnError?.Invoke("Purchase cancelled by player.");
        }

        _pendingOrderId    = null;
        _pendingOnComplete = null;
        _pendingOnError    = null;
    }

    public void StartSteamPurchase(string itemId, string catalogVersion,
        Action<string> onOrderCreated, Action<string> onError)
    {
        PlayFabClientAPI.StartPurchase(new StartPurchaseRequest
        {
            CatalogVersion = catalogVersion,
            Items = new List<ItemPurchaseRequest>
            {
                new ItemPurchaseRequest { ItemId = itemId, Quantity = 1 }
            }
        },
        result =>
        {
            Debug.Log($"[IAPManagerPF] Order created: {result.OrderId}");
            onOrderCreated?.Invoke(result.OrderId);
        },
        error =>
        {
            Debug.LogError($"[IAPManagerPF] StartPurchase failed: {error.GenerateErrorReport()}");
            onError?.Invoke(error.GenerateErrorReport());
        });
    }

    public void PayWithSteam(string orderId, Action onSuccess, Action<string> onError)
    {
        Debug.Log($"[IAPManagerPF] SteamOverlayEnabled: {SteamUtils.IsOverlayEnabled()}");
        Debug.Log($"[IAPManagerPF] SteamInitialized: {SteamManager.Initialized}");

        PlayFabClientAPI.PayForPurchase(new PayForPurchaseRequest
        {
            OrderId      = orderId,
            ProviderName = "Steam",
            Currency     = "RM"   // "RM" = Real Money virtual currency in your PlayFab catalog
        },
        result =>
        {
            Debug.Log($"[IAPManagerPF] PayForPurchase success — Status: {result.Status}");
            Debug.Log($"[IAPManagerPF] ProviderData: {result.ProviderData}");
            onSuccess?.Invoke();
        },
        error =>
        {
            Debug.LogError($"[IAPManagerPF] PayForPurchase failed: {error.GenerateErrorReport()}");
            onError?.Invoke(error.GenerateErrorReport());
        });
    }

    public void ConfirmSteamPurchase(string orderId, Action onSuccess, Action<string> onError)
    {
        PlayFabClientAPI.ConfirmPurchase(new ConfirmPurchaseRequest { OrderId = orderId },
        result =>
        {
            Debug.Log($"[IAPManagerPF] Purchase confirmed — items granted: {result.Items.Count}");
            onSuccess?.Invoke();
        },
        error =>
        {
            Debug.LogError($"[IAPManagerPF] ConfirmPurchase failed: {error.GenerateErrorReport()}");
            onError?.Invoke(error.GenerateErrorReport());
        });
    }

    private void CleanupPendingPurchase()
    {
        _microTxnCallback?.Dispose();
        _microTxnCallback  = null;
        _pendingOrderId    = null;
        _pendingOnComplete = null;
        _pendingOnError    = null;
    }

#else
    // ── Platform stubs so non-standalone platforms compile cleanly ──
    public void BuyWithSteam(string itemId, string catalogVersion,
        Action onComplete, Action<string> onError)
        => onError?.Invoke("Steam purchases not supported on this platform.");

    public void StartSteamPurchase(string itemId, string catalogVersion,
        Action<string> onOrderCreated, Action<string> onError)
        => onError?.Invoke("Steam not supported on this platform.");

    public void PayWithSteam(string orderId, Action onSuccess, Action<string> onError)
        => onError?.Invoke("Steam not supported on this platform.");

    public void ConfirmSteamPurchase(string orderId, Action onSuccess, Action<string> onError)
        => onError?.Invoke("Steam not supported on this platform.");
#endif

    // ────────────────────────────────────────────
    // EDITOR DEBUG
    // ────────────────────────────────────────────

#if UNITY_EDITOR && UNITY_STANDALONE
    public void DEBUG_SimulateSteamApproval()
    {
        if (string.IsNullOrEmpty(_pendingOrderId))
        {
            Debug.LogWarning("[IAPManagerPF] No pending order to confirm.");
            return;
        }
        Debug.Log("[IAPManagerPF] DEBUG: Simulating Steam approval...");
        ConfirmSteamPurchase(_pendingOrderId, _pendingOnComplete, _pendingOnError);
        _pendingOrderId    = null;
        _pendingOnComplete = null;
        _pendingOnError    = null;
    }
#else
    public void DEBUG_SimulateSteamApproval()
        => Debug.LogWarning("[IAPManagerPF] DEBUG_SimulateSteamApproval only works in Unity Editor on Standalone.");
#endif
}
