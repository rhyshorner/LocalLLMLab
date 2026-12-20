using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using LocalLLMLab.Application.Models;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Core.Models;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Models;

/// <summary>In-memory references only. No method moves, copies, renames or deletes a model file.</summary>
public sealed class LocalModelReferences : ILocalModelReferences
{
    public const int MaximumReferences = 256;
    private readonly object _gate = new();
    private readonly Dictionary<Guid, LocalModelReference> _references = new();

    public Task<ModelOutcome<LocalModelReference>> ImportAsync(LocalGgufImportRequest request, CancellationToken cancellationToken = default) =>
        ImportCoreAsync(request, ModelArtifactOwnership.ExternalReference, ModelOperation.ImportExternal, cancellationToken);

    public async Task<ModelOutcome<LocalModelReference>> ReferenceManagedAsync(ModelArtifact artifact, string artifactRoot, TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            ArgumentNullException.ThrowIfNull(artifact);
            WindowsProcessLauncher.ValidateTimeout(timeout, false);
            // The existing manifest's relative destination is the sole managed path mapping.
            string root = ModelOperationSupport.LocalPath(artifactRoot, true);
            if (root.TrimEnd('\\', '/').Length == 2) throw new ModelOperationException(ModelFailureCode.UnsupportedPath);
            string path = Path.GetFullPath(Path.Combine(root, artifact.RelativeDestination.Replace('/', Path.DirectorySeparatorChar)));
            return await ImportCoreAsync(new(path, root, timeout, artifact), ModelArtifactOwnership.ApplicationManaged, ModelOperation.ReferenceManaged, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            return ModelOutcome<LocalModelReference>.Failed(cancellationToken.IsCancellationRequested ? ModelFailureCode.Cancelled : ModelOperationSupport.Classify(error), ModelOperation.ReferenceManaged);
        }
    }

    private async Task<ModelOutcome<LocalModelReference>> ImportCoreAsync(LocalGgufImportRequest request, ModelArtifactOwnership ownership,
        ModelOperation operation, CancellationToken caller)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(caller);
        try
        {
            ArgumentNullException.ThrowIfNull(request);
            WindowsProcessLauncher.ValidateTimeout(request.Timeout, false);
            deadline.CancelAfter(request.Timeout); deadline.Token.ThrowIfCancellationRequested();
            lock (_gate) if (_references.Count >= MaximumReferences) throw new ModelOperationException(ModelFailureCode.ReferenceLimit);
            string root = ModelOperationSupport.LocalPath(request.SelectedRoot, true);
            string path = ModelOperationSupport.LocalPath(request.Path, false);
            if (!path.StartsWith(root.TrimEnd('\\', '/') + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new ModelOperationException(ModelFailureCode.UnsupportedPath);
            var bytes = await ReadAsync(path, request.ExpectedArtifact?.DeclaredSizeBytes, deadline.Token).ConfigureAwait(false);
            if (request.ExpectedSha256 is string expected && bytes.Digest.Sha256 != expected)
                throw new ModelOperationException(ModelFailureCode.IntegrityMismatch);
            var reference = new LocalModelReference(new(new(path, bytes.Digest.Sha256)), bytes.Size, bytes.Version, ownership, root,
                DateTimeOffset.UtcNow, request.ExpectedArtifact, request.UserLabel);
            deadline.Token.ThrowIfCancellationRequested();
            lock (_gate)
            {
                if (_references.Count >= MaximumReferences) throw new ModelOperationException(ModelFailureCode.ReferenceLimit);
                _references.Add(reference.ReferenceId, reference);
            }
            return ModelOutcome<LocalModelReference>.Success(reference);
        }
        catch (Exception error)
        {
            var code = caller.IsCancellationRequested ? ModelFailureCode.Cancelled : deadline.IsCancellationRequested ? ModelFailureCode.DeadlineExceeded : ModelOperationSupport.Classify(error);
            return ModelOutcome<LocalModelReference>.Failed(code, operation);
        }
    }

    private static async Task<(long Size, uint Version, ArtifactDigest Digest)> ReadAsync(string path, long? expectedSize, CancellationToken token)
    {
        if (!Path.GetExtension(path).Equals(".gguf", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(Path.GetFileName(path), @"-\d{5}-of-\d{5}\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
            throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
        long length = stream.Length;
        if (length < 24) throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
        if (expectedSize is long expected && length != expected) throw new ModelOperationException(ModelFailureCode.IntegrityMismatch);
        byte[] header = new byte[8];
        await stream.ReadExactlyAsync(header, token).ConfigureAwait(false);
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4));
        if (!header.AsSpan(0, 4).SequenceEqual("GGUF"u8) || version is not (2 or 3)) throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
        stream.Position = 0;
        // Existing BCL incremental hash mechanism and read/write-delete-denying sharing; no full-file byte buffer.
        var digest = await ComputeDigestAsync(stream, token).ConfigureAwait(false);
        if (stream.Position != length || stream.Length != length) throw new ModelOperationException(ModelFailureCode.IntegrityMismatch);
        return (length, version, digest);
    }
    internal static async Task<ArtifactDigest> ComputeDigestAsync(Stream stream, CancellationToken cancellationToken) =>
        new(Convert.ToHexString(await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false)));

    public async Task<ModelOutcome<LocalReferenceInspection>> InspectAsync(Guid referenceId, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            WindowsProcessLauncher.ValidateTimeout(timeout, false);
            deadline.CancelAfter(timeout); deadline.Token.ThrowIfCancellationRequested();
            LocalModelReference? reference;
            lock (_gate) _references.TryGetValue(referenceId, out reference);
            if (reference is null) return ModelOutcome<LocalReferenceInspection>.Success(new(referenceId, LocalReferenceState.Removed, DateTimeOffset.UtcNow));
            string path = ModelOperationSupport.LocalPath(reference.Identity.Artifact.Path, false);
            var bytes = await ReadAsync(path, null, deadline.Token).ConfigureAwait(false);
            bool same = bytes.Size == reference.SizeBytes && bytes.Digest.Sha256 == reference.Identity.Artifact.Sha256;
            return ModelOutcome<LocalReferenceInspection>.Success(new(referenceId, same ? LocalReferenceState.Available : LocalReferenceState.Changed,
                DateTimeOffset.UtcNow, bytes.Size, bytes.Digest));
        }
        catch (Exception error)
        {
            var code = cancellationToken.IsCancellationRequested ? ModelFailureCode.Cancelled : deadline.IsCancellationRequested ? ModelFailureCode.DeadlineExceeded : ModelOperationSupport.Classify(error);
            if (code is ModelFailureCode.Cancelled or ModelFailureCode.DeadlineExceeded or ModelFailureCode.InvalidRequest)
                return ModelOutcome<LocalReferenceInspection>.Failed(code, ModelOperation.InspectReference);
            var state = code == ModelFailureCode.MissingFile ? LocalReferenceState.Missing
                : code is ModelFailureCode.UnsupportedArtifact or ModelFailureCode.IntegrityMismatch ? LocalReferenceState.Changed
                : code == ModelFailureCode.UnsupportedPath ? LocalReferenceState.Unsupported : LocalReferenceState.Unavailable;
            return ModelOutcome<LocalReferenceInspection>.Success(new(referenceId, state, DateTimeOffset.UtcNow));
        }
    }

    public ModelReferenceRemoval RemoveReference(Guid referenceId)
    {
        lock (_gate) return new(referenceId, _references.Remove(referenceId));
    }
}
