using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Core.Models;

public enum ModelMetadataOrigin { Unknown, PublisherDeclared, ApplicationVerified, UserSupplied, CuratorDeclared }
public enum RedistributionStatus { Unknown, AllowedWithConditions, Restricted }

public static class ModelMetadataRules
{
    public static string Text(string text, int maximum = 2048)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > maximum || text.Any(char.IsControl))
            throw new ArgumentException("Invalid bounded model metadata.");
        return text;
    }
    public static string Id(string id)
    {
        Text(id, 128);
        if (!char.IsAsciiLetterOrDigit(id[0]) || id.Any(c => !(char.IsAsciiLetterOrDigit(c) || c is '.' or '-')) || id != id.ToLowerInvariant())
            throw new ArgumentException("Invalid stable catalogue identity.");
        return id;
    }
    public static string RelativePath(string path)
    {
        Text(path, 1024);
        if (path.StartsWith('/') || path.StartsWith('\\') || path.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0 ||
            path.Split(['/', '\\']).Any(s => s.Length == 0 || s is "." or ".." || s.EndsWith('.') || s.EndsWith(' ')))
            throw new ArgumentException("A bounded relative artifact path is required.");
        return path;
    }
}

public sealed class ModelMetadata<T> where T : class
{
    public ModelMetadata(T? value, ModelMetadataOrigin origin, string? evidence = null)
    {
        if (!Enum.IsDefined(origin) || (value is null) != (origin == ModelMetadataOrigin.Unknown))
            throw new ArgumentException("Metadata value and origin disagree.");
        Value = value; Origin = origin; Evidence = evidence is null ? null : ModelMetadataRules.Text(evidence);
    }
    public T? Value { get; }
    public ModelMetadataOrigin Origin { get; }
    public string? Evidence { get; }
    public static ModelMetadata<T> Unknown() => new(null, ModelMetadataOrigin.Unknown);
    public override string ToString() => $"Model metadata ({Origin}).";
}

public sealed class ParameterCount(ulong count)
{
    public ulong Count { get; } = count > 0 ? count : throw new ArgumentOutOfRangeException(nameof(count));
}

public sealed class ArtifactDigest
{
    public ArtifactDigest(string sha256)
    {
        if (sha256 is null || sha256.Length != 64 || !sha256.All(char.IsAsciiHexDigit)) throw new ArgumentException("A SHA-256 artifact digest is required.");
        Sha256 = sha256.ToLowerInvariant();
    }
    public string Sha256 { get; }
    public override string ToString() => "SHA-256 artifact digest.";
}

public sealed class ModelFamily(string id, ModelMetadata<string> name, ModelMetadata<string> publisher)
{
    public string Id { get; } = ModelMetadataRules.Id(id);
    public ModelMetadata<string> Name { get; } = name;
    public ModelMetadata<string> Publisher { get; } = publisher;
}

public sealed class ModelVariant
{
    public ModelVariant(string id, ModelFamily family, ModelMetadata<string> name, ModelMetadata<string> architecture,
        ModelMetadata<ParameterCount> parameters, ModelMetadata<ContextCapacity> declaredContext, ModelMetadata<IReadOnlyList<string>> capabilities)
    {
        Id = ModelMetadataRules.Id(id); Family = family ?? throw new ArgumentNullException(nameof(family)); Name = name;
        Architecture = architecture; Parameters = parameters; DeclaredContext = declaredContext;
        if (capabilities.Value is IReadOnlyList<string> values)
        {
            var copy = values.Take(17).ToArray();
            if (copy.Length > 16 || copy.Distinct(StringComparer.Ordinal).Count() != copy.Length) throw new ArgumentException("Invalid capability declarations.");
            foreach (string value in copy) ModelMetadataRules.Text(value, 128);
            capabilities = new(Array.AsReadOnly(copy), capabilities.Origin, capabilities.Evidence);
        }
        Capabilities = capabilities;
    }
    public string Id { get; }
    public ModelFamily Family { get; }
    public ModelMetadata<string> Name { get; }
    public ModelMetadata<string> Architecture { get; }
    public ModelMetadata<ParameterCount> Parameters { get; }
    public ModelMetadata<ContextCapacity> DeclaredContext { get; }
    public ModelMetadata<IReadOnlyList<string>> Capabilities { get; }
}

public sealed class QuantisedModelRepresentation(string id, ModelVariant variant, ModelMetadata<string> quantisation, ModelMetadata<string> fileFormat)
{
    public string Id { get; } = ModelMetadataRules.Id(id);
    public ModelVariant Variant { get; } = variant ?? throw new ArgumentNullException(nameof(variant));
    public ModelMetadata<string> Quantisation { get; } = quantisation;
    public ModelMetadata<string> FileFormat { get; } = fileFormat;
}

