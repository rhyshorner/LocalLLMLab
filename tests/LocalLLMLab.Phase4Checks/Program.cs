using System.Collections.Immutable;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Hardware;
using LocalLLMLab.Application.Inference;
using LocalLLMLab.Application.Models;
using LocalLLMLab.Core.Hardware;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Connectivity;
using LocalLLMLab.Infrastructure.Hardware;
using LocalLLMLab.Infrastructure.Models;

internal static class Program
{
    private static int checks;
    private static readonly TimeSpan Timeout=TimeSpan.FromSeconds(30);
    private static void Check(bool value,string message) { if(!value)throw new InvalidOperationException(message);checks++; }
    private sealed class Handler(Func<CancellationToken,Task<HttpResponseMessage>> reply):HttpMessageHandler
    { internal int Calls;protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken ct) {Calls++;return reply(ct);} }
    private sealed class Progress(Action<ProvisioningProgress> action):IProgress<ProvisioningProgress>
    { public void Report(ProvisioningProgress p)=>action(p); }
    private static Handler Body(byte[] bytes)=>new(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(bytes)}));
    private static ProvisioningPackage Package(byte[] bytes,ProvisioningKind kind=ProvisioningKind.Model)=>new(kind,new("https://example.invalid/pinned"),bytes.Length,
        Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),kind==ProvisioningKind.Model?"models/test.gguf":"downloads/runtime.zip",kind==ProvisioningKind.Runtime?"runtimes/test":null);
    private static byte[] Zip(params (string Name,byte[] Bytes,int Attributes)[] files)
    {
        using var output=new MemoryStream();
        using(var archive=new ZipArchive(output,ZipArchiveMode.Create,true))
            foreach(var f in files) {var e=archive.CreateEntry(f.Name);e.ExternalAttributes=f.Attributes;using var writer=e.Open();writer.Write(f.Bytes);}
        return output.ToArray();
    }
    private static InventoryEvidence Evidence(DateTimeOffset now)=>new(InventoryAvailability.Available,InventorySource.Derived,InventoryScope.CurrentProcess,InventoryKind.DynamicAvailability,now);
    private static HardwareInventorySnapshot Hardware(DateTimeOffset now,ulong? available=8UL<<30,bool cpuAvailable=true,string arch="X64")
    {
        var e=Evidence(now);
        InventoryNumber<ulong> Bytes(ulong n)=>new(n,InventoryUnit.Bytes,e);
        InventoryNumber<int> Count(int n)=>new(n,InventoryUnit.Count,e);
        InventoryObservation<string> Text(string s)=>new(s,e);
        var feature=new CpuFeature(CpuInstruction.Sse2,new(true,InventoryUnit.Flag,e),new(cpuAvailable,InventoryUnit.Flag,e));
        var cpu=new CpuInventory(Text("vendor"),Text("processor"),Text(arch),Count(4),Count(8),Count(8),Count(8),Count(1),Count(1),[feature]);
        var unavailable=new InventoryEvidence(InventoryAvailability.Unavailable,InventorySource.Derived,InventoryScope.CurrentProcess,InventoryKind.DynamicAvailability,now,InventoryIssue.NotReported);
        var memory=new MemoryInventory(Bytes(32UL<<30),Bytes(31UL<<30),available.HasValue?Bytes(available.Value):new(null,InventoryUnit.Bytes,unavailable),Bytes(1),Bytes(40UL<<30));
        return new(now,now,TimeSpan.Zero,new("Microsoft Windows synthetic",".NET 10",arch,"X64",8),Text("Windows"),new(cpu,e),new(memory,e),
            new(null,unavailable),[]);
    }
    private static GgufInspection Inspection(DateTimeOffset now)=>new(new(new(@"C:\PRIVATE_PATH\test.gguf",new string('a',64))),now,3,
        ImmutableDictionary<string,GgufMetadataValue>.Empty,new("PRIVATE_NAME","qwen2",32768,896,24,14,2,null,null,4864,null,"gpt2","qwen2",151936,15,2),
        [],new(491400032,1,1,32,32,485452288),new(630167424,485452288,[]));
    private static void Assessments()
    {
        var now=DateTimeOffset.UtcNow;var hardware=Hardware(now);var inspection=Inspection(now);var assessor=new ModelAssessor();
        ModelAssessment Run(GgufInspection? i=null,HardwareInventorySnapshot? h=null,AssessmentConfiguration? c=null,AssessmentPolicy? p=null,RecommendationPurpose purpose=RecommendationPurpose.Learning)=>
            assessor.Assess(i??inspection,h??hardware,c??new(1024),p??new(),now,purpose,true);
        var baseline=Run();Check(baseline.KvCache.Bytes==12582912 && baseline.PlanningMemoryBytes==1034906112,"qwen2-kv-and-planning");
        Check(baseline.Suitability==Suitability.LikelySuitable && baseline.Reasons.Contains(AssessmentReason.DerivedHeadDimensions),"likely-and-derived");
        Check(!baseline.RuntimeAllocationEstimateComplete && baseline.Suitability!=Suitability.Validated && baseline.HasHistoricalExecutionEvidence,"historical-not-current-validation");
        Check(Run(c:new(2048)).KvCache.Bytes==2*baseline.KvCache.Bytes,"context-growth");
        Check(Run(c:new(1025)).AllocatedCacheTokens==1280,"cache-padding");
        Check(Run(c:new(1024,4)).KvCache.Bytes==2*baseline.KvCache.Bytes,"cache-f32-independent-of-weight-label");
        Check(Run(i:inspection with{Model=inspection.Model with{KeyLength=80,ValueLength=96}}).KvCache.Bytes==17301504,"explicit-dimensions");
        Check(Run(i:inspection with{Model=inspection.Model with{Architecture="llama"}}).KvCache.Bytes==baseline.KvCache.Bytes,"llama");
        foreach(var model in new[]{inspection.Model with{Architecture="future"},inspection.Model with{BlockCount=null},inspection.Model with{KeyValueHeads=null},inspection.Model with{EmbeddingLength=897}})
            Check(Run(i:inspection with{Model=model}).KvCache.Bytes is null,"missing-or-unsupported-metadata");
        Check(Run(i:inspection with{Aggregates=inspection.Aggregates with{TensorStorageBytes=null}}).PlanningMemoryBytes is null,"unknown-weight-total");
        Check(Run(i:inspection with{Model=inspection.Model with{BlockCount=null}}).KnownMemorySubtotalBytes==485452288,"known-subtotal-with-missing-cache");
        Check(Run(i:inspection with{Model=inspection.Model with{BlockCount=ulong.MaxValue}}).Reasons.Contains(AssessmentReason.ArithmeticOverflow),"checked-overflow");
        Check(Run(c:new(0)).Suitability==Suitability.NotRecommended && Run(c:new(32769)).Suitability==Suitability.NotRecommended,"context-boundaries");
        Check(Run(c:new(1024,1)).Suitability==Suitability.NotRecommended,"unsupported-cache-format");
        Check(Run(h:Hardware(now,1UL<<30)).Suitability==Suitability.ResourceConstrained,"available-not-installed-memory");
        Check(Run(p:new(8UL<<30)).BudgetAfterHeadroomBytes==0,"headroom");
        Check(Run(h:Hardware(now,1034906112UL+(1UL<<30))).Suitability==Suitability.LikelySuitable,"exact-memory-boundary");
        Check(Run(h:Hardware(now,1034906111UL+(1UL<<30))).Suitability==Suitability.ResourceConstrained,"below-memory-boundary");
        var disk=new StorageInventory(@"C:\PRIVATE_PATH",StorageKind.LocalFixed,new("NTFS",Evidence(now)),new(100UL,InventoryUnit.Bytes,Evidence(now)),new(10UL,InventoryUnit.Bytes,Evidence(now)),InventoryIssue.None);
        Check(assessor.Assess(inspection,hardware,new(1024),new(),now,selectedStorage:disk,additionalStorageBytes:11).Suitability==Suitability.ResourceConstrained,"disk-capacity");
        Check(assessor.Assess(inspection,hardware,new(1024),new(),now,additionalStorageBytes:11).Suitability==Suitability.Unknown,"disk-unknown");
        Check(Run(h:Hardware(now,null)).Suitability==Suitability.Unknown,"missing-memory");
        Check(Run(h:Hardware(now-TimeSpan.FromHours(1))).Suitability==Suitability.Unknown,"stale-observations");
        Check(Run(h:Hardware(now,cpuAvailable:false)).Compatibility==Compatibility.Unknown,"missing-cpu-evidence");
        Check(Run(h:Hardware(now,arch:"Arm64")).Suitability==Suitability.NotRecommended,"platform-incompatible");
        foreach(var purpose in Enum.GetValues<RecommendationPurpose>().Where(p=>p!=RecommendationPurpose.Learning))
            Check(Run(purpose:purpose).Suitability==Suitability.Unknown,"purpose-no-quality-invention");
        Check(!baseline.ToString().Contains("PRIVATE") && inspection.Model.KeyLength is null,"private-format-and-immutable-input");
    }
    private static async Task Provisioning(string root)
    {
        using var policy=new ConnectivityPolicy();byte[] bytes=new byte[128];bytes[0]=17;
        var handler=Body(bytes);using var transfer=new ApprovedExternalTransfer(policy,handler);var provisioner=new ArtifactProvisioner(transfer);var package=Package(bytes);
        var status=await provisioner.InspectRootAsync(root);Check(status.RootAvailable&&!status.WriteAccessVerified,"root-observation-no-write-claim");
        var missing=await provisioner.ProvisionAsync(package,root,Timeout);Check(missing.Failure==ProvisioningFailure.ApprovalRequired&&handler.Calls==0,"explicit-approval");
        var progress=new List<ProvisioningProgress>();var approval=policy.ApproveExternalRequest(package.Source,ExternalRequestPurpose.ArtifactAcquisition);
        var acquired=await provisioner.ProvisionAsync(package,root,Timeout,approval,progress:new Progress(progress.Add));
        Check(acquired.Succeeded&&acquired.CleanupSucceeded&&handler.Calls==1,"synthetic-acquisition");
        Check(progress.Any(p=>p.Stage==ProvisioningStage.Downloading&&p.CompletedBytes==128)&&progress.Last().Stage==ProvisioningStage.Complete,"progress");
        policy.SetOffline(true);
        var reused=await provisioner.ProvisionAsync(package,root,Timeout);Check(reused.Succeeded&&reused.Artifact!.Reused&&handler.Calls==1,"offline-reuse");
        string target=reused.Artifact!.Identity.Path;
        File.WriteAllText(target,"conflict");var conflicting=await provisioner.ProvisionAsync(package,root,Timeout);Check(!conflicting.Succeeded&&File.ReadAllText(target)=="conflict","conflict-preserved");File.Delete(target);
        Check((await provisioner.ProvisionAsync(package,root,Timeout,approval)).Failure==ProvisioningFailure.Offline,"offline-blocking");
        policy.SetOffline(false);Check((await provisioner.ProvisionAsync(package,root,Timeout,approval)).Failure==ProvisioningFailure.ApprovalRequired,"stale-approval");
        var fresh=policy.ApproveExternalRequest(package.Source,ExternalRequestPurpose.ArtifactAcquisition);
        var wrong=policy.ApproveExternalRequest(new("https://unexpected.invalid/"),ExternalRequestPurpose.ArtifactAcquisition);
        Check((await provisioner.ProvisionAsync(package,root,Timeout,wrong)).Failure==ProvisioningFailure.ApprovalRequired,"destination-approval-match");
        using(var bad=new ApprovedExternalTransfer(policy,Body(new byte[128])))
            Check((await new ArtifactProvisioner(bad).ProvisionAsync(package,root,Timeout,fresh)).Failure==ProvisioningFailure.IntegrityMismatch,"digest-failure");
        using(var shortTransfer=new ApprovedExternalTransfer(policy,Body(new byte[127])))
            Check((await new ArtifactProvisioner(shortTransfer).ProvisionAsync(package,root,Timeout,fresh)).Failure==ProvisioningFailure.IntegrityMismatch,"truncated-transfer");
        using(var redirect=new ApprovedExternalTransfer(policy,new Handler(_=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.Found)))))
            Check((await new ArtifactProvisioner(redirect).ProvisionAsync(package,root,Timeout,fresh)).Failure==ProvisioningFailure.RedirectBlocked,"redirect-rejected");
        var ready=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using(var activeTransfer=new ApprovedExternalTransfer(policy,new Handler(async ct=>{ready.SetResult();await Task.Delay(System.Threading.Timeout.Infinite,ct);return new(HttpStatusCode.OK);})))
        {
            var pending=new ArtifactProvisioner(activeTransfer).ProvisionAsync(package,root,Timeout,fresh);await ready.Task.WaitAsync(Timeout);
            Check((await provisioner.ProvisionAsync(package,root,Timeout,fresh)).Failure==ProvisioningFailure.Busy,"concurrent-writer");
            policy.SetOffline(true);Check((await pending).Failure==ProvisioningFailure.Offline,"active-offline-cancellation");policy.SetOffline(false);
        }
        using(var cancelled=new CancellationTokenSource())
        {cancelled.Cancel();Check((await provisioner.ProvisionAsync(package,root,Timeout,token:cancelled.Token)).Failure==ProvisioningFailure.Cancelled,"cancel");}
        string source=Path.Combine(root,"external source ü.bin");File.WriteAllBytes(source,bytes);
        var copied=await provisioner.ProvisionAsync(package,root,Timeout,explicitlySelectedLocalSource:source);
        Check(copied.Succeeded&&File.ReadAllBytes(source).SequenceEqual(bytes),"explicit-local-copy-external-preserved");
        Check(!copied.ToString().Contains(root)&&!copied.Artifact!.ToString().Contains(root),"private-safe");
        File.Delete(copied.Artifact!.Identity.Path);
        using(var cancelCopy=new CancellationTokenSource())
        {
            var interrupted=await provisioner.ProvisionAsync(package,root,Timeout,explicitlySelectedLocalSource:source,
                progress:new Progress(p=>{if(p.Stage==ProvisioningStage.Copying)cancelCopy.Cancel();}),token:cancelCopy.Token);
            Check(interrupted.Failure==ProvisioningFailure.Cancelled&&interrupted.CleanupSucceeded&&!File.Exists(target),"interrupted-copy-no-publication");
        }
        foreach(string name in new[]{"../escape","/absolute","C:/escape","safe/../../escape","NUL.txt","space /x","a\\b"})
        {
            var archive=Zip(("llama-cli.exe",[1],0),("llama-server.exe",[2],0),(name,[3],0));
            string local=Path.Combine(root,"bad.zip");File.WriteAllBytes(local,archive);
            var badPackage=Package(archive,ProvisioningKind.Runtime);
            var result=await provisioner.ProvisionAsync(badPackage,root,Timeout,explicitlySelectedLocalSource:local);
            Check(!result.Succeeded&&result.CleanupSucceeded&&!Directory.Exists(Path.Combine(root,"runtimes/test")),"unsafe-archive-"+name);
            if(File.Exists(Path.Combine(root,"downloads/runtime.zip")))File.Delete(Path.Combine(root,"downloads/runtime.zip"));
        }
        foreach(var archive in new[]{Zip(("llama-cli.exe",[1],0),("llama-server.exe",[2],0),("link",[3],0xA000<<16)),
            Zip(("llama-cli.exe",[1],0),("llama-server.exe",[2],0),("LLAMA-SERVER.EXE",[3],0)),
            Zip(("llama-cli.exe",[1],0),("llama-server.exe",[2],0),("file",[3],0),("file/child",[4],0)),
            Zip(Enumerable.Range(0,513).Select(i=>("entry"+i,new byte[0],0)).ToArray())})
        {
            using var memory=new MemoryStream(archive);using var zip=new ZipArchive(memory);
            try{ArtifactProvisioner.ValidateArchive(zip);Check(false,"unsafe-zip");}catch(ProvisioningFault){Check(true,"unsafe-zip-rejected");}
        }
        var good=Zip(("llama-cli.exe",[1],0),("llama-server.exe",[2],0),("dependency.dll",[3],0));
        var oversized=(byte[])good.Clone();
        for(int i=0;i<oversized.Length-28;i++)
            if(BinaryPrimitives.ReadUInt32LittleEndian(oversized.AsSpan(i))==0x02014b50)
            { BinaryPrimitives.WriteUInt32LittleEndian(oversized.AsSpan(i+24),129*1024*1024);break; }
        using(var memory=new MemoryStream(oversized))using(var archive=new ZipArchive(memory))
        {try{ArtifactProvisioner.ValidateArchive(archive);Check(false,"extraction-limit");}catch(ProvisioningFault fault){Check(fault.Code==ProvisioningFailure.LimitExceeded,"extraction-limit");}}
        string goodSource=Path.Combine(root,"good.zip");File.WriteAllBytes(goodSource,good);
        var runtime=await provisioner.ProvisionAsync(Package(good,ProvisioningKind.Runtime),root,Timeout,explicitlySelectedLocalSource:goodSource);
        Check(runtime.Succeeded&&runtime.Artifact!.Identity.Path.EndsWith("llama-server.exe"),"runtime-install-and-identity");
        Check(File.ReadAllText(Path.Combine(root,"runtimes/test/.archive-sha256"))==Package(good).Sha256,"legacy-script-marker");
        Check((await provisioner.ProvisionAsync(Package(good,ProvisioningKind.Runtime),root,Timeout)).Succeeded,"runtime-reuse-all-members");
        File.WriteAllText(Path.Combine(root,"runtimes/test/dependency.dll"),"changed");
        Check((await provisioner.ProvisionAsync(Package(good,ProvisioningKind.Runtime),root,Timeout)).Failure==ProvisioningFailure.IntegrityMismatch,"dependency-modification-detected");
        Check(!Directory.EnumerateFileSystemEntries(Path.Combine(root,"temp/provisioning")).Any(),"owned-staging-cleaned");
        Check((await provisioner.InspectRootAsync(@"\\network\PRIVATE_PATH")).Failure==ProvisioningFailure.UnsupportedStorage,"unsupported-root");
    }
    private static async Task Integrated(string repository)
    {
        var packages=await ProvisioningManifest.LoadAsync(Path.Combine(repository,"config/artifacts.json"));Check(packages.Count==2,"manifest-consistency");
        using var policy=new ConnectivityPolicy();policy.SetOffline(true);using var transfer=new ApprovedExternalTransfer(policy);
        var provisioner=new ArtifactProvisioner(transfer);
        var runtime=await provisioner.ProvisionAsync(packages[0],repository,Timeout);Check(runtime.Succeeded&&runtime.Artifact!.Reused,"real-runtime-reuse:"+runtime.Failure);
        var model=await provisioner.ProvisionAsync(packages[1],repository,Timeout);Check(model.Succeeded&&model.Artifact!.Reused,"real-model-reuse:"+model.Failure);
        _=new RuntimeIdentity(runtime.Artifact!.Identity); // existing adapter identity boundary; no native launch
        var catalogue=await new JsonModelCatalogueLoader().LoadAsync(Path.Combine(repository,"config/artifacts.json"),Timeout);
        var references=new LocalModelReferences();var reference=await references.ReferenceManagedAsync(catalogue.Value!.Artifacts[0],repository,Timeout);
        Check(reference.Succeeded&&reference.Value!.Identity.Artifact.Sha256==model.Artifact!.Identity.Sha256,"managed-reference-integration");
        var inventory=await new WindowsHardwareInventory().DiscoverAsync(new([repository],TimeSpan.FromSeconds(5)));
        var inspection=await new GgufInspector().InspectAsync(reference.Value!.Identity,Timeout);Check(inspection.Succeeded,"starter-inspection");
        foreach(uint context in new uint[]{1024,4096})
        {
            var assessed=new ModelAssessor().Assess(inspection.Value!,inventory,new(context),new(),DateTimeOffset.UtcNow,hasHistoricalExecutionEvidence:true);
            Check(assessed.KvCache.Bytes==12288UL*context&&assessed.Suitability!=Suitability.Validated,"real-estimation");
            Console.WriteLine("OBSERVED assessment "+JsonSerializer.Serialize(assessed));
        }
        Console.WriteLine($"OBSERVED host: installed={inventory.Memory.Value?.InstalledPhysicalBytes.Value}; available={inventory.Memory.Value?.AvailablePhysicalBytes.Value}; CPU process SSE2={inventory.Cpu.Value?.Features.First(f=>f.Instruction==CpuInstruction.Sse2).ProcessAvailable.Value}");
        Check(references.RemoveReference(reference.Value.ReferenceId).Removed&&File.Exists(model.Artifact!.Identity.Path),"managed-removal-preserves-file");
        using var exclusive=new FileStream(runtime.Artifact.Identity.Path,FileMode.Open,FileAccess.Read,FileShare.None);Check(exclusive.Length>0,"runtime-handles-released");
    }
    private static async Task ValidationScope(string root)
    {
        string selected=Path.Combine(root,"scoped-record");Directory.CreateDirectory(selected);
        string executable=Path.Combine(selected,"llama-server.exe"),model=Path.Combine(selected,"test.gguf");
        File.WriteAllBytes(executable,"fixture runtime"u8.ToArray());File.WriteAllBytes(model,"GGUF fixture"u8.ToArray());
        var runtime=new RuntimeIdentity(new(executable,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(executable)))));
        var identity=new ModelIdentity(new(model,Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(model)))));
        var fixture=new LocalLLMLab.AdapterChecks.Fixture();
        var loaded=await new LocalLLMLab.Infrastructure.Inference.LlamaServerRuntime(selected,fixture).LoadAsync(runtime,new(identity,new(64),new(2,2)),Timeout);
        Check(loaded.Succeeded,"synthetic-validation-session");await using var session=loaded.Value!;
        var recorded=await session.GenerateRecordedAsync(new([new(ConversationRole.User,"private")],new(4),new(0.2,0.9,40,0.05,42),Timeout),new());
        Check(recorded.Record.Status==ExecutionStatus.Completed,"synthetic-completed-execution");
        var now=DateTimeOffset.UtcNow;var h=Hardware(now);
        var bound=new HardwareInventorySnapshot(h.StartedUtc,h.CompletedUtc,h.Elapsed,recorded.Record.Environment,h.WindowsVersionAndBuild,h.Cpu,h.Memory,h.Graphics,h.Storage);
        var inspection=Inspection(now) with{Identity=identity};var assessor=new ModelAssessor();
        ModelAssessment Assess(HardwareInventorySnapshot hardware,AssessmentConfiguration config)=>assessor.Assess(inspection,hardware,config,new(),DateTimeOffset.UtcNow,currentExecution:recorded.Record,selectedRuntime:runtime);
        Check(Assess(bound,new(64,2,2)).Suitability==Suitability.Validated,"exact-scope-validated-synthetic-only");
        Check(Assess(h,new(64,2,2)).Suitability!=Suitability.Validated,"different-environment-binding");
        Check(Assess(bound,new(128,2,2)).Suitability!=Suitability.Validated,"different-context-not-validated");
        Check(Assess(bound,new(64,4,2)).Suitability!=Suitability.Validated,"different-cache-not-validated");
        Check(Assess(bound,new(64,2,3)).Suitability!=Suitability.Validated,"different-cpu-settings-not-validated");
    }
    public static async Task<int> Main(string[] args)
    {
        string repository=Path.GetFullPath(args[0]),root=Path.Combine(repository,"temp","phase4 checks ü "+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try{Assessments();await Provisioning(root);await ValidationScope(root);if(args.Contains("--existing"))await Integrated(repository);Console.WriteLine($"PASS Phase 4 assertions: {checks}");return 0;}
        catch(Exception e){Console.WriteLine(e is InvalidOperationException?"FAIL "+e.Message:"FAIL "+e.GetType().Name);return 1;}
        finally{Directory.Delete(root,true);}
    }
}
