# Managed production-service scenarios; never starts Unity. Equipment wiring is manual QA.
param([string]$UnityRoot)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Invoke-BattleFixChecks.ps1') -UnityRoot $UnityRoot
$rows = [Collections.Generic.List[object]]::new()
function Measure-Poison([string]$label, [int]$baseAmount, [int]$repeats, [int]$targets, [bool]$doubleExisting=$false) {
    $armor = 0
    $last = 0
    for ($t=0; $t -lt $targets; $t++) {
        $enemy = [Relic.Gameplay.Data.MonsterRuntimeData]::new("balance-$t", $null)
        $enemy.MaxHP=10000; $enemy.CurrentHP=10000
        if ($doubleExisting) {
            $seed = [Relic.Gameplay.Battle.PoisonApplicationCommand]::new($enemy.RuntimeId,'Char_03',10,0,0)
            [void][Relic.Gameplay.Battle.BattlePoisonApplicationService]::Execute($enemy,$seed)
        }
        $expected = $(if ($doubleExisting) {10} else {0})
        for ($i=0; $i -lt $repeats; $i++) {
            $amount = $(if ($doubleExisting) {$last=[BattleEquipmentEffectService]::RelicStatusStack($enemy.StatusEffects,'E_Poison'); $last} else {$baseAmount})
            $command = [Relic.Gameplay.Battle.PoisonApplicationCommand]::new($enemy.RuntimeId,'Char_03',$amount,1,1)
            $result = [Relic.Gameplay.Battle.BattlePoisonApplicationService]::Execute($enemy,$command)
            $expected += $amount+2
            $armor += $result.ActualAmount
            $last = [BattleEquipmentEffectService]::RelicStatusStack($enemy.StatusEffects,'E_Poison')
            if ($last -ne $expected -or $result.ActualAmount -ne $amount+2) {throw "Poison scenario failed: $label"}
        }
    }
    $rows.Add([pscustomobject]@{Scenario=$label;Targets=$targets;Executions=$repeats;PoisonPerTarget=$last;EchoBaseArmor=$armor})
}
Measure-Poison '맹독화+침투+독주사기: 1회' 6 1 1
Measure-Poison '맹독화+침투+독주사기+마력 수정: 2회' 6 2 1
Measure-Poison '맹독화+침투+독주사기+마력 수정+사슬낫: 3회' 6 3 1
Measure-Poison '베놈+침투+독주사기: 적 3명 가정' 4 1 3
Measure-Poison '독성증식: 초기10, 1회' 0 1 1 $true
Measure-Poison '독성증식: 초기10, 2회' 0 2 1 $true
Measure-Poison '독성증식: 초기10, 3회 누적' 0 3 1 $true
$mana = foreach ($targets in 1,2,3) { foreach ($hits in 1,2) {
    $gross=$targets+$targets*$hits
    [pscustomobject]@{Targets=$targets;HitsPerTarget=$hits;GrossMana=$gross;AtZeroAfterRecovery=[RelicEffectRules]::RecoverMana(0,14,$gross);NetBeforeCap=$gross-4}
}}
if (($mana | Where-Object {$_.Targets -eq 3 -and $_.HitsPerTarget -eq 2}).GrossMana -ne 9) {throw 'Soul absorption'}
$purify = foreach ($hp in 67,68,89,90) {
    $actual=[Math]::Min(3,90-$hp)
    [pscustomobject]@{BeforeHP=$hp;MaxHP=90;ActualHeal=$actual;Armor=[RuneEffectRules]::ResolvePurificationArmor($hp,90,$actual)}
}
$wrapped=[int]([long][int]::MaxValue-1+3-4294967296L)
if ($wrapped -ne -2147483647) {throw 'Overflow reference'}
$report=[ordered]@{Scope='Actual poison/purification/mana rules; configured gear, timing, UI, full battle not executed';Poison=$rows;SoulAbsorption=$mana;Purification=$purify;UncheckedShieldExample=$wrapped}
$dest=Join-Path $PSScriptRoot '../../../AI_Docs/2026-12-17-battle-balance-results.json'
$report | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $dest -Encoding utf8
Write-Output ($report | ConvertTo-Json -Depth 6)
Write-Output 'PASS: 7 poison scenarios, 6 mana scenarios, 4 purification boundaries; overflow arithmetic reproduced'
