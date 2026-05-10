$ErrorActionPreference = 'Stop'

Set-Location -LiteralPath $PSScriptRoot

docker load -i .\eng-learning_latest.tar

$composeOk = $false
try {
    docker compose version | Out-Null
    $composeOk = $true
} catch {
    $composeOk = $false
}

if ($composeOk) {
    docker compose up -d
} else {
    docker rm -f eng-learning 2>$null | Out-Null
    New-Item -ItemType Directory -Force -Path .\audio, .\keys, .\wordbanks | Out-Null
    docker run -d `
        --name eng-learning `
        --restart unless-stopped `
        --env-file .\docker.env `
        -p 8080:8080 `
        -v "${PWD}\appsettings.Production.json:/app/appsettings.Production.json:ro" `
        -v "${PWD}\audio:/app/wwwroot/audio" `
        -v "${PWD}\keys:/app/.keys" `
        -v "${PWD}\wordbanks:/app/wordbanks" `
        eng-learning:latest
}

Write-Host "EngLearning is starting on http://localhost:8080"
