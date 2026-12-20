using LocalLLMLab.Core.Models;

namespace LocalLLMLab.Application.Models;

public enum ModelOperation { LoadCatalogue, ImportExternal, ReferenceManaged, InspectReference, RemoveReference, InspectGguf }
public enum ModelFailureCode { InvalidRequest, MalformedCatalogue, UnsupportedSchema, UnsupportedArtifact, UnsupportedPath, MissingFile, AccessDenied, Unavailable, IntegrityMismatch, Cancelled, DeadlineExceeded, ReferenceLimit, MalformedGguf, InspectionLimit }
public sealed class ModelFailure(ModelFailureCode code, ModelOperation operation)
{
    public ModelFailureCode Code { get; } = Enum.IsDefined(code) ? code : throw new ArgumentOutOfRangeException(nameof(code));
    public ModelOperation Operation { get; } = Enum.IsDefined(operation) ? operation : throw new ArgumentOutOfRangeException(nameof(operation));
    public override string ToString() => $"Model operation {Operation}: {Code}.";
}
public sealed class ModelOutcome<T> where T : class
{
    private ModelOutcome(T? value, ModelFailure? failure) { Value = value; Failure = failure; }
    public T? Value { get; }
    public ModelFailure? Failure { get; }
    public bool Succeeded => Failure is null;
    public static ModelOutcome<T> Success(T value) => new(value ?? throw new ArgumentNullException(nameof(value)), null);
    public static ModelOutcome<T> Failed(ModelFailureCode code, ModelOperation operation) => new(null, new(code, operation));
    public override string ToString() => Succeeded ? "Local model operation succeeded (private data)." : Failure!.ToString();
}
public sealed class LocalGgufImportRequest
{
    public LocalGgufImportRequest(string path, string selectedRoot, TimeSpan timeout, ModelArtifact? expectedArtifact = null,
        string? expectedSha256 = null, string? userLabel = null)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 32767 || string.IsNullOrWhiteSpace(selectedRoot) || selectedRoot.Length > 32767)
            throw new ArgumentException("Explicit bounded local paths are required.");
        if (expectedSha256 is not null) expectedSha256 = new ArtifactDigest(expectedSha256).Sha256;
        if (expectedArtifact is not null && expectedSha256 is not null && expectedArtifact.DeclaredDigest.Sha256 != expectedSha256)
            throw new ArgumentException("Conflicting artifact digest expectations.");
        Path = path; SelectedRoot = selectedRoot; Timeout = timeout; ExpectedArtifact = expectedArtifact;
        ExpectedSha256 = expectedSha256 ?? expectedArtifact?.DeclaredDigest.Sha256;
        UserLabel = userLabel is null ? ModelMetadata<string>.Unknown() : new(ModelMetadataRules.Text(userLabel, 256), ModelMetadataOrigin.UserSupplied);
    }
    public string Path { get; }
    public string SelectedRoot { get; }
    public TimeSpan Timeout { get; }
    public ModelArtifact? ExpectedArtifact { get; }
    public string? ExpectedSha256 { get; }
    public ModelMetadata<string> UserLabel { get; }
    public override string ToString() => "Explicit local GGUF import (private paths).";
}
public sealed class LocalReferenceInspection(Guid referenceId, LocalReferenceState state, DateTimeOffset checkedUtc, long? observedSizeBytes = null, ArtifactDigest? observedDigest = null)
{
    public Guid ReferenceId { get; } = referenceId;
    public LocalReferenceState State { get; } = state;
    public DateTimeOffset CheckedUtc { get; } = checkedUtc;
    public long? ObservedSizeBytes { get; } = observedSizeBytes;
    public ArtifactDigest? ObservedDigest { get; } = observedDigest;
}
public sealed class ModelReferenceRemoval(Guid referenceId, bool removed)
{
    public Guid ReferenceId { get; } = referenceId;
    public bool Removed { get; } = removed;
}
public interface IModelCatalogueLoader
{
    Task<ModelOutcome<ModelCatalogue>> LoadAsync(string manifestPath, TimeSpan timeout, CancellationToken cancellationToken = default);
}
public interface ILocalModelReferences
{
    Task<ModelOutcome<LocalModelReference>> ImportAsync(LocalGgufImportRequest request, CancellationToken cancellationToken = default);
    Task<ModelOutcome<LocalModelReference>> ReferenceManagedAsync(ModelArtifact artifact, string artifactRoot, TimeSpan timeout, CancellationToken cancellationToken = default);
    Task<ModelOutcome<LocalReferenceInspection>> InspectAsync(Guid referenceId, TimeSpan timeout, CancellationToken cancellationToken = default);
    ModelReferenceRemoval RemoveReference(Guid referenceId);
}
