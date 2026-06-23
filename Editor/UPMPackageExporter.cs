// UPMPackageExporter.cs
// Custom Editor Window — automatically sets up a UPM-compatible package structure
// from your existing IAP scripts and exports it ready for GitHub.
// Place this file in any Editor/ folder in your project.
// Open via: Tools → Steam PlayFab IAP → Export UPM Package

using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;

public class UPMPackageExporter : EditorWindow
{
    // ────────────────────────────────────────────
    // WINDOW STATE
    // ────────────────────────────────────────────

    private string _packageName        = "com.yourname.steamplayfabiap";
    private string _displayName        = "Steam PlayFab IAP";
    private string _version            = "1.0.0";
    private string _description        = "Steam microtransactions via PlayFab for Unity VR games.";
    private string _unityVersion       = "2021.3";
    private string _authorName         = "Your Name";
    private string _authorEmail        = "you@email.com";
    private string _authorUrl          = "https://github.com/yourusername";

    private string _sourceScriptsFolder = "Assets/Scrips";   // where your scripts currently live
    private string _outputFolder         = "Assets/../UPM_Export"; // outside Assets

    private Vector2 _scroll;
    private List<string> _log = new List<string>();
    private bool _done = false;

    // Scripts to include — add/remove as needed
    private readonly string[] _scriptNames = new string[]
    {
        "SteamAuthHelper.cs",
        "PlayFabManager.cs",
        "IAPManagerPF.cs",
        "PlayFabLoginBootstrapper.cs",
        "IAPButtonSteam.cs",
        "IAPButtonATMSteam.cs"
    };

    // ────────────────────────────────────────────
    // MENU ITEM
    // ────────────────────────────────────────────

    [MenuItem("Tools/Steam PlayFab IAP/Export UPM Package")]
    public static void ShowWindow()
    {
        var window = GetWindow<UPMPackageExporter>("UPM Package Exporter");
        window.minSize = new Vector2(500, 620);
        window.Show();
    }

    // ────────────────────────────────────────────
    // GUI
    // ────────────────────────────────────────────

    void OnGUI()
    {
        GUILayout.Label("Steam PlayFab IAP — UPM Package Exporter", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "This tool copies your IAP scripts into a UPM-compatible folder structure " +
            "and generates package.json + .asmdef files. " +
            "Push the output folder to GitHub — users can then add it via Package Manager → Add package from git URL.",
            MessageType.Info);

        GUILayout.Space(8);

        // ── Package Info ──
        GUILayout.Label("Package Info", EditorStyles.boldLabel);
        _packageName  = EditorGUILayout.TextField(new GUIContent("Package Name",  "Reverse domain format: com.yourname.packagename"), _packageName);
        _displayName  = EditorGUILayout.TextField(new GUIContent("Display Name",  "Shown in Package Manager"), _displayName);
        _version      = EditorGUILayout.TextField(new GUIContent("Version",       "Semantic version: major.minor.patch"), _version);
        _description  = EditorGUILayout.TextField(new GUIContent("Description",   "Short description of the package"), _description);
        _unityVersion = EditorGUILayout.TextField(new GUIContent("Unity Version", "Minimum Unity version e.g. 2021.3"), _unityVersion);

        GUILayout.Space(6);

        // ── Author Info ──
        GUILayout.Label("Author Info", EditorStyles.boldLabel);
        _authorName  = EditorGUILayout.TextField("Name",  _authorName);
        _authorEmail = EditorGUILayout.TextField("Email", _authorEmail);
        _authorUrl   = EditorGUILayout.TextField("URL",   _authorUrl);

        GUILayout.Space(6);

        // ── Paths ──
        GUILayout.Label("Paths", EditorStyles.boldLabel);

        EditorGUILayout.BeginHorizontal();
        _sourceScriptsFolder = EditorGUILayout.TextField(new GUIContent("Source Scripts Folder", "Folder inside Assets where your IAP scripts currently are"), _sourceScriptsFolder);
        if (GUILayout.Button("Browse", GUILayout.Width(60)))
        {
            string path = EditorUtility.OpenFolderPanel("Select Scripts Folder", Application.dataPath, "");
            if (!string.IsNullOrEmpty(path))
                _sourceScriptsFolder = "Assets" + path.Replace(Application.dataPath, "");
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal();
        _outputFolder = EditorGUILayout.TextField(new GUIContent("Output Folder", "Where to create the UPM package (recommended: outside Assets folder)"), _outputFolder);
        if (GUILayout.Button("Browse", GUILayout.Width(60)))
        {
            string path = EditorUtility.OpenFolderPanel("Select Output Folder", Application.dataPath + "/..", "");
            if (!string.IsNullOrEmpty(path))
                _outputFolder = path;
        }
        EditorGUILayout.EndHorizontal();

        GUILayout.Space(6);

        // ── Scripts to include ──
        GUILayout.Label("Scripts to Include:", EditorStyles.boldLabel);
        foreach (var script in _scriptNames)
        {
            bool exists = File.Exists(Path.Combine(Application.dataPath.Replace("Assets", ""), _sourceScriptsFolder, script));
            Color prev = GUI.color;
            GUI.color = exists ? Color.green : Color.red;
            GUILayout.Label($"  {(exists ? "✓" : "✗")}  {script}");
            GUI.color = prev;
        }

        GUILayout.Space(10);

        // ── Export Button ──
        GUI.backgroundColor = _done ? Color.green : Color.cyan;
        if (GUILayout.Button(_done ? "✓ Export Complete! Export Again?" : "Export UPM Package", GUILayout.Height(36)))
        {
            _log.Clear();
            _done = false;
            RunExport();
        }
        GUI.backgroundColor = Color.white;

        GUILayout.Space(6);

        // ── Log ──
        if (_log.Count > 0)
        {
            GUILayout.Label("Log:", EditorStyles.boldLabel);
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.Height(160));
            foreach (var line in _log)
            {
                Color prev = GUI.color;
                GUI.color = line.StartsWith("✗") ? Color.red :
                            line.StartsWith("✓") ? Color.green :
                            line.StartsWith("→") ? Color.yellow : Color.white;
                GUILayout.Label(line, EditorStyles.wordWrappedLabel);
                GUI.color = prev;
            }
            EditorGUILayout.EndScrollView();
        }

        // ── Post-export instructions ──
        if (_done)
        {
            GUILayout.Space(6);
            EditorGUILayout.HelpBox(
                "Next steps:\n" +
                "1. cd into the output folder in terminal\n" +
                "2. git init\n" +
                "3. git add .\n" +
                "4. git commit -m \"Initial UPM package\"\n" +
                "5. Push to GitHub\n\n" +
                "Users install via:\n" +
                "Package Manager → + → Add package from git URL\n" +
                $"→ https://github.com/yourusername/{_displayName.Replace(" ", "")}.git",
                MessageType.Info);
        }
    }

