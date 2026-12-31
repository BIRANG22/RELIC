# Run with PowerShell 7. Use temporary files and a simulated legacy registry.
$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw "$PSScriptRoot/../../Project/Scripts/Core/CloudPreferences.cs"
Add-Type -CompilerOptions "/nowarn:1701" -ReferencedAssemblies "$PSHOME/Newtonsoft.Json.dll" -TypeDefinition ($source + @"
namespace UnityEngine {
    public enum RuntimeInitializeLoadType { BeforeSceneLoad, SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethod : Attribute {
        public RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType t) {}
    }
    public static class Debug { public static int Errors; public static void LogError(string s) => Errors++; }
    public static class Application { public static string persistentDataPath; }
    public static class PlayerPrefs {
        public static bool HasKey(string key) => true;
        public static int GetInt(string key) => 7;
        public static string GetString(string key) => "ko";
        public static float GetFloat(string key) => 0.25f;
    }
}
public enum BattleShortcutAction { Move }
public class BattleKeyboardShortcutBindings {
    public static string GetPreferenceKey(BattleShortcutAction a) => "BattleShortcut." + a;
}
public class GamepadControlProfile { public enum Binding { Confirm } }
"@)
$dir = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString())
[UnityEngine.Application]::persistentDataPath = $dir
try {
    $profile = [CloudPreferences]::Profile
    $options = [CloudPreferences]::Options
    $key = 'TrialUnlock.Stage3ClearCount'
    if ($profile.GetInt($key,0) -ne 7 -or $options.HasKey($key)) { throw 'Profile migration' }
    if ($options.GetString('SelectedLanguage','') -ne 'ko' -or $options.GetFloat('Brightness',0) -ne 0.25) { throw 'Options migration' }
    foreach ($binding in 'Gamepad.Binding.v1.Confirm','BattleShortcut.Move') {
        if ($options.GetInt($binding,0) -ne 7) { throw $binding }
    }
    $profile.DeleteKey($key)
    $profile.SetInt('Dustium.TutorialSeen',1)
    $profile.Save()
    $path = Join-Path $dir 'relic-profile.json'
    $reload = [PreferenceFile]::new($path, { throw 'Unexpected reimport' })
    if ($reload.HasKey($key) -or $reload.GetInt('Dustium.TutorialSeen',0) -ne 1) { throw 'Reload' }
    [IO.File]::WriteAllText($path,'broken')
    $broken = [PreferenceFile]::new($path, { throw 'Unexpected reimport' })
    $broken.Save()
    if ([IO.File]::ReadAllText($path) -ne 'broken' -or [UnityEngine.Debug]::Errors -ne 1) { throw 'Corruption protection' }
    'Migration, isolation, reload, reset and corruption checks passed'
} finally {
    foreach ($name in 'relic-profile.json','relic-settings.json') { [IO.File]::Delete((Join-Path $dir $name)) }
    if ([IO.Directory]::Exists($dir)) { [IO.Directory]::Delete($dir) }
}
