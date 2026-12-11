# Local execution only: no acquisition, server, shell tools or remote model flags.
#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $Prompt,
    [ValidateRange(256, 4096)][int] $ContextTokens = 2048,
    [ValidateRange(1, 512)][int] $OutputTokens = 128,
    [ValidateRange(1, 256)][int] $Threads = 4,
    [ValidateNotNullOrEmpty()][string] $ArtifactRoot
)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'Provisioning.ps1')
$ArtifactRoot = Resolve-ArtifactRoot -ArtifactRoot $ArtifactRoot -RepositoryRoot $repositoryRoot
$manifest = Read-ArtifactManifest -Path (Join-Path $repositoryRoot 'config/artifacts.json') -ArtifactRoot $ArtifactRoot
$executable = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath "$($manifest.runtime.extract_destination)/$($manifest.runtime.executable)"
$model = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $manifest.model.local_destination
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "Missing runtime: $executable. Provision explicitly with scripts/Install-Runtime.ps1 on the authorised machine. Nothing was downloaded."
}
if (-not (Test-Path -LiteralPath $model -PathType Leaf)) {
    throw "Missing model: $model. Provision explicitly with scripts/Install-Model.ps1 on the authorised machine. Nothing was downloaded."
}
if ($OutputTokens -ge $ContextTokens) {
    throw 'OutputTokens must leave context space for the prompt and chat template.'
}
Write-Host "Runtime: $($manifest.runtime.version) ($executable)"
Write-Host "Model: $model ($($manifest.model.quantisation))"
Write-Host "CPU only; GPU layers=0; context=$ContextTokens; output limit=$OutputTokens; threads=$Threads"
Write-Host "Temperature=$($manifest.inference.temperature); seed=$($manifest.inference.seed); other sampling settings use pinned engine defaults."
# Argument arrays preserve the prompt as data rather than evaluating shell text.
# Pinned executable help and owner runs confirm single-turn with prompt; exits after one reply.
$engineArguments = @(
    '--model', $model, '--n-gpu-layers', '0',
    '--ctx-size', "$ContextTokens",
    '--predict', "$OutputTokens",
    '--threads', "$Threads",
    '--temp', "$($manifest.inference.temperature)",
    '--seed', "$($manifest.inference.seed)",
    '--offline', '--single-turn', '--prompt', $Prompt
)
$resultDirectory = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath "results/$([DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ'))-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Path $resultDirectory | Out-Null
Write-Host "Results (may contain private prompts/output): $resultDirectory"
Invoke-ArtifactScope -ArtifactRoot $ArtifactRoot -WorkingDirectory $resultDirectory -Action {
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'config/artifacts.json') -Destination (Join-Path $resultDirectory 'artifacts.json')
    $engineArguments | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $resultDirectory 'arguments.json') -Encoding UTF8
    Start-Transcript -LiteralPath (Join-Path $resultDirectory 'console.txt') | Out-Null
    try {
        $nativeArguments = @(ConvertTo-NativeArguments -Arguments $engineArguments)
        & $executable @nativeArguments
        $exitCode = $LASTEXITCODE
        Set-Content -LiteralPath (Join-Path $resultDirectory 'exit-code.txt') -Value $exitCode -Encoding Ascii
        if ($exitCode -ne 0) {
            throw "llama-cli exited with code $exitCode. Inspect its diagnostics and the tutorial troubleshooting guidance."
        }
    }
    finally { Stop-Transcript | Out-Null }
}
