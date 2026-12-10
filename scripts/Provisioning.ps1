# Shared only by the two explicit installers. Dot-sourcing defines functions;
# it performs no downloads. Paths come from the repository's reviewed manifest.
Set-StrictMode -Version Latest

function Get-VerifiedArtifact {
    param([Parameter(Mandatory)] $Artifact, [Parameter(Mandatory)][string] $RepositoryRoot)

    $destination = Join-Path $RepositoryRoot $Artifact.local_destination
    Write-Host "Source:      $($Artifact.download_url)"
    Write-Host "Destination: $destination"
    $parent = Split-Path -Parent $destination
    New-Item -ItemType Directory -Path $parent -Force | Out-Null
    $partial = "$destination.$([guid]::NewGuid().ToString('N')).partial"
    try {
        $candidate = $destination
        if (-not (Test-Path -LiteralPath $destination -PathType Leaf)) {
            Write-Host 'Explicit provisioning: downloading to a temporary file.'
            # Windows PowerShell 5.1 may otherwise negotiate an obsolete TLS version.
            # This changes only this process, and is restored below.
            $previousTls = [Net.ServicePointManager]::SecurityProtocol
            try {
                [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
                Invoke-WebRequest -Uri $Artifact.download_url -OutFile $partial -UseBasicParsing -ErrorAction Stop
            }
            finally {
                [Net.ServicePointManager]::SecurityProtocol = $previousTls
            }
            $candidate = $partial
        }
        else {
            Write-Host 'Using existing file; checking it again without downloading.'
        }

        $size = (Get-Item -LiteralPath $candidate).Length
        if ($null -ne $Artifact.expected_size_bytes -and $size -ne $Artifact.expected_size_bytes) {
            throw "Size mismatch: expected $($Artifact.expected_size_bytes), got $size. Existing files are not overwritten; inspect/remove the rejected file before retrying."
        }
        $sha = (Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash.ToLowerInvariant()
        Write-Host "Locally calculated SHA-256 identifier: $sha"
        if ($Artifact.published_sha256) {
            if ($sha -ne $Artifact.published_sha256) {
                throw 'Published SHA-256 mismatch. Existing files are not overwritten; inspect/remove the rejected file before retrying.'
            }
            Write-Host "Matches published digest recorded from: $($Artifact.checksum_source)"
            Write-Host 'This checks byte identity against the manifest, not independent publisher authentication or file safety.'
        }
        else {
            Write-Warning 'No publisher digest recorded: local identifier only; publisher integrity is NOT verified.'
        }
        if ($candidate -eq $partial) {
            Move-Item -LiteralPath $partial -Destination $destination -ErrorAction Stop
        }
        return $destination
    }
    finally {
        # Remove only this invocation's temporary download, never a cached artifact.
        if (Test-Path -LiteralPath $partial) {
            Remove-Item -LiteralPath $partial -Force
        }
    }
}
