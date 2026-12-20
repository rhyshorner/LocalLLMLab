using LocalLLMLab.Application.Models;
using LocalLLMLab.Infrastructure.Processes;
using LocalLLMLab.Application.Processes;

namespace LocalLLMLab.Infrastructure.Models;

internal sealed class ModelOperationException(ModelFailureCode code) : Exception("Local model operation failed.")
{
    internal ModelFailureCode Code { get; } = code;
}

internal static class ModelOperationSupport
{
    internal static string LocalPath(string path, bool directory)
    {
        try
        {
            // Validate lexical locality before any filesystem/provider access, including //UNC aliases.
            _ = new LocalLLMLab.Core.Inference.LocalArtifactIdentity(path, new string('0', 64));
            string full = Path.GetFullPath(path);
            if (new DriveInfo(Path.GetPathRoot(full)!).DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram) ||
                full.Split(['\\', '/']).Any(p => p.EndsWith('.') || p.EndsWith(' ')))
                throw new ModelOperationException(ModelFailureCode.UnsupportedPath);
            return WindowsProcessLauncher.ValidatePath(full, directory);
        }
        catch (ArgumentException) { throw new ModelOperationException(ModelFailureCode.UnsupportedPath); }
        catch (ProcessLifecycleException error)
        {
            throw new ModelOperationException(error.Stage == "reparse-path" ? ModelFailureCode.UnsupportedPath
                : error.Stage == "required-path" ? ModelFailureCode.MissingFile : ModelFailureCode.Unavailable);
        }
    }
    internal static ModelFailureCode Classify(Exception error) => error switch
    {
        ModelOperationException model => model.Code,
        UnauthorizedAccessException or System.Security.SecurityException => ModelFailureCode.AccessDenied,
        FileNotFoundException or DirectoryNotFoundException => ModelFailureCode.MissingFile,
        ArgumentException => ModelFailureCode.InvalidRequest,
        _ => ModelFailureCode.Unavailable
    };
}