    // ────────────────────────────────────────────
    // EXPORT LOGIC
    // ────────────────────────────────────────────

    void RunExport()
    {
        Log("→ Starting UPM export...");

        // Resolve absolute paths
        string projectRoot   = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string sourceAbs     = Path.GetFullPath(Path.Combine(projectRoot, _sourceScriptsFolder));
        string outputAbs     = Path.GetFullPath(_outputFolder.StartsWith("/") || _outputFolder.Contains(":")
                                   ? _outputFolder
                                   : Path.Combine(projectRoot, _outputFolder));

        string runtimeFolder = Path.Combine(outputAbs, "Runtime");
        string editorFolder  = Path.Combine(outputAbs, "Editor");

        // ── Create folder structure ──
        CreateFolder(outputAbs);
        CreateFolder(runtimeFolder);
        CreateFolder(editorFolder);

        // ── Copy scripts ──
        bool allFound = true;
        foreach (var script in _scriptNames)
        {
            string src  = Path.Combine(sourceAbs, script);
            string dest = Path.Combine(runtimeFolder, script);

            if (!File.Exists(src))
            {
                Log($"✗ Script not found: {src}");
                allFound = false;
                continue;
            }

            File.Copy(src, dest, overwrite: true);
            Log($"✓ Copied: {script}");
        }

        if (!allFound)
            Log("→ Some scripts were missing — check source folder path and script names.");

        // ── Generate package.json ──
        string packageJson = GeneratePackageJson();
        File.WriteAllText(Path.Combine(outputAbs, "package.json"), packageJson);
        Log("✓ Generated: package.json");

        // ── Generate Runtime .asmdef ──
        string asmdefName    = _packageName + ".Runtime";
        string runtimeAsmdef = GenerateRuntimeAsmdef(asmdefName);
        File.WriteAllText(Path.Combine(runtimeFolder, asmdefName + ".asmdef"), runtimeAsmdef);
        Log($"✓ Generated: {asmdefName}.asmdef");

        // ── Generate Editor .asmdef ──
        string editorAsmdefName = _packageName + ".Editor";
        string editorAsmdef     = GenerateEditorAsmdef(editorAsmdefName, asmdefName);
        File.WriteAllText(Path.Combine(editorFolder, editorAsmdefName + ".asmdef"), editorAsmdef);
        Log($"✓ Generated: {editorAsmdefName}.asmdef");

        // ── Copy this exporter script into Editor folder ──
        string thisScript     = Path.Combine(sourceAbs, "Editor", "UPMPackageExporter.cs");
        string thisScriptDest = Path.Combine(editorFolder, "UPMPackageExporter.cs");
        if (File.Exists(thisScript))
        {
            File.Copy(thisScript, thisScriptDest, overwrite: true);
            Log("✓ Copied: UPMPackageExporter.cs → Editor/");
        }

        // ── Generate README.md ──
        string readme = GenerateReadme();
        File.WriteAllText(Path.Combine(outputAbs, "README.md"), readme);
        Log("✓ Generated: README.md");

        // ── Generate .gitignore ──
        string gitignore = "# Unity\n*.meta\nLibrary/\nTemp/\nobj/\n";
        File.WriteAllText(Path.Combine(outputAbs, ".gitignore"), gitignore);
        Log("✓ Generated: .gitignore");

        // ── Generate CHANGELOG.md ──
        string changelog = $"# Changelog\n\n## [{_version}] - {System.DateTime.Now:yyyy-MM-dd}\n- Initial release\n";
        File.WriteAllText(Path.Combine(outputAbs, "CHANGELOG.md"), changelog);
        Log("✓ Generated: CHANGELOG.md");

        Log($"→ Output folder: {outputAbs}");
        Log("✓ Export complete!");
        _done = true;

        AssetDatabase.Refresh();
        EditorUtility.RevealInFinder(outputAbs);
    }

