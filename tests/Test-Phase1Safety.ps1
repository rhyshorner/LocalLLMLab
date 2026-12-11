# Offline synthetic fixtures only. No downloaded runtime/model is executed.
#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repositoryRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $repositoryRoot 'scripts/Provisioning.ps1')
$safetyRoot = Resolve-ArtifactRoot -ArtifactRoot (Join-Path $repositoryRoot ("temp/safety space $([char]0x03A9)-$([guid]::NewGuid().ToString('N'))")) -RepositoryRoot $repositoryRoot
New-Item -ItemType Directory -Path $safetyRoot | Out-Null
Set-Content -LiteralPath (Join-Path $safetyRoot 'SYNTHETIC-TEST-ONLY.txt') -Value 'Generated probes, empty model placeholders and logs here are test fixtures, not genuine runtime/model artifacts or inference evidence.'
Write-Host "Synthetic safety fixtures retained: $safetyRoot"
$script:safetyChecks = 0

function Assert-Safety {
    param([bool] $Condition, [string] $Description)
    if (-not $Condition) { throw $Description }
    $script:safetyChecks++
}
function Assert-SafetyFailure {
    param([scriptblock] $Operation, [string] $Pattern)
    try { $null = & $Operation }
    catch {
        if ($_.Exception.Message -notmatch $Pattern) { throw }
        $script:safetyChecks++
        return
    }
    throw 'Expected safety fixture to fail.'
}
# Even a broken guard must not turn these tests into a real network request.
function Invoke-WebRequest {
    [CmdletBinding()]
    param([string] $Uri, [string] $OutFile, [switch] $UseBasicParsing)
    throw 'Unexpected network acquisition in an offline fixture.'
}

$manifestPath = Join-Path $repositoryRoot 'config/artifacts.json'
$manifest = Read-ArtifactManifest -Path $manifestPath -ArtifactRoot $safetyRoot
foreach ($mutation in @('missing-hash', 'empty-hash', 'null-size', 'zero-size', 'bad-url', 'traversal')) {
    $invalid = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    switch ($mutation) {
        'missing-hash' { $invalid.model.PSObject.Properties.Remove('published_sha256') }
        'empty-hash' { $invalid.model.published_sha256 = '' }
        'null-size' { $invalid.model.expected_size_bytes = $null }
        'zero-size' { $invalid.model.expected_size_bytes = 0 }
        'bad-url' { $invalid.model.download_url = 'file:///C:/unexpected' }
        'traversal' { $invalid.model.local_destination = '../escape.gguf' }
    }
    $invalidPath = Join-Path $safetyRoot "$mutation.json"
    $invalid | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $invalidPath -Encoding UTF8
    Assert-SafetyFailure { Read-ArtifactManifest -Path $invalidPath -ArtifactRoot $safetyRoot } 'metadata|HTTPS|relative artifact path'
}
$malformedPath = Join-Path $safetyRoot 'malformed.json'
Set-Content -LiteralPath $malformedPath -Value '{'
Assert-SafetyFailure { Read-ArtifactManifest -Path $malformedPath -ArtifactRoot $safetyRoot } 'JSON|Invalid|primitive|brace|object'

# Rejected existing artifacts are never overwritten or downloaded again.
$bytes = [Text.Encoding]::UTF8.GetBytes('synthetic artifact')
$cachedPath = Join-Path $safetyRoot 'cached.fixture'
[IO.File]::WriteAllBytes($cachedPath, $bytes)
$goodHash = (Get-FileHash -LiteralPath $cachedPath -Algorithm SHA256).Hash.ToLowerInvariant()
$artifact = [pscustomobject]@{
    local_destination = 'cached.fixture'; download_url = 'https://example.invalid/fixture'
    expected_size_bytes = $bytes.Length; published_sha256 = $goodHash
    checksum_source = 'offline synthetic fixture'
}
Assert-Safety ((Get-VerifiedArtifact -Artifact $artifact -ArtifactRoot $safetyRoot) -ceq $cachedPath) 'Cached verified file was not reused.'
$artifact.expected_size_bytes++
Assert-SafetyFailure { Get-VerifiedArtifact -Artifact $artifact -ArtifactRoot $safetyRoot } 'Size mismatch'
$artifact.expected_size_bytes = $bytes.Length
$artifact.published_sha256 = '0' * 64
Assert-SafetyFailure { Get-VerifiedArtifact -Artifact $artifact -ArtifactRoot $safetyRoot } 'SHA-256 mismatch'
Assert-Safety ((Get-FileHash -LiteralPath $cachedPath -Algorithm SHA256).Hash.ToLowerInvariant() -ceq $goodHash) 'Rejected cached artifact was modified.'
$artifact.published_sha256 = $goodHash
$artifact.local_destination = 'directory.fixture'
New-Item -ItemType Directory -Path (Join-Path $safetyRoot $artifact.local_destination) | Out-Null
Assert-SafetyFailure { Get-VerifiedArtifact -Artifact $artifact -ArtifactRoot $safetyRoot } 'destination is not a file'

