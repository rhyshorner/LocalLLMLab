using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Connectivity;

internal sealed class EphemeralCredential : IDisposable
{
    private FileStream? _stream;
    private string _value;
    internal string FilePath { get; }
    internal string Value => _stream is not null ? _value : throw new EndpointSecurityException("credential-closed");
    private EphemeralCredential(string path, string value, FileStream stream) { FilePath = path; _value = value; _stream = stream; }

    internal static EphemeralCredential Create(string directory)
    {
        directory = WindowsProcessLauncher.ValidatePath(directory, true);
        string path = Path.Combine(directory, "session-" + Guid.NewGuid().ToString("N") + ".key");
        FileStream? stream = null;
        bool created = false;
        try
        {
            SecurityIdentifier sid = WindowsIdentity.GetCurrent().User!;
            var security = new FileSecurity(); security.SetAccessRuleProtection(true, false); security.SetOwner(sid);
            security.AddAccessRule(new FileSystemAccessRule(sid, FileSystemRights.FullControl, AccessControlType.Allow));
            stream = new FileInfo(path).Create(FileMode.CreateNew, FileSystemRights.Read | FileSystemRights.Write | FileSystemRights.Delete,
                FileShare.Read, 4096, FileOptions.None, security);
            created = true;
            var actual = new FileInfo(path).GetAccessControl();
            var rules = actual.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
            if (!actual.AreAccessRulesProtected || actual.GetOwner(typeof(SecurityIdentifier))?.Equals(sid) != true || rules.Length != 1 ||
                !rules[0].IdentityReference.Equals(sid) || rules[0].AccessControlType != AccessControlType.Allow ||
                (rules[0].FileSystemRights & FileSystemRights.FullControl) != FileSystemRights.FullControl)
                throw new EndpointSecurityException("credential-permissions");
            string key = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            byte[] bytes = Encoding.ASCII.GetBytes(key + "\n");
            try { stream.Write(bytes); stream.Flush(true); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
            stream.Dispose();
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return new(path, key, stream);
        }
        catch
        {
            try { stream?.Dispose(); }
            finally { if (created) { try { File.Delete(path); } catch { throw new EndpointSecurityException("credential-cleanup"); } } }
            throw new EndpointSecurityException("credential-create");
        }
    }

    public override string ToString() => "Ephemeral local session credential.";
    public void Dispose()
    {
        if (_stream is null) return;
        bool failed = false;
        try { _stream.Dispose(); }
        catch { failed = true; }
        finally { _stream = null; _value = string.Empty; }
        try { File.Delete(FilePath); } catch { failed = true; }
        if (failed) throw new EndpointSecurityException("credential-cleanup");
    }
}
