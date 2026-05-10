$ErrorActionPreference = 'Stop'

param(
    [string]$AppDir = 'C:\EngLearning\app',
    [int]$Port = 8080,
    [string]$TaskName = 'EngLearningWebWatchdog',
    [string]$SourceDir = $PSScriptRoot
)

if (-not (Test-Path (Join-Path $SourceDir 'EngLearning.Api.dll'))) {
    throw "EngLearning.Api.dll not found in $SourceDir. Run this script from the extracted non-docker publish package."
}

$dotnet = (Get-Command dotnet -ErrorAction Stop).Source

New-Item -ItemType Directory -Path $AppDir -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $AppDir 'logs') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $AppDir 'wwwroot\audio') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $AppDir '.keys') -Force | Out-Null
New-Item -ItemType Directory -Path (Join-Path $AppDir 'wordbanks') -Force | Out-Null

$exclude = @('logs', 'wwwroot\audio', '.keys', 'wordbanks')
Get-ChildItem -LiteralPath $SourceDir -Force | ForEach-Object {
    $relative = $_.Name
    if ($exclude -contains $relative) {
        return
    }
    $dest = Join-Path $AppDir $relative
    if (Test-Path $dest) {
        Remove-Item -LiteralPath $dest -Recurse -Force
    }
    Copy-Item -LiteralPath $_.FullName -Destination $dest -Recurse -Force
}

$watchdogPath = Join-Path $AppDir 'run-watchdog.ps1'
$watchdog = @"
`$ErrorActionPreference = 'Continue'
`$appDir = '$($AppDir.Replace("'", "''"))'
`$port = $Port
`$dotnet = '$($dotnet.Replace("'", "''"))'
`$env:ASPNETCORE_ENVIRONMENT = 'Production'
`$env:ASPNETCORE_URLS = "http://0.0.0.0:`$port"
Set-Location -LiteralPath `$appDir

while (`$true) {
    `$listening = `$false
    try {
        `$listening = [bool](netstat -ano | Select-String ":`$port\s+.*LISTENING")
    } catch {}

    if (-not `$listening) {
        `$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
        `$outLog = Join-Path `$appDir "logs\eng-learning-`$stamp.out.log"
        `$errLog = Join-Path `$appDir "logs\eng-learning-`$stamp.err.log"
        Start-Process -FilePath `$dotnet -ArgumentList @('EngLearning.Api.dll') -WorkingDirectory `$appDir -WindowStyle Hidden -RedirectStandardOutput `$outLog -RedirectStandardError `$errLog
        Start-Sleep -Seconds 10
    }

    Start-Sleep -Seconds 15
}
"@
Set-Content -LiteralPath $watchdogPath -Value $watchdog -Encoding UTF8

$existing = Get-ScheduledTask -TaskName $TaskName -ErrorAction SilentlyContinue
if ($existing) {
    Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false
}

$pwsh = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
$action = New-ScheduledTaskAction -Execute $pwsh -Argument "-NoProfile -ExecutionPolicy Bypass -File `"$watchdogPath`""
$trigger = New-ScheduledTaskTrigger -AtStartup
$principal = New-ScheduledTaskPrincipal -UserId $env:USERNAME -LogonType Interactive -RunLevel Highest
$settings = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -RestartCount 999 -RestartInterval (New-TimeSpan -Minutes 1)

Register-ScheduledTask -TaskName $TaskName -Action $action -Trigger $trigger -Principal $principal -Settings $settings | Out-Null
Start-ScheduledTask -TaskName $TaskName

Write-Host "Deployed to $AppDir"
Write-Host "Watchdog task: $TaskName"
Write-Host "URL: http://SERVER_IP:$Port/"
