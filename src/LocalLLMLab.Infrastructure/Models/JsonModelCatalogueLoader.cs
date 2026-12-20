using System.Text.Json;
using LocalLLMLab.Application.Models;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Core.Models;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Models;

public sealed class JsonModelCatalogueLoader : IModelCatalogueLoader
{
    public const int MaximumDocumentBytes = 256 * 1024;
    public async Task<ModelOutcome<ModelCatalogue>> LoadAsync(string manifestPath, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        bool parsing = false;
        try
        {
            WindowsProcessLauncher.ValidateTimeout(timeout, false);
            deadline.CancelAfter(timeout); deadline.Token.ThrowIfCancellationRequested();
            string path = ModelOperationSupport.LocalPath(manifestPath, false);
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous);
            if (stream.Length is <= 0 or > MaximumDocumentBytes) throw new ModelOperationException(ModelFailureCode.MalformedCatalogue);
            byte[] data = new byte[stream.Length];
            await stream.ReadExactlyAsync(data, deadline.Token).ConfigureAwait(false);
            parsing = true;
            using var document = JsonDocument.Parse(data, new JsonDocumentOptions { MaxDepth = 16 });
            ValidateJson(document.RootElement);
            var catalogue = Parse(document.RootElement);
            deadline.Token.ThrowIfCancellationRequested();
            return ModelOutcome<ModelCatalogue>.Success(catalogue);
        }
        catch (Exception error)
        {
            var code = cancellationToken.IsCancellationRequested ? ModelFailureCode.Cancelled : deadline.IsCancellationRequested ? ModelFailureCode.DeadlineExceeded
                : error is ModelOperationException model ? model.Code : parsing ? ModelFailureCode.MalformedCatalogue : ModelOperationSupport.Classify(error);
            return ModelOutcome<ModelCatalogue>.Failed(code, ModelOperation.LoadCatalogue);
        }
    }
    private static void ValidateJson(JsonElement item)
    {
        if (item.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in item.EnumerateObject())
            { if (property.Name.Length > 128 || !names.Add(property.Name)) throw new ArgumentException("Duplicate or oversized metadata property."); ValidateJson(property.Value); }
        }
        else if (item.ValueKind == JsonValueKind.Array)
        {
            if (item.GetArrayLength() > 128) throw new ArgumentException("Metadata array exceeds the supported bound.");
            foreach (var child in item.EnumerateArray()) ValidateJson(child);
        }
        else if (item.ValueKind == JsonValueKind.String && item.GetString()!.Length > 2048) throw new ArgumentException("Oversized metadata string.");
    }
    private static string Text(JsonElement item, string key, int max = 2048) => ModelMetadataRules.Text(item.GetProperty(key).GetString()!, max);
    private static JsonElement[] Entries(JsonElement root, string key)
    {
        var array = root.GetProperty(key);
        if (array.GetArrayLength() is 0 or > 32) throw new ArgumentException("Invalid catalogue collection bound.");
        return array.EnumerateArray().ToArray();
    }
    private static void Fields(JsonElement item, params string[] permitted)
    {
        if (item.EnumerateObject().Any(p => !permitted.Contains(p.Name, StringComparer.Ordinal))) throw new ArgumentException("Unknown catalogue field.");
    }
    private static ModelMetadata<T> Metadata<T>(JsonElement item, string name, Func<JsonElement, T> parse) where T : class
    {
        if (!item.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null) return ModelMetadata<T>.Unknown();
        Fields(value, "value", "origin", "evidence");
        var origin = Enum.Parse<ModelMetadataOrigin>(Text(value, "origin", 64), ignoreCase: false);
        if (!Enum.IsDefined(origin) || origin == ModelMetadataOrigin.Unknown) throw new ArgumentException("Invalid metadata origin.");
        return new(parse(value.GetProperty("value")), origin, Text(value, "evidence"));
    }
    private static ModelCatalogue Parse(JsonElement manifest)
    {
        var root = manifest.GetProperty("catalogue");
        Fields(root, "schema_version", "id", "families", "variants", "representations", "artifacts");
        int version = root.GetProperty("schema_version").GetInt32();
        if (version != 1) throw new ModelOperationException(ModelFailureCode.UnsupportedSchema);
        var model = manifest.GetProperty("model"); var runtime = manifest.GetProperty("runtime");
        string declaredIdentity = Text(model, "identity");
        string[] identity = declaredIdentity.Split('/');
        if (identity.Length != 2 || identity.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("Invalid publisher identity.");
        string source = Text(model, "source_url");
        string revision = Text(model, "revision", 128);
        foreach (string field in new[] { "source_url", "license_url", "checksum_source" })
        {
            var address = new Uri(Text(model, field), UriKind.Absolute);
            if (address.Scheme != "https" || address.UserInfo.Length != 0 || !address.AbsolutePath.Split('/').Contains(revision))
                throw new ArgumentException("Artifact source metadata is not consistently pinned.");
        }
        var families = Entries(root, "families").Select(item =>
        {
            Fields(item, "id", "name");
            return new ModelFamily(Text(item, "id", 128), new(Text(item, "name", 256), ModelMetadataOrigin.CuratorDeclared, "config/artifacts.json#catalogue"),
                new(identity[0], ModelMetadataOrigin.PublisherDeclared, source));
        }).ToArray();
        var familyMap = families.ToDictionary(f => f.Id, StringComparer.Ordinal);
        var variants = Entries(root, "variants").Select(item =>
        {
            Fields(item, "id", "family_id", "name", "architecture", "parameter_count", "declared_context_tokens", "capabilities");
            return new ModelVariant(Text(item, "id", 128), familyMap[Text(item, "family_id", 128)],
                new(Text(item, "name", 256), ModelMetadataOrigin.CuratorDeclared, "config/artifacts.json#catalogue"),
                Metadata(item, "architecture", v => ModelMetadataRules.Text(v.GetString()!, 128)),
                Metadata(item, "parameter_count", v => new ParameterCount(v.GetUInt64())),
                Metadata(item, "declared_context_tokens", v => new ContextCapacity(v.GetInt32())),
                Metadata<IReadOnlyList<string>>(item, "capabilities", v => Array.AsReadOnly(v.EnumerateArray().Select(c => ModelMetadataRules.Text(c.GetString()!, 128)).ToArray())));
        }).ToArray();
        var variantMap = variants.ToDictionary(v => v.Id, StringComparer.Ordinal);
        var representations = Entries(root, "representations").Select(item =>
        {
            Fields(item, "id", "variant_id", "format");
            string format = Text(item, "format", 32);
            if (format != "GGUF") throw new ArgumentException("Unsupported catalogue representation.");
            return new QuantisedModelRepresentation(Text(item, "id", 128), variantMap[Text(item, "variant_id", 128)],
                new(Text(model, "quantisation", 128), ModelMetadataOrigin.PublisherDeclared, source), new(format, ModelMetadataOrigin.PublisherDeclared, source));
        }).ToArray();
        var representationMap = representations.ToDictionary(r => r.Id, StringComparer.Ordinal);
        string destination = Text(model, "local_destination", 1024), filename = Text(model, "expected_filename", 256);
        if (destination.Replace('\\', '/').Split('/').Last() != filename || !filename.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Artifact filename and destination disagree.");
        var artifacts = Entries(root, "artifacts").Select(item =>
        {
            Fields(item, "id", "representation_id", "manifest_section", "redistribution", "educational_purpose", "limitations", "compatibility_scope", "compatibility_evidence");
            if (Text(item, "manifest_section", 128) != "model") throw new ArgumentException("Unknown manifest artifact source.");
            return new ModelArtifact(Text(item, "id", 128), representationMap[Text(item, "representation_id", 128)], model.GetProperty("expected_size_bytes").GetInt64(),
                new(Text(model, "published_sha256", 64)), new Uri(Text(model, "download_url"), UriKind.Absolute), Text(model, "revision", 128),
                new(Text(model, "license", 256), ModelMetadataOrigin.PublisherDeclared, Text(model, "license_url")),
                Enum.Parse<RedistributionStatus>(Text(item, "redistribution", 64)), destination, Text(item, "educational_purpose"),
                item.GetProperty("limitations").EnumerateArray().Select(v => v.GetString()!),
                new(Text(runtime, "version", 128), Text(runtime, "revision", 128), Text(item, "compatibility_scope"),
                    item.GetProperty("compatibility_evidence").EnumerateArray().Select(v => v.GetString()!)));
        }).ToArray();
        return new(Text(root, "id", 128), version, families, variants, representations, artifacts);
    }
}
