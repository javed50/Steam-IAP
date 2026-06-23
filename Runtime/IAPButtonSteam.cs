// IAPButtonSteam.cs
// ATM-style IAP — player pays real money via Steam, receives virtual currency (e.g. GC coins).
// Multiple purchases allowed (no ownership check — currency is consumable).
// Attach to a physical object in the VR scene.
// Triggered by a collider tagged "FingerTag" (VR finger/hand).
// LOGIN IS HANDLED BY PlayFabLoginBootstrapper — this script only waits.

using UnityEngine;
using UnityEngine.Events;
using PlayFab;
using PlayFab.ClientModels;
using System.Collections;

public class IAPButtonSteam : MonoBehaviour
{
    [Header("Item Settings")]
    [Tooltip("Must match ItemId in your PlayFab catalog exactly.")]
    public string sku;
    public string catalogVersion = "Main";

    [Header("Currency Settings")]
    [Tooltip("PlayFab virtual currency code to grant on purchase (e.g. GC).")]
    public string virtualCurrencyID;
    [Tooltip("Amount of virtual currency to grant on successful purchase.")]
    public int amount;

    [Header("Audio")]
    public AudioClip purchaseSound;

    [Header("Events")]
    [Tooltip("Called after currency is successfully granted. Hook up your UI refresh here.")]
    public UnityEvent onPurchaseComplete;

    [Header("Debug")]
    public bool testMode = false;

    private AudioSource _audioSource;
    private bool _isProcessing  = false;
    private bool _itemValidated = false;

    // ────────────────────────────────────────────
    // LIFECYCLE
    // ────────────────────────────────────────────

    void Start()
    {
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();
    }

    void OnEnable()
    {
        StartCoroutine(WaitForLoginThenValidate());
    }

    // ────────────────────────────────────────────
    // INIT — waits for login, then validates item
    // ────────────────────────────────────────────

    IEnumerator WaitForLoginThenValidate()
    {
        while (IAPManagerPF.Instance == null)
            yield return null;

        while (!PlayFabLoginBootstrapper.IsLoginComplete && !PlayFabLoginBootstrapper.IsLoginFailed)
            yield return new WaitForSeconds(0.3f);

        if (PlayFabLoginBootstrapper.IsLoginFailed)
        {
            Debug.LogError($"[IAPButtonATMSteam] Login failed — cannot validate item: {sku}");
            yield break;
        }

        ValidateCatalogItem();
    }

    // ────────────────────────────────────────────
    // CATALOG VALIDATION
    // ────────────────────────────────────────────

    void ValidateCatalogItem()
    {
        if (_itemValidated) return;

        IAPManagerPF.Instance.LoadCatalog(catalogVersion,
            onReady: () =>
            {
                IAPManagerPF.Instance.GetCatalogItems(catalogVersion,
                    onSuccess: items =>
                    {
                        foreach (var item in items)
                        {
                            if (item.ItemId == sku)
                            {
                                _itemValidated = true;
                                Debug.Log($"[IAPButtonATMSteam] Item '{sku}' validated in catalog '{catalogVersion}'.");
                                return;
                            }
                        }
                        Debug.LogError($"[IAPButtonATMSteam] Item '{sku}' NOT found in catalog '{catalogVersion}'. Check sku in Inspector.");
                    },
                    onError: err => Debug.LogError($"[IAPButtonATMSteam] Catalog fetch failed: {err}")
                );
            },
            onError: err => Debug.LogError($"[IAPButtonATMSteam] LoadCatalog failed: {err}")
        );
    }

    // ────────────────────────────────────────────
    // TRIGGER — FingerTag collider enters
    // ────────────────────────────────────────────

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("FingerTag")) return;

        if (testMode)
            Debug.Log("[IAPButtonATMSteam] Test Mode active — triggering purchase.");

        TriggerPurchase();
    }

    // ────────────────────────────────────────────
    // PURCHASE LOGIC
    // ────────────────────────────────────────────

    [ContextMenu("ATM — Trigger Purchase (Debug)")]
    void TriggerPurchase()
    {
        if (_isProcessing) return;

        if (!_itemValidated)
        {
            Debug.LogWarning("[IAPButtonATMSteam] Item not validated yet, please wait...");
            return;
        }

        if (IAPManagerPF.Instance == null) return;

        if (!PlayFabClientAPI.IsClientLoggedIn())
        {
            Debug.LogWarning("[IAPButtonATMSteam] Not logged in to PlayFab.");
            return;
        }

        _isProcessing = true;
        Debug.Log($"[IAPButtonATMSteam] Opening Steam payment for sku: {sku}");

        IAPManagerPF.Instance.BuyWithSteam(sku, catalogVersion,
            onComplete: () =>
            {
                Debug.Log($"[IAPButtonATMSteam] Steam purchase success: {sku} — granting {amount} {virtualCurrencyID}");
                AddVirtualCurrency();
            },
            onError: err =>
            {
                _isProcessing = false;
                Debug.LogError($"[IAPButtonATMSteam] Steam purchase failed: {err}");
            }
        );
    }

    // ────────────────────────────────────────────
    // GRANT VIRTUAL CURRENCY
    // ────────────────────────────────────────────

    void AddVirtualCurrency()
    {
        PlayFabClientAPI.AddUserVirtualCurrency(new AddUserVirtualCurrencyRequest
        {
            Amount          = amount,
            VirtualCurrency = virtualCurrencyID
        },
        result =>
        {
            Debug.Log($"[IAPButtonATMSteam] Granted {amount} {virtualCurrencyID}. New balance: {result.Balance}");

            if (purchaseSound != null && _audioSource != null)
                _audioSource.PlayOneShot(purchaseSound);

            // Fire UnityEvent — hook up your currency UI refresh in Inspector
            onPurchaseComplete?.Invoke();

            _isProcessing = false;
        },
        error =>
        {
            Debug.LogError($"[IAPButtonATMSteam] Virtual currency grant failed: {error.GenerateErrorReport()}");
            _isProcessing = false;
        });
    }

    // ────────────────────────────────────────────
    // EDITOR DEBUG
    // ────────────────────────────────────────────

#if UNITY_EDITOR
    [ContextMenu("DEBUG - Simulate Steam Approval")]
    void DEBUG_SimulateApproval()
    {
        if (IAPManagerPF.Instance == null) { Debug.LogWarning("[IAPButtonATMSteam] IAPManagerPF.Instance is null."); return; }
        Debug.Log("[IAPButtonATMSteam] DEBUG — Simulating Steam approval.");
        IAPManagerPF.Instance.DEBUG_SimulateSteamApproval();
    }
#endif
}
