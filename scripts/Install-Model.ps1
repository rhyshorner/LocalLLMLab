# Explicit online provisioning only. Never called by Start-Inference.ps1.
#requires -Version 5.1
[CmdletBinding()]
param([ValidateNotNullOrEmpty()][string] $ArtifactRoot)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $PSScriptRoot 'Provisioning.ps1')
$ArtifactRoot = Resolve-ArtifactRoot -ArtifactRoot $ArtifactRoot -RepositoryRoot $repositoryRoot
$manifest = Read-ArtifactManifest -Path (Join-Path $repositoryRoot 'config/artifacts.json') -ArtifactRoot $ArtifactRoot
Invoke-ArtifactScope -ArtifactRoot $ArtifactRoot -Action {
    $model = Get-VerifiedArtifact -Artifact $manifest.model -ArtifactRoot $ArtifactRoot
    Write-Host "Model ready for later compatibility testing: $model"
}
