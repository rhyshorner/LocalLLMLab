using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json.Nodes;
using LocalLLMLab.Application.Models;
using LocalLLMLab.Core.Models;
using LocalLLMLab.Infrastructure.Models;

namespace LocalLLMLab.ModelChecks;

internal static class Program
{
    private static int Checks;
    private static string Root = "", Repository = "", Manifest = "";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
    private static void Check(bool condition, string label) { if (!condition) throw new InvalidOperationException(label); Checks++; }
    private static void Rejected(Action action)
    {
        try { action(); }
        catch (ArgumentException error) { Check(!error.ToString().Contains("PRIVATE_PATH"), "safe-domain-rejection"); return; }
        throw new InvalidOperationException("Invalid domain value accepted.");
    }
    private static void Failed<T>(ModelOutcome<T> outcome, ModelFailureCode code) where T : class
    {
        Check(!outcome.Succeeded && outcome.Value is null && outcome.Failure!.Code == code, "failure-classification-" + outcome.Failure?.Code);
        Check(!outcome.ToString().Contains("PRIVATE_PATH"), "private-path-safe-outcome");
    }
    private static byte[] Header(uint version = 3)
    {
        byte[] bytes = new byte[64]; "GGUF"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), version);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), 1);
        return bytes;
    }
    private static string Fixture(string filename, byte[]? bytes = null)
    { string path = Path.Combine(Root, filename); File.WriteAllBytes(path, bytes ?? Header()); return path; }

    private static async Task<ModelCatalogue> Catalogue()
    {
        var loader = new JsonModelCatalogueLoader();
        var loaded = await loader.LoadAsync(Manifest, Timeout);
        Check(loaded.Succeeded, "approved-catalogue-load");
        var catalogue = loaded.Value!;
        Check(catalogue.SchemaVersion == 1 && catalogue.Families.Count == 1 && catalogue.Variants.Count == 1 && catalogue.Representations.Count == 1 && catalogue.Artifacts.Count == 1, "bounded-starter-catalogue");
        var artifact = catalogue.Artifacts[0];
        Check(ReferenceEquals(artifact.Representation.Variant, catalogue.Variants[0]) && ReferenceEquals(catalogue.Variants[0].Family, catalogue.Families[0]), "typed-relationships");
        Check(artifact.DeclaredDigest.Sha256 == "74a4da8c9fdbcd15bd1f6d01d621410d31c6fc00986f5eb687824e7b93d7a9db" && artifact.DeclaredSizeBytes == 491400032, "existing-pinned-artifact");
        Check(artifact.Representation.Quantisation.Value == "Q4_K_M" && artifact.Licence.Value == "Apache-2.0" && artifact.Redistribution == RedistributionStatus.Unknown, "declarations-not-redistribution-permission");
        Check(catalogue.Variants[0].Parameters.Value is null && catalogue.Variants[0].DeclaredContext.Value is null && catalogue.Variants[0].Architecture.Origin == ModelMetadataOrigin.Unknown, "unknown-not-inferred-from-name-or-configured-context");
        Check(!artifact.Compatibility.VerifiesCurrentRuntimeCompatibility && artifact.Compatibility.RuntimeVersion == "b12858", "historical-compatibility-only");
        var changes = new Action<JsonNode>[]
        {
            node => node["catalogue"]!["families"]!.AsArray().Add(node["catalogue"]!["families"]![0]!.DeepClone()),
            node => node["catalogue"]!["variants"]![0]!["family_id"] = "absent",
            node => node["catalogue"]!["representations"]![0]!["variant_id"] = "absent",
            node => node["catalogue"]!["artifacts"]![0]!["representation_id"] = "absent",
            node => node["catalogue"]!["artifacts"]!.AsArray().Add(node["catalogue"]!["artifacts"]![0]!.DeepClone()),
            node => node["catalogue"]!["artifacts"]![0]!["manifest_section"] = "remote",
            node => node["model"]!["expected_size_bytes"] = 0,
            node => node["model"]!["published_sha256"] = "PRIVATE_PATH",
            node => node["model"]!["revision"] = "main",
            node => node["model"]!["source_url"] = "https://example.invalid/unpinned",
            node => node["model"]!["local_destination"] = "../escape.gguf",
            node => node["model"]!["expected_filename"] = "different.gguf",
            node => node["catalogue"]!["variants"]![0]!["architecture"] = JsonNode.Parse("{\"value\":\"qwen2\",\"origin\":\"Unknown\",\"evidence\":\"declared\"}"),
            node => node["catalogue"]!["artifacts"]![0]!["educational_purpose"] = new string('x', 2049),
            node => node["catalogue"]!["extra"] = true
        };
        string original = File.ReadAllText(Manifest);
        foreach (var change in changes)
        {
            var node = JsonNode.Parse(original)!; change(node);
            string path = Fixture("PRIVATE_PATH-catalogue.json", System.Text.Encoding.UTF8.GetBytes(node.ToJsonString()));
            Failed(await loader.LoadAsync(path, Timeout), ModelFailureCode.MalformedCatalogue);
        }
        var schema = JsonNode.Parse(original)!; schema["catalogue"]!["schema_version"] = 2;
        Failed(await loader.LoadAsync(Fixture("unsupported.json", System.Text.Encoding.UTF8.GetBytes(schema.ToJsonString())), Timeout), ModelFailureCode.UnsupportedSchema);
        Failed(await loader.LoadAsync(Fixture("duplicate.json", System.Text.Encoding.UTF8.GetBytes("{\"model\":{},\"model\":{}}")), Timeout), ModelFailureCode.MalformedCatalogue);
        Failed(await loader.LoadAsync(Fixture("large.json", new byte[JsonModelCatalogueLoader.MaximumDocumentBytes + 1]), Timeout), ModelFailureCode.MalformedCatalogue);
        var optional = JsonNode.Parse(original)!; optional["catalogue"]!["variants"]![0]!.AsObject().Remove("parameter_count");
        Check((await loader.LoadAsync(Fixture("optional.json", System.Text.Encoding.UTF8.GetBytes(optional.ToJsonString())), Timeout)).Value!.Variants[0].Parameters.Value is null, "missing-optional-is-unknown");
        Failed(await loader.LoadAsync(Manifest, TimeSpan.Zero), ModelFailureCode.InvalidRequest);
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        Failed(await loader.LoadAsync(Manifest, Timeout, cancellation.Token), ModelFailureCode.Cancelled);
        Rejected(() => new ArtifactDigest("PRIVATE_PATH"));
        Rejected(() => new LocalGgufImportRequest("PRIVATE_PATH", "root", Timeout, artifact, new string('0', 64)));
        Rejected(() => new ModelMetadata<string>("value", ModelMetadataOrigin.Unknown));
        return catalogue;
    }

    private sealed class IncrementalStream(CancellationTokenSource cancel) : Stream
    {
        internal int Reads, BytesRead;
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => 1024 * 1024; public override long Position { get => BytesRead; set => throw new NotSupportedException(); }
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (++Reads == 4) cancel.Cancel();
            await Task.Delay(1, cancellationToken);
            int count = Math.Min(1024, (int)Length - BytesRead); buffer.Span[..count].Fill(65); BytesRead += count; return count;
        }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override void Flush() => throw new NotSupportedException(); public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException(); public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
    private static async Task Imports(ModelArtifact starter)
    {
        var service = new LocalModelReferences();
        string path = Fixture("PRIVATE_PATH-q4_0.gguf");
        byte[] before = File.ReadAllBytes(path);
        var imported = await service.ImportAsync(new(path, Root, Timeout, userLabel: "PRIVATE_PATH label"));
        Check(imported.Succeeded, "external-import");
        var reference = imported.Value!;
        Check(reference.Ownership == ModelArtifactOwnership.ExternalReference && reference.IdentityOrigin == ModelMetadataOrigin.ApplicationVerified && reference.UserLabel.Origin == ModelMetadataOrigin.UserSupplied, "ownership-and-origin");
        Check(reference.Quantisation.Value is null && reference.Architecture.Value is null && reference.Parameters.Value is null, "no-filename-inference");
        Check(reference.ToInferenceIdentity().Artifact.Sha256 == Convert.ToHexString(SHA256.HashData(before)).ToLowerInvariant(), "inference-identity-bridge");
        Check(!reference.ToString().Contains("PRIVATE_PATH") && !reference.UserLabel.ToString().Contains("PRIVATE_PATH"), "safe-reference-formatting");
        Check((await service.InspectAsync(reference.ReferenceId, Timeout)).Value!.State == LocalReferenceState.Available, "reference-available");
        var changed = Header(); changed[^1] = 1; File.WriteAllBytes(path, changed);
        Check((await service.InspectAsync(reference.ReferenceId, Timeout)).Value!.State == LocalReferenceState.Changed, "changed-digest");
        File.WriteAllBytes(path, new byte[64]);
        Check((await service.InspectAsync(reference.ReferenceId, Timeout)).Value!.State == LocalReferenceState.Changed, "changed-signature");
        File.Delete(path);
        Check((await service.InspectAsync(reference.ReferenceId, Timeout)).Value!.State == LocalReferenceState.Missing, "missing-external-model");
        File.WriteAllBytes(path, before);
        Check(service.RemoveReference(reference.ReferenceId).Removed && File.ReadAllBytes(path).SequenceEqual(before), "removal-never-deletes-or-modifies-external-file");
        Check((await service.InspectAsync(reference.ReferenceId, Timeout)).Value!.State == LocalReferenceState.Removed && !service.RemoveReference(reference.ReferenceId).Removed, "forgotten-reference");
        Failed(await service.ImportAsync(new(path, Root, Timeout, expectedSha256: new string('0', 64))), ModelFailureCode.IntegrityMismatch);
        Failed(await service.ImportAsync(new(path, Root, Timeout, expectedArtifact: starter)), ModelFailureCode.IntegrityMismatch);
        foreach (uint version in new uint[] { 2, 3 })
            Check((await service.ImportAsync(new(Fixture("version" + version + ".gguf", Header(version)), Root, Timeout))).Value!.GgufVersion == version, "supported-basic-header-version");
        foreach ((string Name, byte[] Data) invalid in new[] { ("bad.gguf", new byte[64]), ("short.gguf", "GGUF"u8.ToArray()), ("unsupported.gguf", Header(1)), ("weights.bin", Header()), ("model-00001-of-00002.gguf", Header()) })
            Failed(await service.ImportAsync(new(Fixture(invalid.Name, invalid.Data), Root, Timeout)), ModelFailureCode.UnsupportedArtifact);
        foreach (string invalid in new[] { @"\\PRIVATE_PATH\model.gguf", "//PRIVATE_PATH/model.gguf", "relative.gguf", path + ":stream" })
            Failed(await service.ImportAsync(new(invalid, Root, Timeout)), ModelFailureCode.UnsupportedPath);
        Failed(await service.ImportAsync(new(path, Path.Combine(Root, "absent"), Timeout)), ModelFailureCode.MissingFile);
        string otherRoot = Path.Combine(Root, "other"); Directory.CreateDirectory(otherRoot);
        Failed(await service.ImportAsync(new(path, otherRoot, Timeout)), ModelFailureCode.UnsupportedPath);
        using (var cancelled = new CancellationTokenSource())
        {
            cancelled.Cancel();
            Failed(await service.ImportAsync(new(path, Root, Timeout), cancelled.Token), ModelFailureCode.Cancelled);
        }
        Failed(await service.ImportAsync(new(path, Root, TimeSpan.FromDays(30))), ModelFailureCode.InvalidRequest);
        using (var cancelHash = new CancellationTokenSource())
        using (var stream = new IncrementalStream(cancelHash))
        {
            try { await LocalModelReferences.ComputeDigestAsync(stream, cancelHash.Token); throw new InvalidOperationException("incremental-hash-cancellation-ignored"); }
            catch (OperationCanceledException) { Check(stream.Reads == 4 && stream.BytesRead < stream.Length, "incremental-hash-cancelled-before-complete"); }
        }
        string managedRoot = Path.Combine(Root, "managed"); Directory.CreateDirectory(Path.Combine(managedRoot, "models"));
        string managedPath = Path.Combine(managedRoot, "models", "fixture.gguf"); File.WriteAllBytes(managedPath, before);
        var expected = new ModelArtifact("synthetic-managed-gguf", starter.Representation, before.Length, new(reference.Identity.Artifact.Sha256), starter.Source,
            starter.Revision, starter.Licence, RedistributionStatus.Unknown, "models/fixture.gguf", "Synthetic ownership test.", ["No actual model inference."], starter.Compatibility);
        var managed = await service.ReferenceManagedAsync(expected, managedRoot, Timeout);
        Check(managed.Succeeded && managed.Value!.Ownership == ModelArtifactOwnership.ApplicationManaged, "explicit-managed-root-mapping");
        Check(service.RemoveReference(managed.Value!.ReferenceId).Removed && File.Exists(managedPath), "managed-forget-also-does-not-delete");
        Check(File.ReadAllBytes(path).SequenceEqual(before), "source-remains-unchanged");
        var bounded = new LocalModelReferences();
        for (int i = 0; i < LocalModelReferences.MaximumReferences; i++)
            Check((await bounded.ImportAsync(new(path, Root, Timeout))).Succeeded, "bounded-reference-registration");
        Failed(await bounded.ImportAsync(new(path, Root, Timeout)), ModelFailureCode.ReferenceLimit);
    }
    private static async Task Starter(ModelArtifact artifact)
    {
        Check(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator), "ordinary-user-smoke");
        var service = new LocalModelReferences();
        var result = await service.ReferenceManagedAsync(artifact, Repository, TimeSpan.FromSeconds(30));
        Check(result.Succeeded, "existing-starter-smoke-" + result.Failure?.Code);
        var reference = result.Value!;
        Check(reference.SizeBytes == artifact.DeclaredSizeBytes && reference.Identity.Artifact.Sha256 == artifact.DeclaredDigest.Sha256, "starter-at-use-size-and-digest");
        Check(reference.CatalogueArtifact?.Id == artifact.Id && reference.ToInferenceIdentity().Artifact.Sha256 == artifact.DeclaredDigest.Sha256, "starter-catalogue-inference-bridge");
        Check(service.RemoveReference(reference.ReferenceId).Removed && File.Exists(reference.Identity.Artifact.Path), "starter-forget-preserves-file");
        using var exclusive = new FileStream(reference.Identity.Artifact.Path, FileMode.Open, FileAccess.Read, FileShare.None);
        Check(exclusive.Length == artifact.DeclaredSizeBytes, "starter-read-pin-released");
        Console.WriteLine($"OBSERVED starter reference: bytes={reference.SizeBytes}; GGUF version={reference.GgufVersion}; ownership={reference.Ownership}; digest matched published identity; no native load.");
    }
    public static async Task<int> Main(string[] args)
    {
        Repository = Path.GetFullPath(args[0]); Manifest = Path.Combine(Repository, "config/artifacts.json");
        Root = Path.Combine(Repository, "temp", "models-PRIVATE_PATH-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(Root);
        try
        {
            var catalogue = await Catalogue(); await Imports(catalogue.Artifacts[0]);
            if (args.Contains("--starter")) await Starter(catalogue.Artifacts[0]);
            Console.WriteLine($"PASS model catalogue/import assertions: {Checks}.");
            return 0;
        }
        catch (Exception error)
        {
            Console.WriteLine(error is InvalidOperationException ? "FAIL " + error.Message : "FAIL exception type=" + error.GetType().Name);
            return 1;
        }
    }
}
