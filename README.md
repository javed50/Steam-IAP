# Steam PlayFab IAP

Steam microtransactions via PlayFab for Unity VR games.

## Installation

### Via Unity Package Manager (Recommended)
1. Open Unity → Window → Package Manager
2. Click **+** → **Add package from git URL**
3. Enter: `https://github.com/javed50/SteamPlayFabIAP.git`

### Manual
Clone this repo and copy the `Runtime/` scripts into your project.

## Dependencies
- [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET)
- [PlayFab Unity SDK](https://github.com/PlayFab/UnitySDK)
- Unity 6000.0.57f1+
- TextMeshPro

## Setup

### Scene Setup
Add these components to ONE persistent GameObject in your first scene:
- `SteamAuthHelper`
- `PlayFabManager`
- `IAPManagerPF`
- `PlayFabLoginBootstrapper`
- `SteamManager` (from Steamworks.NET)

### PlayFab Dashboard
- Set your Title ID in `PlayFabManager` Inspector
- Add-ons → Steam: add Publisher Web API Key + App ID
- Catalog items need a price under `VirtualCurrencyPrices["RM"]`
  - `RM` = Real Money virtual currency (maps to USD via Steam)
  - Value in cents (e.g. `199` = $1.99)

### Steamworks Dashboard
- Enable In-Game Purchases for your App ID
- Add Publisher Web API Key under Users & Permissions

### steam_appid.txt
Place next to your `.exe` containing just your App ID.

### VR Buttons
- Add `IAPButtonSteam` for one-time item purchases
- Add `IAPButtonATMSteam` for real money → virtual currency (ATM style)
- Tag your VR finger collider as `FingerTag`

## Purchase Flow
```
FingerTag enters button
    → StartPurchase (PlayFab)
    → PayForPurchase (PlayFab → Steam)
    → Steam overlay appears in VR
    → Player approves
    → MicroTxnAuthorizationResponse_t fires
    → ConfirmPurchase (PlayFab)
    → Item/currency granted
```

## Author
Professor — https://github.com/javed50
