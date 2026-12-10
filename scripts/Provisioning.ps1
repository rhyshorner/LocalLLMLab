# Shared by provisioning and inference. Dot-sourcing defines functions;
# it performs no downloads. Paths come from the repository's reviewed manifest.
Set-StrictMode -Version Latest

function Assert-ArtifactPath {
    param([Parameter(Mandatory)][string] $Path)
    # Reject junctions/symlinks at every existing ancestor, including the root.
    $cursor = $Path
    while ($cursor) {
        # Get-Item also detects dangling links that Test-Path may report absent.
        $item = Get-Item -LiteralPath $cursor -Force -ErrorAction SilentlyContinue
        if ($null -ne $item -and ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Artifact paths cannot traverse a reparse point: $cursor"
        }
        $cursor = Split-Path -Parent $cursor
    }
}

function Resolve-ArtifactRoot {
    param([string] $ArtifactRoot, [Parameter(Mandatory)][string] $RepositoryRoot)
    if (-not $ArtifactRoot) { $ArtifactRoot = $RepositoryRoot }
    # Require a local absolute drive path; avoid provider, UNC and device paths.
    if ($ArtifactRoot -notmatch '^[A-Za-z]:[\\/]' -or $ArtifactRoot -match '[*?\[\]]|:.*:|[ .]([\\/]|$)') {
        throw 'ArtifactRoot must be an absolute local drive path, such as D:\LocalLLMLab.'
    }
    $root = [IO.Path]::GetFullPath($ArtifactRoot).TrimEnd('\', '/')
    if ($root -match '^[A-Za-z]:$') { throw 'Use a dedicated directory, not a drive root.' }
    Assert-ArtifactPath -Path $root
    if ((Test-Path -LiteralPath $root) -and -not (Test-Path -LiteralPath $root -PathType Container)) {
        throw "ArtifactRoot is not a directory: $root"
    }
    return $root
}

function Resolve-ArtifactPath {
    param([Parameter(Mandatory)][string] $ArtifactRoot, [Parameter(Mandatory)][string] $RelativePath)
    if ([IO.Path]::IsPathRooted($RelativePath) -or $RelativePath -match '(^|[\\/])\.\.([\\/]|$)|[:*?\[\]]|[ .]([\\/]|$)') {
        throw "Expected a relative artifact path without traversal: $RelativePath"
    }
    $path = [IO.Path]::GetFullPath((Join-Path $ArtifactRoot $RelativePath))
    $prefix = $ArtifactRoot.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (-not $path.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Path escapes ArtifactRoot: $RelativePath"
    }
    Assert-ArtifactPath -Path $path
    return $path
}

function Invoke-ArtifactScope {
    param([Parameter(Mandatory)][string] $ArtifactRoot, [Parameter(Mandatory)][scriptblock] $Action,
        [string] $WorkingDirectory = $ArtifactRoot)
    $saved = @{}
    $locations = @{
        TEMP = 'temp'; TMP = 'temp'; LLAMA_CACHE = 'cache/llama.cpp'
        XDG_CACHE_HOME = 'cache'; HF_HOME = 'cache/huggingface'
        LOCALAPPDATA = 'cache/local'; APPDATA = 'cache/roaming'
    }
    try {
        foreach ($name in $locations.Keys) {
            $saved[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
            $path = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $locations[$name]
            New-Item -ItemType Directory -Path $path -Force | Out-Null
            [Environment]::SetEnvironmentVariable($name, $path, 'Process')
        }
        Push-Location -LiteralPath $WorkingDirectory
        try { & $Action } finally { Pop-Location }
    }
    finally {
        foreach ($name in $saved.Keys) {
            [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process')
        }
    }
}

function Get-VerifiedArtifact {
    param([Parameter(Mandatory)] $Artifact, [Parameter(Mandatory)][string] $ArtifactRoot)

    $destination = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $Artifact.local_destination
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