    // ────────────────────────────────────────────
    // FILE GENERATORS
    // ────────────────────────────────────────────

    string GeneratePackageJson()
    {
        return $@"{{
  ""name"": ""{_packageName}"",
  ""version"": ""{_version}"",
  ""displayName"": ""{_displayName}"",
  ""description"": ""{_description}"",
  ""unity"": ""{_unityVersion}"",
  ""author"": {{
    ""name"": ""{_authorName}"",
    ""email"": ""{_authorEmail}"",
    ""url"": ""{_authorUrl}""
  }},
  ""dependencies"": {{}}
}}";
    }

    string GenerateRuntimeAsmdef(string asmdefName)
    {
        return $@"{{
  ""name"": ""{asmdefName}"",
  ""rootNamespace"": """",
  ""references"": [],
  ""includePlatforms"": [],
  ""excludePlatforms"": [],
  ""allowUnsafeCode"": false,
  ""overrideReferences"": false,
  ""precompiledReferences"": [],
  ""autoReferenced"": true,
  ""defineConstraints"": [],
  ""versionDefines"": [],
  ""noEngineReferences"": false
}}";
    }

    string GenerateEditorAsmdef(string editorAsmdefName, string runtimeAsmdefName)
    {
        return $@"{{
  ""name"": ""{editorAsmdefName}"",
  ""rootNamespace"": """",
  ""references"": [
    ""{runtimeAsmdefName}""
  ],
  ""includePlatforms"": [
    ""Editor""
  ],
  ""excludePlatforms"": [],
  ""allowUnsafeCode"": false,
  ""overrideReferences"": false,
  ""precompiledReferences"": [],
  ""autoReferenced"": false,
  ""defineConstraints"": [],
  ""versionDefines"": [],
  ""noEngineReferences"": false
}}";
    }

    string GenerateReadme()
    {
        return $@"# {_displayName}

{_description}

## Installation

### Via Unity Package Manager (Recommended)
1. Open Unity → Window → Package Manager
2. Click **+** → **Add package from git URL**
3. Enter: `{_authorUrl}/{_displayName.Replace(" ", "")}.git`

### Manual
Clone this repo and copy the `Runtime/` scripts into your project.

## Dependencies
- [Steamworks.NET](https://github.com/rlabrecque/Steamworks.NET)
- [PlayFab Unity SDK](https://github.com/PlayFab/UnitySDK)
- Unity {_unityVersion}+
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
- Catalog items need a price under `VirtualCurrencyPrices[""RM""]`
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
{_authorName} — {_authorUrl}
";
    }

    // ────────────────────────────────────────────
    // HELPERS
    // ────────────────────────────────────────────

    void CreateFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
            Log($"✓ Created folder: {Path.GetFileName(path)}/");
        }
        else
        {
            Log($"→ Folder exists: {Path.GetFileName(path)}/");
        }
    }

    void Log(string msg)
    {
        _log.Add(msg);
        Debug.Log($"[UPMExporter] {msg}");
        Repaint();
    }
}