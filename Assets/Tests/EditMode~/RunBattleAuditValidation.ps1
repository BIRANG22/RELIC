param([string]$UnityRoot)
. (Join-Path $PSScriptRoot 'BattleValidationEnvironment.ps1') -UnityRoot $UnityRoot
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
Set-Location $root
$out=Join-Path $root 'Library/BattleAuditValidation'
New-Item -ItemType Directory -Force -Path $out | Out-Null
$dotnet=Join-Path $UnityRoot 'Data/NetCoreRuntime/dotnet.exe'
$csc=Join-Path $UnityRoot 'Data/DotNetSdkRoslyn/csc.dll'
$framework=Get-ChildItem (Join-Path $UnityRoot 'Data/NetCoreRuntime/shared/Microsoft.NETCore.App') -Directory | Sort-Object Name -Descending | Select-Object -First 1
$argsList=@('/nologo','/target:exe','/define:BATTLE_AUDIT_STANDALONE','/out:Library/BattleAuditValidation/Rules.dll')
$argsList+=Get-ChildItem $framework.FullName -Filter '*.dll' | Where-Object { try { [void][Reflection.AssemblyName]::GetAssemblyName($_.FullName); $true } catch { $false } } | ForEach-Object {'/r:"'+$_.FullName+'"'}
$base='Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/'
$argsList+=@('Assets/Tests/EditMode~/BattleAuditStandalone.cs','Assets/Project/Scripts/Gameplay/Runtime/Battle/BattleRandom.cs',($base+'Equipment/RuneEffectRules.cs'),($base+'Effect/NewSkillEffectRules.cs'),($base+'Effect/SkillExecutionResult.cs'),($base+'Effect/SkillImpactResult.cs'),'Assets/Project/Scripts/Gameplay/Data/Database/MonsterMechanicDatabase.cs')
Set-Content (Join-Path $out 'rules.rsp') $argsList -Encoding utf8
& $dotnet $csc '@Library/BattleAuditValidation/rules.rsp'
if($LASTEXITCODE){throw 'Rules compile failed'}
@{runtimeOptions=@{tfm='net6.0';framework=@{name='Microsoft.NETCore.App';version=$framework.Name}}} | ConvertTo-Json -Depth 4 | Set-Content (Join-Path $out 'Rules.runtimeconfig.json') -Encoding utf8
& $dotnet (Join-Path $out 'Rules.dll')
if($LASTEXITCODE){throw 'Rules tests failed'}
