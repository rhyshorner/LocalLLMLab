# Local execution only: no acquisition, server, shell tools or remote model flags.
#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $Prompt,
    [ValidateRange(256, 4096)][int] $ContextTokens = 2048,
    [ValidateRange(1, 512)][int] $OutputTokens = 128,
    [ValidateRange(1, 256)][int] $Threads = 4
)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $repositoryRoot 'config/artifacts.json') -Raw | ConvertFrom-Json
$runtime = Join-Path $repositoryRoot $manifest.runtime.extract_destination
$executable = Join-Path $runtime $manifest.runtime.executable
$model = Join-Path $repositoryRoot $manifest.model.local_destination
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
# Conversation uses model chat-template metadata; single-turn exits after one reply.
$engineArguments = @(
    '--model', $model, '--n-gpu-layers', '0',
    '--ctx-size', "$ContextTokens", '--predict', "$OutputTokens", '--threads', "$Threads",
    '--temp', "$($manifest.inference.temperature)", '--seed', "$($manifest.inference.seed)",
    '--offline', '--conversation', '--single-turn', '--prompt', $Prompt
)
& $executable @engineArguments
if ($LASTEXITCODE -ne 0) {
    throw "llama-cli exited with code $LASTEXITCODE. Inspect its diagnostics and the tutorial troubleshooting guidance."
}
