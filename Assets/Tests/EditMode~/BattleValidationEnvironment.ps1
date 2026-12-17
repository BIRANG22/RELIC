param([string]$UnityRoot)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
if (-not $UnityRoot) {
    $version=([regex]::Match((Get-Content (Join-Path $repo 'ProjectSettings/ProjectVersion.txt') -Raw),'m_EditorVersion: (.+)')).Groups[1].Value.Trim()
    $UnityRoot=Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor"
}
if (-not (Test-Path (Join-Path $UnityRoot 'Data/DotNetSdkRoslyn/csc.dll'))) { throw "Unity compiler not found: $UnityRoot. Pass -UnityRoot explicitly." }
$unity=Join-Path $UnityRoot 'Data'
$output=Join-Path $repo 'Library/BattleAuditValidation'
New-Item -ItemType Directory -Force $output | Out-Null
function Compile-BattleAssembly([bool]$Editor=$false) {
    $name=if($Editor){'Assembly-CSharp-Editor'}else{'Assembly-CSharp'}
    $rspSource=Get-ChildItem (Join-Path $repo 'Library/Bee/artifacts') -Recurse -Filter "$name.rsp" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if(-not $rspSource){throw "Missing Unity-generated $name response file"}
    $response=@(Get-Content $rspSource.FullName | Where-Object {$_ -notmatch '^[-/](out|refout|analyzer|additionalfile):'})
    if($Editor){$response=@($response | ForEach-Object {$_ -replace 'Library/ScriptAssemblies/Assembly-CSharp.dll','Library/BattleAuditValidation/Assembly-CSharp.dll' -replace 'Library/Bee/artifacts/[^" ]+/Assembly-CSharp.dll','Library/BattleAuditValidation/Assembly-CSharp.dll'})}
    $folder=if($Editor){'Assets/Project/Editor'}else{'Assets/Project/Scripts'}
    foreach($file in Get-ChildItem (Join-Path $repo $folder) -Recurse -Filter '*.cs') {
        $path=[IO.Path]::GetRelativePath($repo,$file.FullName).Replace('\','/')
        if(-not $Editor -and $path -match '/Editor/'){continue}
        if(-not ($response | Where-Object {$_.Trim('"').Replace('\','/') -eq $path})){ $response+='"'+$path+'"' }
    }
    $response+='-out:"'+(Join-Path $output "$name.dll")+'"'
    $target=Join-Path $output "$name.rsp"
    [IO.File]::WriteAllLines($target,$response)
    & "$unity/NetCoreRuntime/dotnet.exe" "$unity/DotNetSdkRoslyn/csc.dll" ('@'+$target)
    if($LASTEXITCODE){throw "$name compile failed"}
    return ,$response
}
