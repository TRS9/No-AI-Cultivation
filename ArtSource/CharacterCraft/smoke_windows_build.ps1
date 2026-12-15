$ErrorActionPreference='Stop'
$beautyWorkspace=[System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$beautyExecutable=Join-Path $beautyWorkspace 'Builds/CharacterCraftOct02/PrisonRealm.exe'
$beautyLog=Join-Path $PSScriptRoot 'QA/windows-startup.log'
$beautySave=Join-Path $env:USERPROFILE 'AppData/LocalLow/DefaultCompany/No AI Cultivation/cultivator_save.json'
$beautyBackupFolder=Join-Path $beautyWorkspace 'Library/CharacterCraftSmoke'
[System.IO.Directory]::CreateDirectory($beautyBackupFolder)|Out-Null
$beautyBackup=Join-Path $beautyBackupFolder 'saveBefore.json'
if(!(Test-Path -LiteralPath $beautyExecutable)){throw 'The Windows player has not been built.'}
if(!(Test-Path -LiteralPath $beautySave)){throw 'The expected existing save is unavailable for this protected smoke test.'}
Copy-Item -LiteralPath $beautySave -Destination $beautyBackup -Force
$beautyBefore=(Get-FileHash -LiteralPath $beautySave -Algorithm SHA256).Hash
$beautyProcess=$null
$beautyAlive=$false
try {
    $beautyProcess=Start-Process -FilePath $beautyExecutable -ArgumentList @('-batchmode','-nographics','-logFile',('"'+$beautyLog+'"')) -WindowStyle Hidden -PassThru
    Start-Sleep -Seconds 20
    $beautyProcess.Refresh()
    $beautyAlive=!$beautyProcess.HasExited
    if(!$beautyAlive){throw "The player exited during startup with code $($beautyProcess.ExitCode)."}
}
finally {
    if($beautyProcess){$beautyProcess.Refresh();if(!$beautyProcess.HasExited){Stop-Process -Id $beautyProcess.Id -Force; $beautyProcess.WaitForExit()}}
    Copy-Item -LiteralPath $beautyBackup -Destination $beautySave -Force
}
$beautyAfter=(Get-FileHash -LiteralPath $beautySave -Algorithm SHA256).Hash
if($beautyBefore -ne $beautyAfter){throw 'The startup smoke test did not restore the original save.'}
$beautyErrors=@(Select-String -LiteralPath $beautyLog -Pattern 'NullReferenceException|MissingReferenceException|TypeLoadException|FileNotFoundException|DllNotFoundException|Shader error|Fatal error|Could not load.*scene' | ForEach-Object Line)
$beautyResult=@{playerAliveAfter20Seconds=$beautyAlive; saveRestoredByteForByte=($beautyBefore -eq $beautyAfter); startupErrors=$beautyErrors; headless=$true; graphicsPerformanceProfiled=$false}
$beautyResult|ConvertTo-Json -Depth 4|Set-Content -LiteralPath (Join-Path $PSScriptRoot 'QA/windows-smoke.json') -Encoding utf8
if($beautyErrors.Count){throw ($beautyErrors -join "`n")}
$beautyResult|ConvertTo-Json -Depth 4