# Simulate a destination appearing after download, without contacting a server.
function Test-DownloadPublicationRace {
    $raceDestination = Join-Path $safetyRoot 'race.fixture'
    $artifact.local_destination = 'race.fixture'
    function Invoke-WebRequest {
        [CmdletBinding()]
        param([string] $Uri, [string] $OutFile, [switch] $UseBasicParsing)
        [IO.File]::WriteAllBytes($OutFile, $bytes)
        New-Item -ItemType Directory -Path $raceDestination | Out-Null
        Set-Content -LiteralPath (Join-Path $raceDestination 'sentinel') -Value 'preserve'
    }
    Assert-SafetyFailure { Get-VerifiedArtifact -Artifact $artifact -ArtifactRoot $safetyRoot } 'already exists|cannot create|denied'
    Assert-Safety (Test-Path -LiteralPath (Join-Path $raceDestination 'sentinel')) 'Concurrent destination was modified.'
    Assert-Safety (@(Get-ChildItem -LiteralPath $raceDestination).Count -eq 1) 'Partial download was nested inside the destination.'
    Assert-Safety (@(Get-ChildItem -LiteralPath $safetyRoot -Filter '*.partial').Count -eq 0) 'Own failed download was not cleaned up.'
}
$originalTls = [Net.ServicePointManager]::SecurityProtocol
Test-DownloadPublicationRace
Assert-Safety ([Net.ServicePointManager]::SecurityProtocol -eq $originalTls) 'Download failure leaked process TLS settings.'

# Force an extraction publication race through the real installer. Only the
# manifest input and extraction timing are substituted; no acquired binary runs.
function Test-RuntimePublicationRace {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zipSource = Join-Path $safetyRoot 'zip-source'
    New-Item -ItemType Directory -Path $zipSource | Out-Null
    Set-Content -LiteralPath (Join-Path $zipSource 'llama-cli.exe') -Value 'not executable: synthetic ZIP member'
    $zipPath = Join-Path $safetyRoot 'synthetic.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($zipSource, $zipPath)
    $syntheticManifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    $syntheticManifest.runtime.local_destination = 'synthetic.zip'
    $syntheticManifest.runtime.extract_destination = 'synthetic-runtime'
    $syntheticManifest.runtime.expected_size_bytes = (Get-Item -LiteralPath $zipPath).Length
    $syntheticManifest.runtime.published_sha256 = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $raceRuntime = Join-Path $safetyRoot 'synthetic-runtime'
    function Get-Content {
        [CmdletBinding()]
        param([string] $LiteralPath, [switch] $Raw)
        if ($LiteralPath -eq $manifestPath) { $syntheticManifest | ConvertTo-Json -Depth 10 }
        else { Microsoft.PowerShell.Management\Get-Content -LiteralPath $LiteralPath -Raw:$Raw }
    }
    function Expand-Archive {
        [CmdletBinding()]
        param([string] $LiteralPath, [string] $DestinationPath)
        Microsoft.PowerShell.Archive\Expand-Archive -LiteralPath $LiteralPath -DestinationPath $DestinationPath -ErrorAction Stop
        New-Item -ItemType Directory -Path $raceRuntime | Out-Null
        Set-Content -LiteralPath (Join-Path $raceRuntime 'sentinel') -Value 'preserve'
    }
    Assert-SafetyFailure { & (Join-Path $repositoryRoot 'scripts/Install-Runtime.ps1') -ArtifactRoot $safetyRoot } 'already exists|cannot create|denied'
    Assert-Safety (@(Get-ChildItem -LiteralPath $raceRuntime).Count -eq 1 -and (Test-Path -LiteralPath (Join-Path $raceRuntime 'sentinel'))) 'Extraction was nested in or overwrote the concurrent destination.'
    Assert-Safety (@(Get-ChildItem -LiteralPath $safetyRoot -Filter 'synthetic-runtime.*.partial').Count -eq 0) 'Own extraction staging was not cleaned up.'
}
Test-RuntimePublicationRace

