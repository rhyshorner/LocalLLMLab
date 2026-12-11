# Local fixtures only: no downloads, inference, system changes or artifact cleanup.
#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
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
    # PowerShell resolves variables through calling scopes, case-insensitively.
    # An Action parameter here would shadow a caller's $action inside its wrapper.
    param([scriptblock] $Operation, [string] $MessagePattern)
    try { $null = & $Operation }
    catch {
        if ($_.Exception.Message -notmatch $MessagePattern) { throw }
        $script:passedChecks++
        return
    }
    throw 'Expected fixture action to be rejected.'
}

function Get-LocationStackPaths {
    param([System.Management.Automation.PathInfoStack] $Stack = (Get-Location -Stack))
    # Get-Location emits the stack collection itself in Windows PowerShell 5.1.
    # Enumerate explicitly so empty stacks emit nothing and each item is PathInfo.
    foreach ($entry in $Stack.GetEnumerator()) { $entry.Path }
}

function Assert-StackPaths {
    param([string[]] $Actual, [string[]] $Expected, [string] $Description)
    Assert-Equal $Actual.Count $Expected.Count "$Description entry count"
    for ($index = 0; $index -lt $Expected.Count; $index++) {
        Assert-Equal $Actual[$index] $Expected[$index] "$Description[$index]"
    }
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
$originalStackName = (Get-Location -Stack).Name
$originalStack = @(Get-LocationStackPaths)
$nativeShell = Join-Path $env:SystemRoot 'System32/WindowsPowerShell/v1.0/powershell.exe'

function Assert-Restored {
    param([string[]] $ExpectedStack = $originalStack, [string] $ExpectedStackName = $originalStackName)
    foreach ($variableName in $originalEnvironment.Keys) {
        Assert-Equal ([Environment]::GetEnvironmentVariable($variableName, 'Process')) $originalEnvironment[$variableName] "Restored $variableName"
    }
    Assert-Equal (Get-Location).Path $originalDirectory 'Restored working directory'
    Assert-Equal (Get-Location -Stack).Name $ExpectedStackName 'Restored active location stack'
    Assert-StackPaths -Actual @(Get-LocationStackPaths) -Expected $ExpectedStack -Description 'Restored caller location stack'
}

# Regression: preserve a caller's $action binding inside the rejection wrapper.
# The second wrapper entry fails immediately, rather than exhausting call depth.
$script:wrapperEntries = 0
$script:bodyEntries = 0
$action = { $script:bodyEntries++; throw 'Expected action binding failure' }
Assert-Rejected {
    $script:wrapperEntries++
    if ($script:wrapperEntries -gt 1) { throw 'Unexpected recursive rejection wrapper' }
    & $action
} '^Expected action binding failure$'
Assert-Equal $script:wrapperEntries 1 'Rejection wrapper executed once'
Assert-Equal $script:bodyEntries 1 'Caller action executed once'
Assert-Restored

# Exercise success/failure with both empty and populated default caller stacks.
# Save/rebuild its exact contents so an already populated or named caller is safe.
$savedDefaultStack = @(Get-LocationStackPaths -Stack (Get-Location -StackName 'default'))
try {
    Set-Location -StackName 'default'
    while ((Get-Location -Stack).Count -gt 0) { Pop-Location }
    Set-Location -LiteralPath $originalDirectory
    foreach ($stackScenario in @('empty', 'populated')) {
        $expectedScenarioStack = @()
        if ($stackScenario -eq 'populated') {
            Push-Location -LiteralPath (Join-Path $repositoryRoot 'scripts')
            Push-Location -LiteralPath (Join-Path $repositoryRoot 'docs')
            Push-Location -LiteralPath (Join-Path $repositoryRoot 'scripts')
            Push-Location -LiteralPath $originalDirectory
            $expectedScenarioStack = @(
                (Join-Path $repositoryRoot 'scripts'), (Join-Path $repositoryRoot 'docs'),
                (Join-Path $repositoryRoot 'scripts'), $originalDirectory
            )
        }
        $scenarioStack = @(Get-LocationStackPaths)
        Assert-StackPaths -Actual $scenarioStack -Expected $expectedScenarioStack -Description "$stackScenario snapshot"
        if ($stackScenario -eq 'populated') {
            $wrongOrder = @($scenarioStack[1], $scenarioStack[0], $scenarioStack[2], $scenarioStack[3])
            Assert-Rejected {
                Assert-StackPaths -Actual $scenarioStack -Expected $wrongOrder -Description 'Stack order regression'
            } '^Stack order regression\[0\]:'
        }

        # Success and deliberately failed native fixture, with inherited process settings.
        foreach ($mode in @('success', 'failure')) {
            $script:fixtureActionEntries = 0
            $fixtureAction = {
                $script:fixtureActionEntries++
                if ($script:fixtureActionEntries -gt 1) { throw 'Unexpected recursive fixture action' }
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
                Assert-Rejected { Invoke-ArtifactScope -ArtifactRoot $root -Action $fixtureAction } '^Deliberate fixture failure$'
            }
            else { Invoke-ArtifactScope -ArtifactRoot $root -Action $fixtureAction }
            Assert-Equal $script:fixtureActionEntries 1 "Exactly one $mode fixture action"
            Assert-Restored -ExpectedStack $scenarioStack -ExpectedStackName 'default'
        }

        # Regression: a failed scope entry must not push an extra caller entry.
        $script:missingDirectoryActionEntries = 0
        Assert-Rejected {
            Invoke-ArtifactScope -ArtifactRoot $root -WorkingDirectory (Join-Path $root 'missing') -Action {
                $script:missingDirectoryActionEntries++
                throw 'Action must not run'
            }
        } 'Cannot find path|does not exist'
        Assert-Equal $script:missingDirectoryActionEntries 0 'Missing directory prevented callback execution'
        Assert-Restored -ExpectedStack $scenarioStack -ExpectedStackName 'default'
        while ((Get-Location -Stack).Count -gt 0) { Pop-Location }
        Set-Location -LiteralPath $originalDirectory
    }
}
finally {
    Set-Location -StackName 'default'
    while ((Get-Location -Stack).Count -gt 0) { Pop-Location }
    # Replay bottom to top; Push-Location saves the directory being left.
    for ($index = $savedDefaultStack.Count - 1; $index -ge 0; $index--) {
        Set-Location -LiteralPath $savedDefaultStack[$index]
        Push-Location -LiteralPath $originalDirectory
    }
    Set-Location -StackName $originalStackName
    Set-Location -LiteralPath $originalDirectory
}
Assert-Restored

# A cache path occupied by a file induces harmless setup failure.
$blockedRoot = Join-Path $fixtureRoot 'blocked-cache'
New-Item -ItemType Directory -Path $blockedRoot | Out-Null
$blockedCachePath = Join-Path $blockedRoot 'cache'
Set-Content -LiteralPath $blockedCachePath -Value 'fixture obstruction'
Assert-Equal (Test-Path -LiteralPath $blockedCachePath -PathType Leaf) $true 'Cache obstruction is a file'
$script:blockedCallbackEntries = 0
Assert-Rejected {
    Invoke-ArtifactScope -ArtifactRoot $blockedRoot -Action {
        $script:blockedCallbackEntries++
        throw 'Action must not run'
    }
} 'already exists|not a container|not a directory|file exists|could not find|cannot find'
Assert-Equal $script:blockedCallbackEntries 0 'Cache obstruction prevented callback execution'
Assert-Equal (Test-Path -LiteralPath $blockedCachePath -PathType Leaf) $true 'Cache obstruction remains a file'
Assert-Equal ((Get-Content -LiteralPath $blockedCachePath -Raw).Trim()) 'fixture obstruction' 'Cache obstruction contents preserved'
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
