using System.Collections.Immutable;
using LocalLLMLab.Application.Hardware;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Core.Hardware;

namespace LocalLLMLab.Application.Models;

public enum Suitability { Validated, LikelySuitable, ResourceConstrained, NotRecommended, Unknown }
public enum Compatibility { SupportedConfiguration, Incompatible, Unknown }
public enum RecommendationPurpose { Learning, Responsiveness, GeneralPurpose, Coding, Capability }
public enum AssessmentReason { UnsupportedEnvironment, CpuEvidenceMissing, UnsupportedArchitecture, ContextExceeded, IncompleteEstimate,
    StaleObservation, MemoryUnavailable, InsufficientMemory, InsufficientStorage, HistoricalEvidenceOnly, PurposeUnverified,
    CpuOnly, DerivedHeadDimensions, AdvisoryOverhead, WithinBudget, ArithmeticOverflow, InvalidConfiguration, StorageUnavailable, ScopedExecutionValidated }
public enum EstimateOrigin { Observed, Derived, PolicyEstimate, Unknown }
public sealed record MemoryComponent(ulong? Bytes, EstimateOrigin Origin);
/// <summary>Overhead is a user-configurable allowance, never a measured runtime allocation.</summary>
public sealed record AssessmentPolicy(ulong ReservedMemoryBytes = 1UL << 30, ulong RuntimeAllowanceBytes = 512UL << 20,
    TimeSpan? MaximumObservationAge = null);
public sealed record AssessmentConfiguration(uint ContextTokens, uint CacheBytesPerElement = 2, uint CpuThreads = 1);
public sealed record ModelAssessment(Compatibility Compatibility, Suitability Suitability, uint ContextTokens, ulong? AllocatedCacheTokens,
    MemoryComponent ArtifactStorage, MemoryComponent Weights, MemoryComponent KvCache, MemoryComponent RuntimeAllowance,
    ulong? KnownMemorySubtotalBytes, ulong? PlanningMemoryBytes, ulong? AvailableMemoryBytes, ulong? BudgetAfterHeadroomBytes,
    ImmutableArray<AssessmentReason> Reasons, bool HasHistoricalExecutionEvidence, RecommendationPurpose Purpose)
{
    public bool RuntimeAllocationEstimateComplete => false; // compute graph, allocator and OS residency are not measured here
    public ulong? VirtualAddressSpaceBytes => null;
    public ulong? CommittedMemoryBytes => null;
    public ulong? ResidentMemoryBytes => null;
    public ulong? ComputeBufferBytes => null;
    public override string ToString() => $"Model assessment: {Compatibility}, {Suitability} (advisory).";
}

