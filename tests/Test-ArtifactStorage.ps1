# Local fixtures only: no downloads, inference, system changes or artifact cleanup.
#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $repositoryRoot 'scripts/Provisioning.ps1')
$fixtureRoot = Resolve-ArtifactRoot -ArtifactRoot (Join-Path $repositoryRoot "temp/phase1-fixtures-$([guid]::NewGuid().ToString('N'))") -RepositoryRoot $repositoryRoot
New-Item -ItemType Directory -Path $fixtureRoot | Out-Null
Write-Host "Retained local fixtures: $fixtureRoot"
$script:passedChecks = 0

function Assert-Equal {
    param($Actual, $Expected, [string] $Description)
    if ($Actual -cne $Expected) { throw "${Description}: expected '$Expected', got '$Actual'." }
    $script:passedChecks++
}

function Assert-Rejected {
    param([scriptblock] $Action, [string] $MessagePattern)
    try { $null = & $Action }
    catch {
        if ($_.Exception.Message -notmatch $MessagePattern) { throw }
        $script:passedChecks++
        return
    }
    throw 'Expected fixture action to be rejected.'
}

$root = Resolve-ArtifactRoot -ArtifactRoot (Join-Path $fixtureRoot 'portable root') -RepositoryRoot $repositoryRoot
New-Item -ItemType Directory -Path $root | Out-Null
$layout = @{
    TEMP = 'temp'; TMP = 'temp'; LLAMA_CACHE = 'cache/llama.cpp'
    XDG_CACHE_HOME = 'cache'; HF_HOME = 'cache/huggingface'
    LOCALAPPDATA = 'cache/local'; APPDATA = 'cache/roaming'
}
$originalEnvironment = @{}
foreach ($name in $layout.Keys) {
    $originalEnvironment[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
}
$originalDirectory = (Get-Location).Path
$nativeShell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'

function Assert-Restored {
    foreach ($variableName in $originalEnvironment.Keys) {
        Assert-Equal ([Environment]::GetEnvironmentVariable($variableName, 'Process')) $originalEnvironment[$variableName] "Restored $variableName"
    }
    Assert-Equal (Get-Location).Path $originalDirectory 'Restored working directory'
}

# Success and deliberately failed native fixture, with inherited process settings.
foreach ($mode in @('success', 'failure')) {
    $action = {
        foreach ($variableName in $layout.Keys) {
            $expected = Resolve-ArtifactPath -ArtifactRoot $root -RelativePath $layout[$variableName]
            $actual = [Environment]::GetEnvironmentVariable($variableName, 'Process')
            Assert-Equal $actual $expected "Portable $variableName"
            $marker = Join-Path $actual "$variableName-$mode.fixture"
            Set-Content -LiteralPath $marker -Value 'fixture only'
            Assert-Equal (Test-Path -LiteralPath $marker -PathType Leaf) $true 'Cache/temp fixture write'
        }
        Assert-Equal (Get-Location).Path $root 'Scoped working directory'
        # Child expressions test inheritance; no policy override or script loading.
        $childOutput = & $nativeShell -NoProfile -NonInteractive -Command '[pscustomobject]@{TempFile=[IO.Path]::GetTempFileName(); Cache=$env:LLAMA_CACHE; Directory=(Get-Location).Path} | ConvertTo-Json -Compress'
        Assert-Equal $LASTEXITCODE 0 'Native fixture success'
        $child = $childOutput | ConvertFrom-Json
        Assert-Equal (Split-Path -Parent $child.TempFile) (Join-Path $root 'temp') 'Native temporary file placement'
        Assert-Equal $child.Cache (Join-Path $root 'cache/llama.cpp') 'Native cache environment'
        Assert-Equal $child.Directory $root 'Native working directory'
        if ($mode -eq 'failure') {
            Set-Location -LiteralPath (Join-Path $root 'temp')
            & $nativeShell -NoProfile -NonInteractive -Command 'exit 7'
            Assert-Equal $LASTEXITCODE 7 'Deliberate native failure'
            throw 'Deliberate fixture failure'
        }
    }
    if ($mode -eq 'failure') {
        Assert-Rejected { Invoke-ArtifactScope -ArtifactRoot $root -Action $action } '^Deliberate fixture failure$'
    }
    else { Invoke-ArtifactScope -ArtifactRoot $root -Action $action }
    Assert-Restored
}

# Missing working directory fails after environment setup; all settings restore.
Assert-Rejected {
    Invoke-ArtifactScope -ArtifactRoot $root -WorkingDirectory (Join-Path $root 'missing') -Action { throw 'Action must not run' }
} 'Cannot find path|does not exist'
Assert-Restored

# A cache path occupied by a file induces harmless setup failure.
$blockedRoot = Join-Path $fixtureRoot 'blocked-cache'
New-Item -ItemType Directory -Path $blockedRoot | Out-Null
Set-Content -LiteralPath (Join-Path $blockedRoot 'cache') -Value 'fixture obstruction'
Assert-Rejected { Invoke-ArtifactScope -ArtifactRoot $blockedRoot -Action { throw 'Action must not run' } } 'already exists|not a container|not a directory|file exists|could not find|cannot find'
Assert-Restored

# Resolve the same manifest children under default and portable roots.
$manifest = Get-Content -LiteralPath (Join-Path $repositoryRoot 'config/artifacts.json') -Raw | ConvertFrom-Json
$defaultRoot = Resolve-ArtifactRoot -RepositoryRoot $repositoryRoot
Assert-Equal $defaultRoot $repositoryRoot 'Default repository root'
foreach ($selectedRoot in @($defaultRoot, $root)) {
    foreach ($relative in @($manifest.runtime.local_destination, $manifest.runtime.extract_destination, $manifest.model.local_destination, 'temp', 'cache', 'results/fixture')) {
        Assert-Equal (Resolve-ArtifactPath -ArtifactRoot $selectedRoot -RelativePath $relative) ([IO.Path]::GetFullPath((Join-Path $selectedRoot $relative))) 'Contained artifact layout'
    }
}
foreach ($relative in @('../escape', 'models/../../escape', $fixtureRoot, '\rooted', 'models/file:stream', 'models/*', 'models/trailing.')) {
    Assert-Rejected { Resolve-ArtifactPath -ArtifactRoot $root -RelativePath $relative } 'relative artifact path|escapes ArtifactRoot'
}
foreach ($invalidRoot in @('relative', '\\server\share', '\\?\C:\Lab', 'C:\', 'C:\Lab:stream')) {
    Assert-Rejected { Resolve-ArtifactRoot -ArtifactRoot $invalidRoot -RepositoryRoot $repositoryRoot } 'absolute local drive path|dedicated directory'
}

# Local NTFS junction fixture: validate both child and root reparse guards.
$junctionTarget = Join-Path $fixtureRoot 'junction-target'
$junctionPath = Join-Path $root 'redirect'
New-Item -ItemType Directory -Path $junctionTarget | Out-Null
New-Item -ItemType Junction -Path $junctionPath -Target $junctionTarget | Out-Null
Assert-Rejected { Resolve-ArtifactPath -ArtifactRoot $root -RelativePath 'redirect/escape' } 'reparse point'
Assert-Rejected { Resolve-ArtifactRoot -ArtifactRoot $junctionPath -RepositoryRoot $repositoryRoot } 'reparse point'
Assert-Restored
Write-Host "PASS: $script:passedChecks fixture assertions. No model/runtime executed. Fixtures retained for manual review."
