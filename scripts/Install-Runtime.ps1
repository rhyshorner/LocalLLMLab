# Explicit online provisioning only; does not execute any acquired program.
#requires -Version 5.1
[CmdletBinding()]
param([ValidateNotNullOrEmpty()][string] $ArtifactRoot)
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$manifest = Get-Content -LiteralPath (Join-Path $repositoryRoot 'config/artifacts.json') -Raw | ConvertFrom-Json
. (Join-Path $PSScriptRoot 'Provisioning.ps1')
$ArtifactRoot = Resolve-ArtifactRoot -ArtifactRoot $ArtifactRoot -RepositoryRoot $repositoryRoot
Invoke-ArtifactScope -ArtifactRoot $ArtifactRoot -Action {
    $archive = Get-VerifiedArtifact -Artifact $manifest.runtime -ArtifactRoot $ArtifactRoot
    $destination = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $manifest.runtime.extract_destination
    $executable = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath "$($manifest.runtime.extract_destination)/$($manifest.runtime.executable)"
    $marker = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath "$($manifest.runtime.extract_destination)/.archive-sha256"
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
        # Validate every archive member before extraction to prevent ZIP traversal.
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip = [IO.Compression.ZipFile]::OpenRead($archive)
        try {
            foreach ($entry in $zip.Entries) {
                $null = Resolve-ArtifactPath -ArtifactRoot $staging -RelativePath $entry.FullName
                if (($entry.ExternalAttributes -shr 16 -band 0xF000) -eq 0xA000) {
                    throw "Archive symlinks are not supported: $($entry.FullName)"
                }
            }
        }
        finally { $zip.Dispose() }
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
        # Only this invocation's GUID staging directory is eligible for cleanup.
        # Verify the resolved target before recursively removing an incomplete extraction.
        if (Test-Path -LiteralPath $staging) {
            $resolved = (Resolve-Path -LiteralPath $staging).Path
            Assert-ArtifactPath -Path $resolved
            $runtimeParent = [IO.Path]::GetFullPath((Split-Path -Parent $destination)).TrimEnd('\') + '\'
            if (-not $resolved.StartsWith($runtimeParent, [StringComparison]::OrdinalIgnoreCase)) {
                throw "Refusing cleanup outside runtime parent: $resolved"
            }
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
}
