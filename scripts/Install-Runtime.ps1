# Explicit online provisioning only; does not execute any acquired program.
#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $repositoryRoot 'config/artifacts.json') -Raw | ConvertFrom-Json
. (Join-Path $PSScriptRoot 'Provisioning.ps1')
$archive = Get-VerifiedArtifact -Artifact $manifest.runtime -RepositoryRoot $repositoryRoot
$destination = Join-Path $repositoryRoot $manifest.runtime.extract_destination
$executable = Join-Path $destination $manifest.runtime.executable
$marker = Join-Path $destination '.archive-sha256'
New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
if (Test-Path -LiteralPath $destination) {
    if ((Test-Path -LiteralPath $executable -PathType Leaf) -and
        (Test-Path -LiteralPath $marker -PathType Leaf) -and
        ((Get-Content -LiteralPath $marker -Raw).Trim() -eq $manifest.runtime.published_sha256)) {
        Write-Host "Reusing extracted runtime: $destination"
        Write-Host 'Archive digest rechecked; extracted DLLs/executables are not independently rehashed. Re-extract if modified.'
        return
    }
    throw "Incomplete or different runtime directory: $destination. Inspect and move it aside before retrying."
}
$staging = "$destination.$([guid]::NewGuid().ToString('N')).partial"
try {
    Write-Host "Extracting verified archive to staging: $staging"
    Expand-Archive -LiteralPath $archive -DestinationPath $staging -ErrorAction Stop
    if (-not (Test-Path -LiteralPath (Join-Path $staging $manifest.runtime.executable) -PathType Leaf)) {
        throw 'Expected llama-cli.exe was not at the archive root. Archive layout requires review; no runtime was executed.'
    }
    Set-Content -LiteralPath (Join-Path $staging '.archive-sha256') -Value $manifest.runtime.published_sha256 -Encoding Ascii
    Move-Item -LiteralPath $staging -Destination $destination -ErrorAction Stop
    Write-Host "Runtime extracted, not executed: $destination"
}
finally {
    # The GUID staging directory is under the fixed repository runtime parent.
    # Verify the resolved target before recursively removing an incomplete extraction.
    if (Test-Path -LiteralPath $staging) {
        $resolved = (Resolve-Path -LiteralPath $staging).Path
        $runtimeParent = [IO.Path]::GetFullPath((Split-Path -Parent $destination)).TrimEnd('\') + '\'
        if (-not $resolved.StartsWith($runtimeParent, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Refusing cleanup outside runtime parent: $resolved"
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
