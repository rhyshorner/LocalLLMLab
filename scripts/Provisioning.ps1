# Shared by provisioning and inference. Dot-sourcing defines functions;
# it performs no downloads. Paths come from the repository's reviewed manifest.
Set-StrictMode -Version Latest

function Assert-ArtifactPath {
    param([Parameter(Mandatory)][string] $Path)
    # Reject junctions/symlinks at every existing ancestor, including the root.
    $cursor = $Path
    while ($cursor) {
        # Get-Item also detects dangling links that Test-Path may report absent.
        try { $item = Get-Item -LiteralPath $cursor -Force -ErrorAction Stop }
        catch [System.Management.Automation.ItemNotFoundException] { $item = $null }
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

function Assert-ArtifactMetadata {
    param([Parameter(Mandatory)] $Artifact)
    foreach ($field in @('local_destination', 'download_url', 'published_sha256', 'checksum_source')) {
        if ($field -notin $Artifact.PSObject.Properties.Name -or
            $Artifact.$field -isnot [string] -or [string]::IsNullOrWhiteSpace($Artifact.$field)) {
            throw "Artifact metadata requires a nonempty $field."
        }
    }
    if ('expected_size_bytes' -notin $Artifact.PSObject.Properties.Name -or
        ($Artifact.expected_size_bytes -isnot [int] -and $Artifact.expected_size_bytes -isnot [long]) -or
        $Artifact.expected_size_bytes -le 0) {
        throw 'Artifact metadata requires a positive integer expected_size_bytes.'
    }
    if ($Artifact.published_sha256 -notmatch '^[a-fA-F0-9]{64}$') {
        throw 'Artifact metadata requires a 64-digit published_sha256.'
    }
    $url = $null
    if (-not [Uri]::TryCreate($Artifact.download_url, [UriKind]::Absolute, [ref]$url) -or
        $url.Scheme -ne 'https' -or $url.UserInfo) {
        throw 'Artifact download_url must be an absolute HTTPS URL without credentials.'
    }
}

function Read-ArtifactManifest {
    param([Parameter(Mandatory)][string] $Path, [Parameter(Mandatory)][string] $ArtifactRoot)
    $manifest = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
    foreach ($section in @('runtime', 'model')) {
        if ($null -eq $manifest -or $section -notin $manifest.PSObject.Properties.Name -or $null -eq $manifest.$section) {
            throw "Manifest requires a $section artifact."
        }
        Assert-ArtifactMetadata -Artifact $manifest.$section
        $null = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $manifest.$section.local_destination
    }
    foreach ($field in @('extract_destination', 'executable')) {
        if ($field -notin $manifest.runtime.PSObject.Properties.Name -or
            $manifest.runtime.$field -isnot [string] -or [string]::IsNullOrWhiteSpace($manifest.runtime.$field)) {
            throw "Runtime metadata requires a nonempty $field."
        }
    }
    $null = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $manifest.runtime.extract_destination
    $null = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath "$($manifest.runtime.extract_destination)/$($manifest.runtime.executable)"
    return $manifest
}

function ConvertTo-NativeArguments {
    param([Parameter(Mandatory)][AllowEmptyCollection()][AllowEmptyString()][string[]] $Arguments)
    $passingMode = Get-Variable -Name PSNativeCommandArgumentPassing -ValueOnly -ErrorAction SilentlyContinue
    foreach ($argument in $Arguments) {
        if ($PSVersionTable.PSVersion.Major -le 5 -or $null -eq $passingMode -or $passingMode -eq 'Legacy') {
            # Legacy PowerShell rebuilds a Windows command line. Quote each CRT
            # token explicitly, doubling backslashes before quotes/end quotes.
            $escaped = [regex]::Replace($argument, '(\\*)"', '$1$1\"')
            $escaped = [regex]::Replace($escaped, '(\\+)$', '$1$1')
            '"' + $escaped + '"'
        }
        else { $argument }
    }
}

function Invoke-ArtifactScope {
    param([Parameter(Mandatory)][string] $ArtifactRoot, [Parameter(Mandatory)][scriptblock] $Action,
        [string] $WorkingDirectory = $ArtifactRoot)
    $saved = @{}
    $previousLocation = Get-Location
    $locations = @{
        TEMP = 'temp'; TMP = 'temp'; LLAMA_CACHE = 'cache/llama.cpp'
        XDG_CACHE_HOME = 'cache'; HF_HOME = 'cache/huggingface'
        LOCALAPPDATA = 'cache/local'; APPDATA = 'cache/roaming'
    }
    try {
        foreach ($name in $locations.Keys) {
            $saved[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
            $path = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $locations[$name]
            # New-Item -Force can silently return nothing when a file occupies
            # the directory path in Windows PowerShell 5.1. Require a directory.
            [IO.Directory]::CreateDirectory($path) | Out-Null
            [Environment]::SetEnvironmentVariable($name, $path, 'Process')
        }
        # Failed Push-Location still pushes in Windows PowerShell 5.1. Avoid
        # touching the caller's stack, including when the destination is missing.
        Set-Location -LiteralPath $WorkingDirectory
        & $Action
    }
    finally {
        try { Set-Location -LiteralPath $previousLocation.Path }
        finally {
            foreach ($name in $saved.Keys) {
                [Environment]::SetEnvironmentVariable($name, $saved[$name], 'Process')
            }
        }
    }
}

function Get-VerifiedArtifact {
    param([Parameter(Mandatory)] $Artifact, [Parameter(Mandatory)][string] $ArtifactRoot)

    Assert-ArtifactMetadata -Artifact $Artifact
    $destination = Resolve-ArtifactPath -ArtifactRoot $ArtifactRoot -RelativePath $Artifact.local_destination
    if ((Test-Path -LiteralPath $destination) -and -not (Test-Path -LiteralPath $destination -PathType Leaf)) {
        throw "Artifact destination is not a file: $destination"
    }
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
        if ($sha -ne $Artifact.published_sha256) {
            throw 'Published SHA-256 mismatch. Existing files are not overwritten; inspect/remove the rejected file before retrying.'
        }
        Write-Host "Matches published digest recorded from: $($Artifact.checksum_source)"
        Write-Host 'This checks byte identity against the manifest, not independent publisher authentication or file safety.'
        if ($candidate -eq $partial) {
            # File.Move fails if any destination already exists; it never nests
            # a download inside a directory created by a concurrent invocation.
            [IO.File]::Move($partial, $destination)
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
