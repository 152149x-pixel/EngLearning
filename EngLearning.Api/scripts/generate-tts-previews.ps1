param(
    [string]$ConfigPath = "../appsettings.Development.json",
    [string]$OutputRoot = "../wwwroot",
    [string]$Text = "Hello, I am your AI assistant!",
    [switch]$Force
)

$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Net.Http

function Resolve-PathFromScript([string]$Path) {
    if ([System.IO.Path]::IsPathRooted($Path)) {
        return $Path
    }

    return [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot $Path))
}

function Get-Endpoint([string]$BaseUrl, [string]$EndpointPath) {
    if ($EndpointPath -match "^https?://") {
        return $EndpointPath
    }

    return ([System.Uri]::new([System.Uri]::new($BaseUrl.TrimEnd("/") + "/"), $EndpointPath.TrimStart("/"))).ToString()
}

function Add-ApiKeyHeader($Request, $Provider) {
    if ([string]::IsNullOrWhiteSpace($Provider.ApiKey)) {
        return
    }

    $headerName = if ([string]::IsNullOrWhiteSpace($Provider.ApiKeyHeaderName)) { "Authorization" } else { $Provider.ApiKeyHeaderName.Trim() }
    $headerValue = if ([string]::IsNullOrWhiteSpace($Provider.ApiKeyPrefix)) { $Provider.ApiKey } else { "$($Provider.ApiKeyPrefix.Trim()) $($Provider.ApiKey)" }
    [void]$Request.Headers.TryAddWithoutValidation($headerName, $headerValue)
}

$configFullPath = Resolve-PathFromScript $ConfigPath
$outputFullRoot = Resolve-PathFromScript $OutputRoot
$config = Get-Content $configFullPath -Raw | ConvertFrom-Json
$client = [System.Net.Http.HttpClient]::new()
$client.Timeout = [TimeSpan]::FromSeconds(90)

$results = @()

foreach ($providerProperty in $config.Speech.Providers.PSObject.Properties) {
    $providerId = $providerProperty.Name
    $provider = $providerProperty.Value
    foreach ($voice in $provider.Voices) {
        if ([string]::IsNullOrWhiteSpace($voice.PreviewUrl)) {
            continue
        }

        $relativePath = $voice.PreviewUrl.TrimStart("/") -replace "/", [System.IO.Path]::DirectorySeparatorChar
        $outputPath = Join-Path $outputFullRoot $relativePath
        New-Item -ItemType Directory -Force -Path ([System.IO.Path]::GetDirectoryName($outputPath)) | Out-Null

        if (!$Force -and (Test-Path $outputPath) -and ((Get-Item $outputPath).Length -gt 1000)) {
            $results += [pscustomobject]@{ Provider = $providerId; Voice = $voice.Id; Status = "skipped"; Path = $outputPath }
            continue
        }

        try {
            $endpoint = Get-Endpoint $provider.BaseUrl $provider.EndpointPath
            $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::Post, $endpoint)
            Add-ApiKeyHeader $request $provider

            if ($provider.Protocol -eq "MimoChatCompletions") {
                $body = @{
                    model = $provider.Model
                    messages = @(
                        @{ role = "user"; content = "Read the following text aloud exactly as written. Use clear, natural English." },
                        @{ role = "assistant"; content = $Text }
                    )
                    audio = @{
                        format = $provider.ResponseFormat
                        voice = $voice.Id
                    }
                }
                $json = $body | ConvertTo-Json -Depth 20 -Compress
                $request.Content = [System.Net.Http.StringContent]::new($json, [System.Text.Encoding]::UTF8, "application/json")
                $response = $client.SendAsync($request).GetAwaiter().GetResult()
                $responseText = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
                if (!$response.IsSuccessStatusCode) {
                    throw "HTTP $([int]$response.StatusCode): $responseText"
                }

                $parsed = $responseText | ConvertFrom-Json
                $audioData = $parsed.choices[0].message.audio.data
                if ([string]::IsNullOrWhiteSpace($audioData)) {
                    throw "Mimo response did not contain audio data."
                }

                [System.IO.File]::WriteAllBytes($outputPath, [System.Convert]::FromBase64String($audioData))
            }
            else {
                $body = @{
                    model = $provider.Model
                    input = $Text
                    voice = $voice.Id
                    response_format = $provider.ResponseFormat
                    speed = $provider.Speed
                }
                $json = $body | ConvertTo-Json -Depth 10 -Compress
                $request.Content = [System.Net.Http.StringContent]::new($json, [System.Text.Encoding]::UTF8, "application/json")
                $response = $client.SendAsync($request).GetAwaiter().GetResult()
                $bytes = $response.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult()
                if (!$response.IsSuccessStatusCode) {
                    throw "HTTP $([int]$response.StatusCode): $([System.Text.Encoding]::UTF8.GetString($bytes))"
                }

                [System.IO.File]::WriteAllBytes($outputPath, $bytes)
            }

            $results += [pscustomobject]@{ Provider = $providerId; Voice = $voice.Id; Status = "generated"; Path = $outputPath }
        }
        catch {
            $results += [pscustomobject]@{ Provider = $providerId; Voice = $voice.Id; Status = "failed"; Path = $outputPath; Error = $_.Exception.Message }
        }
    }
}

$results | Group-Object Provider, Status | ForEach-Object {
    [pscustomobject]@{ Group = $_.Name; Count = $_.Count }
} | Format-Table -AutoSize

$failed = $results | Where-Object { $_.Status -eq "failed" }
if ($failed) {
    $failed | Format-Table Provider, Voice, Error -AutoSize
    exit 2
}
