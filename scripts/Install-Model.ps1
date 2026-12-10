# Explicit online provisioning only. Never called by Start-Inference.ps1.
#requires -Version 5.1
[CmdletBinding()]
param([ValidateNotNullOrEmpty()][string] $ArtifactRoot)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $repositoryRoot 'config/artifacts.json') -Raw | ConvertFrom-Json
. (Join-Path $PSScriptRoot 'Provisioning.ps1')
$ArtifactRoot = Resolve-ArtifactRoot -ArtifactRoot $ArtifactRoot -RepositoryRoot $repositoryRoot
Invoke-ArtifactScope -ArtifactRoot $ArtifactRoot -Action {
    $model = Get-VerifiedArtifact -Artifact $manifest.model -ArtifactRoot $ArtifactRoot
    Write-Host "Model ready for later compatibility testing: $model"
}