# Path inspection must propagate access failures, not treat them as absence.
function Test-PathInspectionFailure {
    function Get-Item {
        [CmdletBinding()]
        param([string] $LiteralPath, [switch] $Force)
        throw [UnauthorizedAccessException]::new('Synthetic access denied')
    }
    Assert-SafetyFailure { Assert-ArtifactPath -Path $safetyRoot } 'Synthetic access denied'
}
Test-PathInspectionFailure

# Nested scopes restore an originally absent variable through the outer scope.
$originalCache = [Environment]::GetEnvironmentVariable('LLAMA_CACHE', 'Process')
$originalDirectory = (Get-Location).Path
$nestedRoot = Join-Path $safetyRoot 'nested'
try {
    [Environment]::SetEnvironmentVariable('LLAMA_CACHE', $null, 'Process')
    Invoke-ArtifactScope -ArtifactRoot $safetyRoot -Action {
        $outerCache = $env:LLAMA_CACHE
        Assert-SafetyFailure {
            Invoke-ArtifactScope -ArtifactRoot $nestedRoot -Action { throw 'Expected nested failure' }
        } '^Expected nested failure$'
        Assert-Safety ($env:LLAMA_CACHE -ceq $outerCache) 'Nested scope did not restore outer cache.'
        Assert-Safety ((Get-Location).Path -ceq $safetyRoot) 'Nested scope did not restore outer directory.'
    }
    Assert-Safety ($null -eq [Environment]::GetEnvironmentVariable('LLAMA_CACHE', 'Process')) 'Originally absent cache variable was not removed.'
    Assert-Safety ((Get-Location).Path -ceq $originalDirectory) 'Outer scope did not restore caller directory.'
}
finally { [Environment]::SetEnvironmentVariable('LLAMA_CACHE', $originalCache, 'Process') }

# Compile a tiny argument/exit-code probe with the framework already in PS 5.1.
# The legacy compiler can fail with Unicode TEMP/TMP paths. Stage compilation
# separately; execution and all native argument assertions remain Unicode tests.
$compilerRoot = Resolve-ArtifactRoot -ArtifactRoot (Join-Path $repositoryRoot "temp/probe-build-$([guid]::NewGuid().ToString('N'))") -RepositoryRoot $repositoryRoot
if ($compilerRoot -match '[^\x00-\x7F]') {
    throw 'The PowerShell 5.1 compiler staging path must be ASCII-only. Run this fixture from an ASCII checkout path.'
}
[IO.Directory]::CreateDirectory($compilerRoot) | Out-Null
Set-Content -LiteralPath (Join-Path $compilerRoot 'SYNTHETIC-TEST-ONLY.txt') -Value "Retained ASCII compiler staging for $safetyRoot; no acquired model/runtime artifacts." -Encoding UTF8
Write-Host "ASCII compiler staging retained for manual review: $compilerRoot"
$compiledProbePath = Resolve-ArtifactPath -ArtifactRoot $compilerRoot -RelativePath 'ArgumentProbe.exe'
$probePath = Join-Path $safetyRoot 'ArgumentProbe.exe'
Invoke-ArtifactScope -ArtifactRoot $compilerRoot -Action {
    Add-Type -TypeDefinition 'using System; using System.Text; public static class Phase1ArgumentProbe { public static int Main(string[] args) { Console.WriteLine(args.Length); foreach (string arg in args) Console.WriteLine(Convert.ToBase64String(Encoding.UTF8.GetBytes(arg))); return Environment.GetEnvironmentVariable("LOCAL_LLM_LAB_PROBE_FAILURE") == "1" ? 7 : 0; } }' -OutputAssembly $compiledProbePath -OutputType ConsoleApplication
}
[IO.File]::Copy($compiledProbePath, $probePath)
Assert-Safety ((Get-FileHash -LiteralPath $compiledProbePath -Algorithm SHA256).Hash -ceq (Get-FileHash -LiteralPath $probePath -Algorithm SHA256).Hash) 'Unicode probe copy differs from compiled staging output.'
$values = @('Say "hello".', "space $([char]0x03A9)", 'a\"b', "first`nsecond", 'trailing space \', '', 'plain', 'ends\\', '"')
$nativeValues = @(ConvertTo-NativeArguments -Arguments $values)
$probeOutput = @(& $probePath @nativeValues)
Assert-Safety ($LASTEXITCODE -eq 0 -and [int]$probeOutput[0] -eq $values.Count) 'Wrong synthetic native argument count/exit.'
for ($index = 0; $index -lt $values.Count; $index++) {
    $actual = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($probeOutput[$index + 1]))
    Assert-Safety ($actual -ceq $values[$index]) "Native argument $index changed."
}

