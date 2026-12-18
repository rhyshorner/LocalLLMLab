using System.Security.Cryptography;
using System.Text.RegularExpressions;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Inference;

internal sealed class AdapterFault(InferenceFailureCode code) : Exception("Managed inference operation failed.")
{
    internal InferenceFailureCode Code { get; } = code;
}

internal static class VerifiedArtifact
{
    internal static string LocalPath(string path, bool directory)
    {
        try
        {
            string full = WindowsProcessLauncher.ValidatePath(path, directory);
            if (new DriveInfo(Path.GetPathRoot(full)!).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram))
                throw new AdapterFault(InferenceFailureCode.ArtifactUnavailable);
            // Win32 normalisation aliases must not select different bytes at native open time.
            if (full.Split(['\\', '/']).Any(part => part.EndsWith(' ') || part.EndsWith('.')))
                throw new AdapterFault(InferenceFailureCode.ArtifactUnavailable);
            return full;
        }
        catch (AdapterFault) { throw; }
        catch { throw new AdapterFault(InferenceFailureCode.ArtifactUnavailable); }
    }

    internal static async Task<FileStream> OpenAsync(LocalArtifactIdentity identity, bool model, CancellationToken token)
    {
        string path = LocalPath(identity.Path, false);
        if (model ? !Path.GetExtension(path).Equals(".gguf", StringComparison.OrdinalIgnoreCase) ||
            Regex.IsMatch(Path.GetFileName(path), @"-\d{5}-of-\d{5}\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            : !Path.GetFileName(path).Equals("llama-server.exe", StringComparison.OrdinalIgnoreCase))
            throw new AdapterFault(InferenceFailureCode.ArtifactUnavailable);
        FileStream? stream = null;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous | FileOptions.SequentialScan);
            var hash = await SHA256.HashDataAsync(stream, token).ConfigureAwait(false);
            if (!Convert.ToHexString(hash).Equals(identity.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new AdapterFault(InferenceFailureCode.ArtifactIntegrity);
            if (model)
            {
                stream.Position = 0;
                byte[] header = new byte[4];
                await stream.ReadExactlyAsync(header, token).ConfigureAwait(false);
                if (!header.AsSpan().SequenceEqual("GGUF"u8)) throw new AdapterFault(InferenceFailureCode.ArtifactIntegrity);
            }
            return stream;
        }
        catch (Exception error)
        {
            stream?.Dispose();
            if (error is AdapterFault or OperationCanceledException) throw;
            throw new AdapterFault(InferenceFailureCode.ArtifactUnavailable);
        }
    }
}