public sealed class ModelCompatibilityEvidence
{
    public ModelCompatibilityEvidence(string runtimeVersion, string runtimeRevision, string scope, IEnumerable<string> evidence)
    {
        RuntimeVersion = ModelMetadataRules.Text(runtimeVersion, 128); RuntimeRevision = ModelMetadataRules.Text(runtimeRevision, 128);
        if (runtimeRevision.Length is not (40 or 64) || !runtimeRevision.All(char.IsAsciiHexDigit)) throw new ArgumentException("Pinned runtime revision is required.");
        Scope = ModelMetadataRules.Text(scope);
        var copy = evidence.Take(9).Select(ModelMetadataRules.RelativePath).ToArray();
        if (copy.Length is 0 or > 8 || copy.Distinct(StringComparer.Ordinal).Count() != copy.Length) throw new ArgumentException("Invalid compatibility evidence references.");
        Evidence = Array.AsReadOnly(copy);
    }
    public string RuntimeVersion { get; }
    public string RuntimeRevision { get; }
    public string Scope { get; }
    public IReadOnlyList<string> Evidence { get; }
    /// <summary>The curator links retained application evidence; loading it performs no compatibility test.</summary>
    public ModelMetadataOrigin Origin => ModelMetadataOrigin.CuratorDeclared;
    public bool VerifiesCurrentRuntimeCompatibility => false;
}

public sealed class ModelArtifact
{
    public ModelArtifact(string id, QuantisedModelRepresentation representation, long declaredSizeBytes, ArtifactDigest declaredDigest,
        Uri source, string revision, ModelMetadata<string> licence, RedistributionStatus redistribution, string relativeDestination,
        string educationalPurpose, IEnumerable<string> limitations, ModelCompatibilityEvidence compatibility)
    {
        Id = ModelMetadataRules.Id(id); Representation = representation ?? throw new ArgumentNullException(nameof(representation));
        if (declaredSizeBytes <= 0 || !source.IsAbsoluteUri || source.Scheme != "https" || !string.IsNullOrEmpty(source.UserInfo) || source.AbsoluteUri.Length > 2048 ||
            revision is null || revision.Length is not (40 or 64) || !revision.All(char.IsAsciiHexDigit) || !source.AbsolutePath.Split('/').Contains(revision) || !Enum.IsDefined(redistribution))
            throw new ArgumentException("Invalid pinned artifact metadata.");
        DeclaredSizeBytes = declaredSizeBytes; DeclaredDigest = declaredDigest; Source = source; Revision = revision;
        Licence = licence; Redistribution = redistribution; RelativeDestination = ModelMetadataRules.RelativePath(relativeDestination);
        EducationalPurpose = ModelMetadataRules.Text(educationalPurpose);
        var copy = limitations.Take(9).Select(l => ModelMetadataRules.Text(l)).ToArray();
        if (copy.Length is 0 or > 8) throw new ArgumentException("Invalid artifact limitations.");
        Limitations = Array.AsReadOnly(copy); Compatibility = compatibility;
    }
    public string Id { get; }
    public QuantisedModelRepresentation Representation { get; }
    public long DeclaredSizeBytes { get; }
    public ArtifactDigest DeclaredDigest { get; }
    public ModelMetadataOrigin ArtifactDeclarationOrigin => ModelMetadataOrigin.PublisherDeclared;
    public Uri Source { get; }
    public string Revision { get; }
    public ModelMetadata<string> Licence { get; }
    public RedistributionStatus Redistribution { get; }
    public string RelativeDestination { get; }
    public string EducationalPurpose { get; }
    public IReadOnlyList<string> Limitations { get; }
    public ModelMetadataOrigin EducationalMetadataOrigin => ModelMetadataOrigin.CuratorDeclared;
    public ModelCompatibilityEvidence Compatibility { get; }
}

public sealed class ModelCatalogue
{
    public ModelCatalogue(string id, int schemaVersion, IEnumerable<ModelFamily> families, IEnumerable<ModelVariant> variants,
        IEnumerable<QuantisedModelRepresentation> representations, IEnumerable<ModelArtifact> artifacts)
    {
        Id = ModelMetadataRules.Id(id);
        if (schemaVersion != 1) throw new ArgumentException("Unsupported catalogue schema.");
        Families = Copy(families); Variants = Copy(variants); Representations = Copy(representations); Artifacts = Copy(artifacts);
        var ids = Families.Select(v => v.Id).Concat(Variants.Select(v => v.Id)).Concat(Representations.Select(v => v.Id)).Concat(Artifacts.Select(v => v.Id)).ToArray();
        if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Length || Artifacts.Select(a => a.DeclaredDigest.Sha256).Distinct(StringComparer.Ordinal).Count() != Artifacts.Count ||
            Variants.Any(v => !Families.Contains(v.Family)) || Representations.Any(r => !Variants.Contains(r.Variant)) || Artifacts.Any(a => !Representations.Contains(a.Representation)) ||
            Families.Any(f => !Variants.Any(v => ReferenceEquals(v.Family, f))) || Variants.Any(v => !Representations.Any(r => ReferenceEquals(r.Variant, v))) ||
            Representations.Any(r => !Artifacts.Any(a => ReferenceEquals(a.Representation, r)))) throw new ArgumentException("Catalogue identities or references are inconsistent.");
    }
    private static IReadOnlyList<T> Copy<T>(IEnumerable<T> values) where T : class
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = values.Take(33).ToArray();
        if (copy.Length is 0 or > 32 || copy.Any(v => v is null)) throw new ArgumentException("Invalid bounded catalogue collection.");
        return Array.AsReadOnly(copy);
    }
    public int SchemaVersion => 1;
    public string Id { get; }
    public IReadOnlyList<ModelFamily> Families { get; }
    public IReadOnlyList<ModelVariant> Variants { get; }
    public IReadOnlyList<QuantisedModelRepresentation> Representations { get; }
    public IReadOnlyList<ModelArtifact> Artifacts { get; }
}