# Exercise the actual inference wrapper with only our probe and empty placeholder.
$runtimePath = Resolve-ArtifactPath -ArtifactRoot $safetyRoot -RelativePath $manifest.runtime.extract_destination
New-Item -ItemType Directory -Path $runtimePath | Out-Null
[IO.File]::Copy($probePath, (Join-Path $runtimePath $manifest.runtime.executable))
$modelPath = Resolve-ArtifactPath -ArtifactRoot $safetyRoot -RelativePath $manifest.model.local_destination
New-Item -ItemType Directory -Path (Split-Path -Parent $modelPath) | Out-Null
[IO.File]::WriteAllBytes($modelPath, [byte[]]@())
$testPrompt = "Say `"hello`" $([char]0x03A9) \"
$startScript = Join-Path $repositoryRoot 'scripts/Start-Inference.ps1'
$output = @(& $startScript -ArtifactRoot $safetyRoot -Prompt $testPrompt -Threads 2 -ContextTokens 1024 -OutputTokens 128)
$decoded = @($output | Select-Object -Skip 1 | ForEach-Object { [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($_)) })
Assert-Safety ($decoded[-1] -ceq $testPrompt) 'Inference wrapper changed prompt bytes.'
$results = @(Get-ChildItem -LiteralPath (Join-Path $safetyRoot 'results') -Directory)
Assert-Safety ($results.Count -eq 1) 'Expected one synthetic success result.'
Assert-Safety ((Get-Content -LiteralPath (Join-Path $results[0].FullName 'exit-code.txt') -Raw).Trim() -eq '0') 'Success exit code was not recorded.'
$originalFailure = [Environment]::GetEnvironmentVariable('LOCAL_LLM_LAB_PROBE_FAILURE', 'Process')
try {
    [Environment]::SetEnvironmentVariable('LOCAL_LLM_LAB_PROBE_FAILURE', '1', 'Process')
    Assert-SafetyFailure { & $startScript -ArtifactRoot $safetyRoot -Prompt $testPrompt } 'exited with code 7'
}
finally { [Environment]::SetEnvironmentVariable('LOCAL_LLM_LAB_PROBE_FAILURE', $originalFailure, 'Process') }
Assert-Safety ((Get-Location).Path -ceq $originalDirectory) 'Native failure leaked directory state.'
$exitCodes = @(Get-ChildItem -LiteralPath (Join-Path $safetyRoot 'results') -Filter 'exit-code.txt' -Recurse | ForEach-Object { (Get-Content -LiteralPath $_.FullName -Raw).Trim() })
Assert-Safety ($exitCodes.Count -eq 2 -and '0' -in $exitCodes -and '7' -in $exitCodes) 'Native success/failure exit-code evidence is incomplete.'

function Test-TranscriptFailure {
    function Start-Transcript {
        [CmdletBinding()]
        param([string] $LiteralPath)
        throw 'Expected transcript fixture failure'
    }
    Assert-SafetyFailure { & $startScript -ArtifactRoot $safetyRoot -Prompt $testPrompt } '^Expected transcript fixture failure$'
    Assert-Safety ((Get-Location).Path -ceq $originalDirectory) 'Transcript failure leaked directory state.'
    Assert-Safety ([Environment]::GetEnvironmentVariable('LLAMA_CACHE', 'Process') -ceq $originalCache) 'Transcript failure leaked cache environment.'
}
Test-TranscriptFailure
# Deliberately invalid synthetic executable: startup must fail, not reuse code 0.
[IO.File]::WriteAllText((Join-Path $runtimePath $manifest.runtime.executable), 'not an executable')
Assert-SafetyFailure { & $startScript -ArtifactRoot $safetyRoot -Prompt $testPrompt } 'valid|cannot be run|not.*supported|failed to run|denied'
Assert-Safety ((Get-Location).Path -ceq $originalDirectory) 'Startup failure leaked directory state.'
Assert-Safety ([Environment]::GetEnvironmentVariable('LLAMA_CACHE', 'Process') -ceq $originalCache) 'Startup failure leaked cache environment.'
Write-Host "PASS: $script:safetyChecks safety assertions; all native execution used synthetic probes, not models."
