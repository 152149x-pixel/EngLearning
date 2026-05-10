$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$publishDir = Join-Path $PSScriptRoot 'publish'
$webDistZip = Join-Path $PSScriptRoot 'eng-learning-web-dist.zip'
$releaseZip = Join-Path $PSScriptRoot 'eng-learning-non-docker-release.zip'

$env:DOTNET_CLI_HOME = Join-Path $repoRoot '.dotnet_home'
$env:HOME = $env:DOTNET_CLI_HOME
$env:NUGET_PACKAGES = Join-Path $repoRoot '.nuget\packages'

Set-Location -LiteralPath (Join-Path $repoRoot 'eng-learning-web')
npm.cmd install
if ($LASTEXITCODE -ne 0) { throw "npm install failed with exit code $LASTEXITCODE" }
npm.cmd run build
if ($LASTEXITCODE -ne 0) { throw "npm run build failed with exit code $LASTEXITCODE" }

$wwwroot = Join-Path $repoRoot 'EngLearning.Api\wwwroot'
if (Test-Path $wwwroot) {
    Remove-Item -LiteralPath $wwwroot -Recurse -Force
}
New-Item -ItemType Directory -Path $wwwroot | Out-Null
Copy-Item -Path (Join-Path $repoRoot 'eng-learning-web\dist\*') -Destination $wwwroot -Recurse -Force

if (Test-Path $publishDir) {
    Remove-Item -LiteralPath $publishDir -Recurse -Force
}

Set-Location -LiteralPath $repoRoot
dotnet publish .\EngLearning.Api\EngLearning.Api.csproj -c Release -o $publishDir --ignore-failed-sources /p:UseAppHost=false
if ($LASTEXITCODE -ne 0) {
    Write-Warning "dotnet publish failed with exit code $LASTEXITCODE. Falling back to docker image export if eng-learning:latest exists."
    if (Test-Path $publishDir) {
        Remove-Item -LiteralPath $publishDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path $publishDir | Out-Null

    $cid = docker create eng-learning:latest
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($cid)) {
        throw "dotnet publish failed and docker fallback could not create eng-learning:latest container"
    }
    try {
        docker cp "${cid}:/app/." $publishDir
        if ($LASTEXITCODE -ne 0) { throw "docker cp failed with exit code $LASTEXITCODE" }
    }
    finally {
        docker rm $cid | Out-Null
    }
}

Copy-Item -Path (Join-Path $repoRoot 'EngLearning.Api\appsettings.Production.json') -Destination $publishDir -Force

if (Test-Path $webDistZip) {
    Remove-Item -LiteralPath $webDistZip -Force
}
Compress-Archive -Path (Join-Path $repoRoot 'eng-learning-web\dist\*') -DestinationPath $webDistZip

Copy-Item -Path (Join-Path $PSScriptRoot 'install-linux-systemd.sh') -Destination $publishDir -Force
Copy-Item -Path (Join-Path $PSScriptRoot 'install-windows-watchdog.ps1') -Destination $publishDir -Force
Copy-Item -Path (Join-Path $PSScriptRoot 'README.md') -Destination $publishDir -Force

if (Test-Path $releaseZip) {
    Remove-Item -LiteralPath $releaseZip -Force
}
Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $releaseZip

Write-Host "Web dist: $webDistZip"
Write-Host "Release dir: $publishDir"
Write-Host "Release zip: $releaseZip"
