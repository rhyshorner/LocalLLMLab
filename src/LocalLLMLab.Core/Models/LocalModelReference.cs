using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Core.Models;

public enum ModelArtifactOwnership { ApplicationManaged, ExternalReference }
public enum LocalReferenceState { Available, Missing, Changed, Unavailable, Unsupported, Removed }

public sealed class LocalModelReference
{
    public LocalModelReference(ModelIdentity identity, long sizeBytes, uint ggufVersion, ModelArtifactOwnership ownership,
        string selectedRoot, DateTimeOffset verifiedUtc, ModelArtifact? catalogueArtifact = null, ModelMetadata<string>? userLabel = null)
    {
        if (sizeBytes < 24 || ggufVersion is not (2 or 3) || !Enum.IsDefined(ownership) || verifiedUtc.Offset != TimeSpan.Zero)
            throw new ArgumentException("Invalid local model reference.");
        Identity = identity ?? throw new ArgumentNullException(nameof(identity));
        if (catalogueArtifact is not null && (catalogueArtifact.DeclaredSizeBytes != sizeBytes || catalogueArtifact.DeclaredDigest.Sha256 != identity.Artifact.Sha256))
            throw new ArgumentException("Local bytes do not match the selected catalogue artifact.");
        ReferenceId = Guid.NewGuid(); SizeBytes = sizeBytes; GgufVersion = ggufVersion; Ownership = ownership;
        SelectedRoot = selectedRoot; VerifiedUtc = verifiedUtc; CatalogueArtifact = catalogueArtifact; UserLabel = userLabel ?? ModelMetadata<string>.Unknown();
    }
    public Guid ReferenceId { get; }
    public ModelIdentity Identity { get; }
    public long SizeBytes { get; }
    public uint GgufVersion { get; }
    public ModelArtifactOwnership Ownership { get; }
    public string SelectedRoot { get; }
    public DateTimeOffset VerifiedUtc { get; }
    public ModelMetadataOrigin IdentityOrigin => ModelMetadataOrigin.ApplicationVerified;
    public ModelArtifact? CatalogueArtifact { get; }
    public ModelMetadata<string> UserLabel { get; }
    public ModelMetadata<string> Architecture => CatalogueArtifact?.Representation.Variant.Architecture ?? ModelMetadata<string>.Unknown();
    public ModelMetadata<ParameterCount> Parameters => CatalogueArtifact?.Representation.Variant.Parameters ?? ModelMetadata<ParameterCount>.Unknown();
    public ModelMetadata<string> Quantisation => CatalogueArtifact?.Representation.Quantisation ?? ModelMetadata<string>.Unknown();
    /// <summary>A snapshot identity only. Existing inference must still verify and read-pin bytes at use.</summary>
    public ModelIdentity ToInferenceIdentity() => Identity;
    public override string ToString() => $"Local model reference {ReferenceId} ({Ownership}, private path).";
}
