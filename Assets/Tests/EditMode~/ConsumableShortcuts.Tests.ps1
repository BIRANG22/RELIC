$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '../../Project/Scripts'
$source=Get-Content -Raw "$root/BattleCharacterPanelUI.cs"
$bindings=[regex]::Match($source,'(?ms)^public enum BattleShortcutAction.*?public static class BattleKeyboardShortcutBindings.*?^}').Value
$panel=Get-Content -Raw "$root/Gameplay/Scene/Battle/BattleRoom/Relic/BattleConsumablePanelUI.cs"
$getKey=[regex]::Match($panel,'(?s)internal static KeyCode GetSlotShortcut.*?;').Value
# Exercise production binding logic with isolated preferences, never the editor save.
Add-Type @"
using System;
using System.Collections.Generic;
using B = BattleKeyboardShortcutBindings;
public enum KeyCode { None,F,G,Z,Q,W,E,R,Alpha0,Alpha1,Alpha2,Alpha3,Alpha9=30,Keypad0,Keypad9=41,A,D,Space,F1,F2,F3,F4,LeftControl,RightControl,LeftShift,RightShift,LeftAlt,RightAlt,Return,Mouse1,Mouse2 }
static class CloudPreferences { public static class Options {
    static readonly Dictionary<string,int> values = new();
    public static int GetInt(string k,int fallback) => values.TryGetValue(k,out int v) ? v : fallback;
    public static void SetInt(string k,int v) => values[k]=v;
    public static void DeleteKey(string k) => values.Remove(k);
    public static void Save() {}
} }
$bindings
public static class ConsumableCheck {
    $getKey
    public static void Run(){
        var cancel = BattleShortcutAction.CancelReservation;
        if (B.Undo != KeyCode.Z || B.Get(cancel) != KeyCode.Mouse1) throw new Exception("cancel defaults");
        B.Set(cancel, KeyCode.Mouse2);
        if (B.Undo != KeyCode.Z || B.Get(cancel) != KeyCode.Mouse2) throw new Exception("independent cancel");
        B.Set(BattleShortcutAction.Undo, KeyCode.Mouse2);
        if (!B.IsDuplicate(cancel) || !B.IsDuplicate(BattleShortcutAction.Undo)) throw new Exception("cancel conflict");
        B.ResetAll();
        if (B.Undo != KeyCode.Z || B.Get(cancel) != KeyCode.Mouse1) throw new Exception("cancel reset");
        var keys = new KeyCode[4];
        B.Changed += a => {
            int i = a - BattleShortcutAction.Consumable01;
            if (i>=0 && i<4) keys[i]=GetSlotShortcut(i);
        };
        for(int i=0;i<4;i++){
            var action=BattleShortcutAction.Consumable01+i;
            if(GetSlotShortcut(i)!=KeyCode.F1+i) throw new Exception("default");
            B.Set(action,KeyCode.Q);
            if(keys[i]!=KeyCode.Q || !B.IsDuplicate(action) || !B.IsDuplicate(BattleShortcutAction.Skill01))
                throw new Exception("conflict or refresh");
            if(CloudPreferences.Options.GetInt(B.GetPreferenceKey(action),-1)!=(int)KeyCode.Q || !B.HasCustomBindings())
                throw new Exception("save");
        }
        B.ResetAll();
        for(int i=0;i<4;i++)
            if(keys[i]!=KeyCode.F1+i || B.HasCustomBindings()) throw new Exception("reset");
    }
}
"@
[ConsumableCheck]::Run()
'4 slots passed: defaults, saved keys, duplicate detection, notifications, reset'
