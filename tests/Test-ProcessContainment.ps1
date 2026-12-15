# Synthetic Phase 2C.1 feasibility only; no model/runtime, network, service or system changes.
#requires -Version 5.1
[CmdletBinding()]
param([ValidateSet('normal','force','close','crash','suspended-crash','resources','invalid')][string[]] $Scenario = @('normal','force','close','crash','suspended-crash','resources','invalid'))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repositoryRoot = Split-Path -Parent $PSScriptRoot
. (Join-Path $repositoryRoot 'scripts/Provisioning.ps1')
$runRoot = Resolve-ArtifactRoot -ArtifactRoot (Join-Path $repositoryRoot ('temp/process-containment-' + [guid]::NewGuid().ToString('N'))) -RepositoryRoot $repositoryRoot
if ($runRoot -match '[^\x00-\x7F]') { throw 'Use an ASCII checkout path for existing PowerShell 5.1 compiler compatibility.' }
[IO.Directory]::CreateDirectory($runRoot) | Out-Null
$probePath = Resolve-ArtifactPath -ArtifactRoot $runRoot -RelativePath 'ContainmentProbe.exe'
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'fixtures/JobContainmentProbe.cs') -Raw
Invoke-ArtifactScope -ArtifactRoot $runRoot -Action {
    Add-Type -TypeDefinition $source -OutputAssembly $probePath -OutputType ConsoleApplication
}
$owned = $null
try {
    $start = New-Object Diagnostics.ProcessStartInfo
    $start.FileName = $probePath
    $start.Arguments = (ConvertTo-NativeArguments -Arguments @('controller', $runRoot, ($Scenario -join ','))) -join ' '
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.WorkingDirectory = $runRoot
    $owned = New-Object Diagnostics.Process
    $owned.StartInfo = $start
    if (-not $owned.Start()) { throw 'Synthetic controller failed to start.' }
    if (-not $owned.WaitForExit(45000)) { throw 'Synthetic validation exceeded 45 seconds.' }
    $exitCode = $owned.ExitCode
    Get-Content -LiteralPath (Join-Path $runRoot 'results.txt')
    if ($exitCode -ne 0) { throw "Synthetic containment validation failed (exit $exitCode). Inspect $runRoot" }
    Write-Host "Evidence retained beneath ignored synthetic directory: $runRoot"
} finally {
    if ($null -ne $owned) {
        if (-not $owned.HasExited) { $owned.Kill(); $null = $owned.WaitForExit(5000) }
        $owned.Dispose()
    }
}
