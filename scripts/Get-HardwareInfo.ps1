# Read-only snapshot. CPU feature compatibility still requires runtime validation.
#requires -Version 5.1
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$os = Get-CimInstance Win32_OperatingSystem
$system = Get-CimInstance Win32_ComputerSystem
$cpus = @(Get-CimInstance Win32_Processor)
[pscustomobject]@{
    OS = $os.Caption
    OSVersion = $os.Version
    OSBuild = $os.BuildNumber
    OSArchitecture = $os.OSArchitecture
    Is64BitProcess = [Environment]::Is64BitProcess
    PowerShellVersion = $PSVersionTable.PSVersion.ToString()
    CPU = ($cpus.Name -join '; ')
    CPUArchitectureCodes = ($cpus.Architecture -join '; ')
    PhysicalCores = ($cpus | Measure-Object NumberOfCores -Sum).Sum
    LogicalProcessors = ($cpus | Measure-Object NumberOfLogicalProcessors -Sum).Sum
    InstalledRAMGiB = [math]::Round($system.TotalPhysicalMemory / 1GB, 2)
    AvailableRAMGiB = [math]::Round($os.FreePhysicalMemory * 1KB / 1GB, 2)
    Note = 'Architecture code 9 means x64; CPU SIMD support, DLL dependencies and practical capacity are not validated by this report.'
}
