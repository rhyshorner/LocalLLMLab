using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Models;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Connectivity;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Models;

public static class ProvisioningManifest
{
    public static async Task<IReadOnlyList<ProvisioningPackage>> LoadAsync(string manifestPath, CancellationToken token = default)
    {
        // The same authoritative manifest and catalogue validation; no remote metadata resolution.
        var catalogue = await new JsonModelCatalogueLoader().LoadAsync(manifestPath, TimeSpan.FromSeconds(5), token);
        if (!catalogue.Succeeded) throw new InvalidDataException("Pinned provisioning manifest unavailable.");
        try
        {
            string path = ModelOperationSupport.LocalPath(manifestPath, false);
            await using var input = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(input.Length>256*1024) throw new InvalidDataException();
            using var json = await JsonDocument.ParseAsync(input, new() { MaxDepth=16 }, token);
            var runtime=json.RootElement.GetProperty("runtime"); var model=json.RootElement.GetProperty("model");
            if(runtime.GetProperty("revision").GetString()!="bf062c60187c94a50aa292ed79fda3e1f0e03ab1" ||
                runtime.GetProperty("version").GetString()!="b12858" || runtime.GetProperty("published_sha256").GetString()!=
                "6be1a0b1e55219299935126468fe50f5b9b74656bbb940492627574dc1c77f31") throw new InvalidDataException();
            ProvisioningPackage Read(JsonElement e, ProvisioningKind kind)
            {
                var source=new Uri(e.GetProperty("download_url").GetString()!);
                long size=e.GetProperty("expected_size_bytes").GetInt64();
                var digest=new LocalLLMLab.Core.Models.ArtifactDigest(e.GetProperty("published_sha256").GetString()!);
                string destination=e.GetProperty("local_destination").GetString()!;
                string? extraction=kind==ProvisioningKind.Runtime?e.GetProperty("extract_destination").GetString():null;
                ArtifactProvisioner.ValidateRelative(destination); if(extraction is not null) ArtifactProvisioner.ValidateRelative(extraction);
                if(size<=0 || size>GgufInspector.MaximumArtifactBytes || source.Scheme!="https" || source.UserInfo.Length!=0 || source.Fragment.Length!=0 ||
                    (kind==ProvisioningKind.Runtime && (source.AbsoluteUri!="https://github.com/ggml-org/llama.cpp/releases/download/b12858/llama-b12858-bin-win-cpu-x64.zip" || size!=25421298))) throw new InvalidDataException();
                return new(kind,source,size,digest.Sha256,destination,extraction);
            }
            var runtimePackage=Read(runtime,ProvisioningKind.Runtime);var modelPackage=Read(model,ProvisioningKind.Model);
            var selected=catalogue.Value!.Artifacts[0];
            if(modelPackage.Sha256!=selected.DeclaredDigest.Sha256 || modelPackage.SizeBytes!=selected.DeclaredSizeBytes ||
                modelPackage.Source!=selected.Source || modelPackage.RelativeDestination!=selected.RelativeDestination ||
                !runtimePackage.RelativeDestination.StartsWith("downloads/",StringComparison.Ordinal) ||
                !runtimePackage.ExtractionDestination!.StartsWith("runtimes/",StringComparison.Ordinal) ||
                !modelPackage.RelativeDestination.StartsWith("models/",StringComparison.Ordinal))throw new InvalidDataException();
            return Array.AsReadOnly(new[]{runtimePackage,modelPackage});
        }
        catch(OperationCanceledException) { throw; }
        catch { throw new InvalidDataException("Pinned provisioning manifest invalid."); }
    }
}

internal sealed class ProvisioningFault(ProvisioningFailure code) : Exception("Artifact provisioning failed.")
{ internal ProvisioningFailure Code { get; }=code; }

