using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Application.Models;

public enum ProvisioningKind { Runtime, Model }
public enum ProvisioningStage { Checking, Copying, Downloading, Verifying, Extracting, Publishing, Complete }
public enum ProvisioningFailure { InvalidRequest, UnsupportedStorage, Unavailable, InsufficientSpace, AccessDenied, Busy, Conflict,
    IntegrityMismatch, ApprovalRequired, Offline, RedirectBlocked, TransferFailed, UnsafeArchive, LimitExceeded, Cancelled, DeadlineExceeded, CleanupFailed }
public sealed class ProvisioningPackage
{
    internal ProvisioningPackage(ProvisioningKind kind, Uri source, long size, string sha256, string destination, string? extraction)
    { Kind=kind; Source=source; SizeBytes=size; Sha256=sha256; RelativeDestination=destination; ExtractionDestination=extraction; }
    public ProvisioningKind Kind { get; }
    public Uri Source { get; }
    public long SizeBytes { get; }
    public string Sha256 { get; }
    public string RelativeDestination { get; }
    public string? ExtractionDestination { get; }
    public override string ToString() => $"Pinned provisioning package ({Kind}).";
}
public sealed record ProvisioningProgress(ProvisioningStage Stage, long CompletedBytes, long ExpectedBytes);
public sealed record ProvisionedArtifact(ProvisioningKind Kind, LocalArtifactIdentity Identity, bool Reused)
{
    public override string ToString() => $"Verified provisioned artifact ({Kind}, reused={Reused}).";
}
public sealed record ProvisioningResult(ProvisionedArtifact? Artifact, ProvisioningFailure? Failure, bool CleanupSucceeded)
{
    public bool Succeeded => Artifact is not null && Failure is null;
    public bool RetryRequiresExplicitAction => Failure.HasValue;
    public override string ToString() => $"Provisioning: {(Succeeded ? "Complete" : Failure)}, cleanup={CleanupSucceeded}.";
}
public sealed record ArtifactStorageStatus(bool RootAvailable, bool WriteAccessVerified, ulong? AvailableBytes, ProvisioningFailure? Failure);
public interface IArtifactProvisioner
{
    Task<ArtifactStorageStatus> InspectRootAsync(string root, CancellationToken token = default);
    Task<ProvisioningResult> ProvisionAsync(ProvisioningPackage package, string root, TimeSpan timeout,
        ExternalRequestApproval? approval = null, string? explicitlySelectedLocalSource = null,
        IProgress<ProvisioningProgress>? progress = null, CancellationToken token = default);
}