/// <summary>Pure assessment of explicit snapshots. No I/O, native launch or admission authority.</summary>
public sealed class ModelAssessor
{
    public ModelAssessment Assess(GgufInspection inspection, HardwareInventorySnapshot hardware, AssessmentConfiguration configuration,
        AssessmentPolicy policy, DateTimeOffset now, RecommendationPurpose purpose = RecommendationPurpose.Learning,
        bool hasHistoricalExecutionEvidence = false, StorageInventory? selectedStorage = null, ulong additionalStorageBytes = 0,
        InferenceExecutionRecord? currentExecution = null, RuntimeIdentity? selectedRuntime = null)
    {
        ArgumentNullException.ThrowIfNull(inspection); ArgumentNullException.ThrowIfNull(hardware);
        ArgumentNullException.ThrowIfNull(configuration); ArgumentNullException.ThrowIfNull(policy);
        var reasons = ImmutableArray.CreateBuilder<AssessmentReason>(); reasons.Add(AssessmentReason.CpuOnly);
        Compatibility compatibility = Compatibility.Unknown;
        ulong? cache = null, allocated = null, subtotal = null, planning = null, budget = null;
        var model = inspection.Model;
        if (!hardware.WindowsX64Process || hardware.Environment.OperatingSystemArchitecture != "X64")
        { compatibility = Compatibility.Incompatible; reasons.Add(AssessmentReason.UnsupportedEnvironment); }
        bool invalid = configuration.ContextTokens == 0 || configuration.CacheBytesPerElement is not (2 or 4) || configuration.CpuThreads == 0 ||
            !Enum.IsDefined(purpose) || (policy.MaximumObservationAge ?? TimeSpan.FromMinutes(5)) <= TimeSpan.Zero;
        if (invalid) reasons.Add(AssessmentReason.InvalidConfiguration);
        bool cpuKnown = hardware.Cpu.Value?.Features.Any(f => f.Instruction == CpuInstruction.Sse2 && f.ProcessAvailable.Value == true) == true;
        // The approved package dispatches CPU variants; AVX2 absence alone is not a rejection.
        if (!cpuKnown) reasons.Add(AssessmentReason.CpuEvidenceMissing);
        bool architecture = model.Architecture is "qwen2" or "llama";
        if (!architecture) reasons.Add(AssessmentReason.UnsupportedArchitecture);
        bool contextExceeded = model.ContextCapacity is ulong cap && configuration.ContextTokens > cap;
        if (contextExceeded) reasons.Add(AssessmentReason.ContextExceeded);
        if (compatibility != Compatibility.Incompatible && cpuKnown && architecture && model.ContextCapacity.HasValue && !contextExceeded && !invalid)
            compatibility = Compatibility.SupportedConfiguration; // supported input shape, not runtime execution validation
        try
        {
            if (!invalid && architecture && model.BlockCount is > 0 && model.KeyValueHeads is > 0 && model.AttentionHeads is > 0 &&
                model.AttentionHeads % model.KeyValueHeads == 0)
            {
                ulong? key = model.KeyLength, value = model.ValueLength;
                if ((!key.HasValue || !value.HasValue) && model.EmbeddingLength is > 0 && model.EmbeddingLength % model.AttentionHeads == 0)
                {
                    key ??= model.EmbeddingLength / model.AttentionHeads; value ??= model.EmbeddingLength / model.AttentionHeads;
                    reasons.Add(AssessmentReason.DerivedHeadDimensions);
                }
                if (key is > 0 && value is > 0)
                {
                    // Assessed CPU non-flash, single-sequence unified KV allocation uses 256-cell padding.
                    allocated = checked(((ulong)configuration.ContextTokens + 255) / 256 * 256);
                    cache = checked(checked(checked(allocated.Value * model.BlockCount.Value) * model.KeyValueHeads.Value) *
                        checked(key.Value + value.Value) * configuration.CacheBytesPerElement);
                }
            }
            if (inspection.Aggregates.TensorStorageBytes is ulong weights && cache is ulong kv)
            { subtotal = checked(weights + kv); planning = checked(subtotal.Value + policy.RuntimeAllowanceBytes); }
        }
        catch (OverflowException) { cache = null; allocated = null; subtotal = null; planning = null; reasons.Add(AssessmentReason.ArithmeticOverflow); }
        subtotal ??= inspection.Aggregates.TensorStorageBytes ?? cache;
        reasons.Add(AssessmentReason.IncompleteEstimate); reasons.Add(AssessmentReason.AdvisoryOverhead);
        if (hasHistoricalExecutionEvidence) reasons.Add(AssessmentReason.HistoricalEvidenceOnly);
        if (purpose != RecommendationPurpose.Learning) reasons.Add(AssessmentReason.PurposeUnverified);
        var availableObservation = hardware.Memory.Value?.AvailablePhysicalBytes;
        ulong? available = availableObservation?.Value;
        bool stale = hardware.CompletedUtc > now || now - hardware.CompletedUtc > (policy.MaximumObservationAge ?? TimeSpan.FromMinutes(5)) ||
            inspection.InspectedUtc > now || now - inspection.InspectedUtc > (policy.MaximumObservationAge ?? TimeSpan.FromMinutes(5)) ||
            availableObservation is not null && (availableObservation.Evidence.ObservedUtc > now || now - availableObservation.Evidence.ObservedUtc > (policy.MaximumObservationAge ?? TimeSpan.FromMinutes(5)));
        if(additionalStorageBytes>0 && selectedStorage is not null)
            stale |= selectedStorage.AvailableToCallerBytes.Evidence.ObservedUtc>now ||
                now-selectedStorage.AvailableToCallerBytes.Evidence.ObservedUtc>(policy.MaximumObservationAge??TimeSpan.FromMinutes(5));
        if (stale) reasons.Add(AssessmentReason.StaleObservation);
        if (!available.HasValue) reasons.Add(AssessmentReason.MemoryUnavailable);
        else budget = available.Value > policy.ReservedMemoryBytes ? available.Value - policy.ReservedMemoryBytes : 0;
        bool constrained = planning.HasValue && budget.HasValue && planning.Value > budget.Value;
        if (constrained) reasons.Add(AssessmentReason.InsufficientMemory);
        bool storageConstrained = selectedStorage?.AvailableToCallerBytes.Value is ulong free && additionalStorageBytes > free;
        bool storageUnknown = additionalStorageBytes>0 && selectedStorage?.AvailableToCallerBytes.Value is null;
        if(storageUnknown)reasons.Add(AssessmentReason.StorageUnavailable);
        if (storageConstrained) reasons.Add(AssessmentReason.InsufficientStorage);
        var suitability = compatibility == Compatibility.Incompatible || contextExceeded || invalid ? Suitability.NotRecommended
            : constrained || storageConstrained ? Suitability.ResourceConstrained
            : stale || storageUnknown || !planning.HasValue || !available.HasValue || compatibility == Compatibility.Unknown || purpose != RecommendationPurpose.Learning ? Suitability.Unknown
            : Suitability.LikelySuitable;
        if (suitability == Suitability.LikelySuitable) reasons.Add(AssessmentReason.WithinBudget);
        // Exact environment-object binding is intentional: matching OS/CPU strings cannot identify a host.
        // A caller can explicitly retain the execution Environment in a composite inventory snapshot.
        if (suitability == Suitability.LikelySuitable && currentExecution is { Status: ExecutionStatus.Completed } execution &&
            ReferenceEquals(execution.Environment,hardware.Environment) && selectedRuntime is not null &&
            execution.VerifiedRuntimeArtifact.Value?.Sha256 == selectedRuntime.Executable.Sha256 &&
            execution.VerifiedRuntimeArtifact.Value?.Path == selectedRuntime.Executable.Path &&
            execution.VerifiedModelArtifact.Value?.Sha256 == inspection.Identity.Artifact.Sha256 &&
            execution.VerifiedModelArtifact.Value?.Path == inspection.Identity.Artifact.Path &&
            execution.ObservedContext?.Tokens == configuration.ContextTokens &&
            execution.RequestedConfiguration.Cpu.Threads == configuration.CpuThreads && configuration.CacheBytesPerElement == 2 &&
            execution.CompletedUtc <= now && now-execution.CompletedUtc <= (policy.MaximumObservationAge??TimeSpan.FromMinutes(5)))
        { suitability=Suitability.Validated;reasons.Add(AssessmentReason.ScopedExecutionValidated); }
        return new(compatibility, suitability, configuration.ContextTokens, allocated,
            new((ulong)inspection.Layout.FileBytes, EstimateOrigin.Observed), new(inspection.Aggregates.TensorStorageBytes, EstimateOrigin.Derived),
            new(cache, cache.HasValue ? EstimateOrigin.Derived : EstimateOrigin.Unknown), new(policy.RuntimeAllowanceBytes, EstimateOrigin.PolicyEstimate),
            subtotal, planning, available, budget, reasons.ToImmutable(), hasHistoricalExecutionEvidence, purpose);
    }
}