/// <summary>Explicit root, explicit acquisition or local-copy authority. Never overwrites or deletes installed artifacts.</summary>
public sealed class ArtifactProvisioner(ApprovedExternalTransfer transfer) : IArtifactProvisioner
{
    internal const int MaximumArchiveEntries=512;
    internal const long MaximumExtractedBytes=512L*1024*1024;
    internal static void ValidateRelative(string path)
    {
        if(string.IsNullOrWhiteSpace(path) || path.Length>1024 || path.Contains('\\') || path.StartsWith('/') ||
            path.Split('/').Any(p=>p.Length==0 || p is "." or ".." || p.EndsWith('.') || p.EndsWith(' ') ||
                p.Any(c=>c<32 || "<>:\"|?*".Contains(c)) ||
                new[]{"CON","PRN","AUX","NUL","COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9","LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"}.Contains(p.Split('.')[0],StringComparer.OrdinalIgnoreCase)))
            throw new ProvisioningFault(ProvisioningFailure.UnsafeArchive);
    }
    private static string Root(string root)
    {
        string full=ModelOperationSupport.LocalPath(root,true);
        if(full.TrimEnd('\\').Length<=3) throw new ProvisioningFault(ProvisioningFailure.UnsupportedStorage);
        var drive=new DriveInfo(Path.GetPathRoot(full)!);
        if(drive.DriveFormat is not ("NTFS" or "ReFS" or "exFAT")) throw new ProvisioningFault(ProvisioningFailure.UnsupportedStorage);
        return full;
    }
    private static string Child(string root,string relative)
    {
        ValidateRelative(relative);
        string full=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        if(!full.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)) throw new ProvisioningFault(ProvisioningFailure.UnsupportedStorage);
        // Validate every existing component; missing descendants are created only under validated parents.
        string current=root;
        foreach(string part in relative.Split('/'))
        {
            current=Path.Combine(current,part);
            if(File.Exists(current)||Directory.Exists(current)) ModelOperationSupport.LocalPath(current,Directory.Exists(current));
        }
        return full;
    }
    private static void EnsureDirectory(string root,string relative)
    {
        string current="";
        foreach(var part in relative.Split('/'))
        { current=current.Length==0?part:current+"/"+part; string p=Child(root,current);Directory.CreateDirectory(p);ModelOperationSupport.LocalPath(p,true); }
    }
    public Task<ArtifactStorageStatus> InspectRootAsync(string root,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        try { string path=Root(root);return Task.FromResult(new ArtifactStorageStatus(true,false,(ulong)new DriveInfo(Path.GetPathRoot(path)!).AvailableFreeSpace,null)); }
        catch(Exception e) { return Task.FromResult(new ArtifactStorageStatus(false,false,null,Classify(e))); }
    }
    private static ProvisioningFailure Classify(Exception e) => e switch
    {
        ProvisioningFault f=>f.Code,
        UnauthorizedAccessException=>ProvisioningFailure.AccessDenied,
        ModelOperationException m when m.Code==ModelFailureCode.UnsupportedPath=>ProvisioningFailure.UnsupportedStorage,
        ConnectivityException c=>c.Stage switch { "offline" or "offline-or-revoked"=>ProvisioningFailure.Offline,
            "approval-required"=>ProvisioningFailure.ApprovalRequired,"redirect-blocked"=>ProvisioningFailure.RedirectBlocked,
            "transfer-timeout"=>ProvisioningFailure.DeadlineExceeded,_=>ProvisioningFailure.TransferFailed },
        ArgumentException=>ProvisioningFailure.InvalidRequest,
        IOException io when (io.HResult&0xffff) is 80 or 183=>ProvisioningFailure.Conflict,
        IOException io when (io.HResult&0xffff)==112=>ProvisioningFailure.InsufficientSpace,
        _=>ProvisioningFailure.Unavailable
    };
    private static async Task<string> Digest(Stream stream,CancellationToken token) =>
        Convert.ToHexString(await SHA256.HashDataAsync(stream,token)).ToLowerInvariant();
    private static async Task Verify(FileStream file,ProvisioningPackage package,CancellationToken token)
    {
        if(file.Length!=package.SizeBytes || await Digest(file,token)!=package.Sha256) throw new ProvisioningFault(ProvisioningFailure.IntegrityMismatch);
        file.Position=0;
    }
    private static FileStream Read(string path)=>new(path,FileMode.Open,FileAccess.Read,FileShare.Read,65536,FileOptions.Asynchronous);
    private static void Notify(IProgress<ProvisioningProgress>? progress,ProvisioningStage stage,long bytes,long total)
    { try { progress?.Report(new(stage,bytes,total)); } catch { /* UI observers cannot grant publication authority. */ } }

    public async Task<ProvisioningResult> ProvisionAsync(ProvisioningPackage package,string root,TimeSpan timeout,
        ExternalRequestApproval? approval=null,string? explicitlySelectedLocalSource=null,IProgress<ProvisioningProgress>? progress=null,CancellationToken token=default)
    {
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);
        string? staging=null; string? validatedRoot=null; FileStream? ownership=null; bool cleanup=true;
        ProvisionedArtifact? result=null; ProvisioningFailure? failure=null;
        try
        {
            ArgumentNullException.ThrowIfNull(package); WindowsProcessLauncher.ValidateTimeout(timeout,false);
            deadline.CancelAfter(timeout);var ct=deadline.Token;ct.ThrowIfCancellationRequested();
            validatedRoot=Root(root);string target=Child(validatedRoot,package.RelativeDestination);
            Notify(progress,ProvisioningStage.Checking,0,package.SizeBytes);
            // One cooperating writer per root across instances/processes, persistent empty lock file.
            string lockPath=Child(validatedRoot,".provisioning.lock");
            try { ownership=new(lockPath,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None); }
            catch(IOException) { throw new ProvisioningFault(ProvisioningFailure.Busy); }
            bool reused=File.Exists(target);
            if(!reused)
            {
                if(approval is null && explicitlySelectedLocalSource is null) throw new ProvisioningFault(ProvisioningFailure.ApprovalRequired);
                if(explicitlySelectedLocalSource is null && (approval!.Purpose!=ExternalRequestPurpose.ArtifactAcquisition || approval.Destination!=package.Source))
                    throw new ProvisioningFault(ProvisioningFailure.ApprovalRequired);
                long required=checked(package.SizeBytes+(package.Kind==ProvisioningKind.Runtime?MaximumExtractedBytes:0));
                if(new DriveInfo(Path.GetPathRoot(validatedRoot)!).AvailableFreeSpace<required) throw new ProvisioningFault(ProvisioningFailure.InsufficientSpace);
                EnsureDirectory(validatedRoot,"temp/provisioning");
                staging=Child(validatedRoot,"temp/provisioning/"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging);
                string staged=Child(staging,"artifact.partial");
                await using(var output=new FileStream(staged,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,FileOptions.Asynchronous))
                {
                    var stage=explicitlySelectedLocalSource is null?ProvisioningStage.Downloading:ProvisioningStage.Copying;
                    Notify(progress,stage,0,package.SizeBytes);
                    if(explicitlySelectedLocalSource is string source)
                    {
                        await using var input=Read(ModelOperationSupport.LocalPath(source,false));
                        if(input.Length!=package.SizeBytes) throw new ProvisioningFault(ProvisioningFailure.IntegrityMismatch);
                        byte[] buffer=new byte[65536];long total=0;int read;
                        while((read=await input.ReadAsync(buffer,ct))>0)
                        { total=checked(total+read);if(total>package.SizeBytes)throw new ProvisioningFault(ProvisioningFailure.IntegrityMismatch);await output.WriteAsync(buffer.AsMemory(0,read),ct);Notify(progress,stage,total,package.SizeBytes); }
                    }
                    else
                    {
                        using var observed=new ProgressStream(output,n=>Notify(progress,stage,n,package.SizeBytes));
                        await transfer.CopyAsync(approval!,observed,package.SizeBytes,timeout,ct);
                    }
                    await output.FlushAsync(ct);output.Flush(true);
                }
                Notify(progress,ProvisioningStage.Verifying,package.SizeBytes,package.SizeBytes);
                await using(var verification=Read(staged)) await Verify(verification,package,ct);
                ct.ThrowIfCancellationRequested();
                string parent=package.RelativeDestination[..package.RelativeDestination.LastIndexOf('/')];EnsureDirectory(validatedRoot,parent);
                Child(validatedRoot,package.RelativeDestination);
                Notify(progress,ProvisioningStage.Publishing,package.SizeBytes,package.SizeBytes);
                File.Move(staged,target,false); // same-root, no replacement
            }
            await using var pinned=Read(Child(validatedRoot,package.RelativeDestination));await Verify(pinned,package,ct);
            if(package.Kind==ProvisioningKind.Model)
                result=new(package.Kind,new(target,package.Sha256),reused);
            else
            {
                // Compare installed members to the verified pinned archive, including native dependencies.
                using var zip=new ZipArchive(pinned,ZipArchiveMode.Read,leaveOpen:true);
                var entries=ValidateArchive(zip);
                string destination=Child(validatedRoot,package.ExtractionDestination!);
                if(Directory.Exists(destination)) await VerifyInstalled(entries,destination,ct);
                else
                {
                    if(new DriveInfo(Path.GetPathRoot(validatedRoot)!).AvailableFreeSpace<MaximumExtractedBytes)
                        throw new ProvisioningFault(ProvisioningFailure.InsufficientSpace);
                    if(staging is null)
                    { EnsureDirectory(validatedRoot,"temp/provisioning");staging=Child(validatedRoot,"temp/provisioning/"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(staging); }
                    string extracted=Child(staging,"extracted");Directory.CreateDirectory(extracted);
                    Notify(progress,ProvisioningStage.Extracting,0,entries.Sum(e=>e.Length));
                    foreach(var entry in entries)
                    {
                        ct.ThrowIfCancellationRequested();string name=entry.FullName.TrimEnd('/');string path=Child(extracted,name);
                        if(entry.FullName.EndsWith('/')) { EnsureDirectory(extracted,name);continue; }
                        int slash=name.LastIndexOf('/');if(slash>=0)EnsureDirectory(extracted,name[..slash]);
                        await using var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                        using var input=entry.Open();await CopyEntry(input,output,entry.Length,ct);
                        output.Flush(true);
                    }
                    await VerifyInstalled(entries,extracted,ct);ct.ThrowIfCancellationRequested();
                    // Retain compatibility with the existing explicitly invoked PowerShell installer.
                    await File.WriteAllTextAsync(Child(extracted,".archive-sha256"),package.Sha256,System.Text.Encoding.ASCII,ct);
                    string parent=package.ExtractionDestination![..package.ExtractionDestination!.LastIndexOf('/')];EnsureDirectory(validatedRoot,parent);
                    Child(validatedRoot,package.ExtractionDestination);Directory.Move(extracted,destination);
                }
                string server=Child(destination,"llama-server.exe");await using var executable=Read(server);
                result=new(package.Kind,new(server,await Digest(executable,ct)),reused);
            }
            Notify(progress,ProvisioningStage.Complete,package.SizeBytes,package.SizeBytes);
        }
        catch(Exception e)
        { failure=token.IsCancellationRequested?ProvisioningFailure.Cancelled:deadline.IsCancellationRequested?ProvisioningFailure.DeadlineExceeded:Classify(e); }
        finally
        {
            if(staging is not null)
            {
                try
                {
                    // Only this operation's exact GUID directory is eligible. Revalidate all descendants before recursive removal.
                    ModelOperationSupport.LocalPath(staging,true);
                    _=TreeFiles(staging).ToArray();
                    Directory.Delete(staging,true);
                }
                catch { cleanup=false; }
            }
            ownership?.Dispose();
        }
        if(!cleanup) return new(null,failure??ProvisioningFailure.CleanupFailed,false);
        return new(result,failure,true);
    }
    internal static ZipArchiveEntry[] ValidateArchive(ZipArchive archive)
    {
        if(archive.Entries.Count>MaximumArchiveEntries) throw new ProvisioningFault(ProvisioningFailure.LimitExceeded);
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
        foreach(var e in archive.Entries)
        {
            string name=e.FullName.TrimEnd('/');ValidateRelative(name);
            int unix=(e.ExternalAttributes>>16)&0xF000;
            if(unix is not (0 or 0x8000 or 0x4000) || (e.ExternalAttributes&0x400)!=0 || !names.Add(name)) throw new ProvisioningFault(ProvisioningFailure.UnsafeArchive);
            total=checked(total+e.Length);if(total>MaximumExtractedBytes || e.Length>128L*1024*1024)throw new ProvisioningFault(ProvisioningFailure.LimitExceeded);
            if(e.FullName.EndsWith('/') && e.Length!=0)throw new ProvisioningFault(ProvisioningFailure.UnsafeArchive);
        }
        foreach(var e in archive.Entries.Where(e=>!e.FullName.EndsWith('/')))
            if(names.Any(n=>n.StartsWith(e.FullName+"/",StringComparison.OrdinalIgnoreCase)))throw new ProvisioningFault(ProvisioningFailure.UnsafeArchive);
        if(!names.Contains("llama-cli.exe") || !names.Contains("llama-server.exe"))throw new ProvisioningFault(ProvisioningFailure.UnsafeArchive);
        return archive.Entries.ToArray();
    }
    private static async Task CopyEntry(Stream input,Stream output,long expected,CancellationToken ct)
    {
        byte[] buffer=new byte[65536];long total=0;int n;
        while((n=await input.ReadAsync(buffer,ct))>0)
        { total=checked(total+n);if(total>expected)throw new ProvisioningFault(ProvisioningFailure.LimitExceeded);await output.WriteAsync(buffer.AsMemory(0,n),ct); }
        if(total!=expected)throw new ProvisioningFault(ProvisioningFailure.IntegrityMismatch);
    }
    private static async Task VerifyInstalled(ZipArchiveEntry[] entries,string destination,CancellationToken ct)
    {
        var expected=new HashSet<string>(entries.Where(e=>!e.FullName.EndsWith('/')).Select(e=>e.FullName),StringComparer.OrdinalIgnoreCase);
        foreach(var file in TreeFiles(destination,ct))
        {
            string relative=Path.GetRelativePath(destination,file).Replace('\\','/');
            if(relative==".archive-sha256")continue; // legacy PowerShell marker is not identity evidence
            if(!expected.Contains(relative))throw new ProvisioningFault(ProvisioningFailure.Conflict);
        }
        foreach(var entry in entries.Where(e=>!e.FullName.EndsWith('/')))
        {
            ct.ThrowIfCancellationRequested();string path=Child(destination,entry.FullName);
            if(!File.Exists(path))throw new ProvisioningFault(ProvisioningFailure.Conflict);
            await using var installed=Read(path);using var original=entry.Open();
            if(installed.Length!=entry.Length || await Digest(installed,ct)!=await Digest(original,ct))throw new ProvisioningFault(ProvisioningFailure.IntegrityMismatch);
        }
    }
    private static IReadOnlyList<string> TreeFiles(string directory,CancellationToken ct=default)
    {
        var files=new List<string>();int count=0;
        void Walk(string current,int depth)
        {
            if(depth>32)throw new ProvisioningFault(ProvisioningFailure.LimitExceeded);
            ModelOperationSupport.LocalPath(current,true);
            foreach(string path in Directory.EnumerateFileSystemEntries(current))
            {
                ct.ThrowIfCancellationRequested();
                if(++count>1024)throw new ProvisioningFault(ProvisioningFailure.LimitExceeded);
                bool isDirectory=Directory.Exists(path);ModelOperationSupport.LocalPath(path,isDirectory);
                if(isDirectory)Walk(path,depth+1);else files.Add(path);
            }
        }
        Walk(directory,0);return files;
    }
    private sealed class ProgressStream(Stream output,Action<long> report) : Stream
    {
        private long _total;
        public override bool CanRead=>false;public override bool CanSeek=>false;public override bool CanWrite=>true;
        public override long Length=>_total;public override long Position { get=>_total;set=>throw new NotSupportedException(); }
        public override async ValueTask WriteAsync(ReadOnlyMemory<byte> buffer,CancellationToken ct=default)
        {await output.WriteAsync(buffer,ct);_total=checked(_total+buffer.Length);report(_total);}
        public override void Flush()=>output.Flush(); public override int Read(byte[] b,int o,int c)=>throw new NotSupportedException();
        public override long Seek(long o,SeekOrigin s)=>throw new NotSupportedException();public override void SetLength(long n)=>throw new NotSupportedException();
        public override void Write(byte[] b,int o,int c)=>throw new NotSupportedException();
    }
}
