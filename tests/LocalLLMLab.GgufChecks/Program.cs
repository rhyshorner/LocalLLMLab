using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LocalLLMLab.Application.Models;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Models;

namespace LocalLLMLab.GgufChecks;

internal static class Program
{
    private static int _checks;
    private static string _root = "";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);
    private static readonly GgufInspector Inspector = new();
    private sealed record Tensor(string Name, uint Type, ulong[] Dimensions, ulong Offset);
    private static void Check(bool value, string label)
    { if (!value) throw new InvalidOperationException(label); _checks++; }
    private static void Text(BinaryWriter w, string text)
    { byte[] bytes = Encoding.UTF8.GetBytes(text); w.Write((ulong)bytes.Length); w.Write(bytes); }
    private static Action<BinaryWriter> Meta(string key, uint type, Action<BinaryWriter> value) => w =>
    { Text(w, key); w.Write(type); value(w); };
    private static Action<BinaryWriter> Str(string key, string value) => Meta(key, 8, w => Text(w, value));
    private static Action<BinaryWriter> Num(string key, uint value) => Meta(key, 4, w => w.Write(value));
    private static byte[] Fixture(uint version = 3, Action<BinaryWriter>[]? metadata = null, Tensor[]? tensors = null,
        int payload = 1024, uint alignment = 32)
    {
        metadata ??= []; tensors ??= [new("PRIVATE_TENSOR", 0, [4], 0)];
        using var buffer = new MemoryStream(); using var w = new BinaryWriter(buffer);
        w.Write("GGUF"u8); w.Write(version); w.Write((ulong)tensors.Length); w.Write((ulong)metadata.Length);
        foreach (var m in metadata) m(w);
        foreach (var t in tensors)
        {
            Text(w, t.Name); w.Write((uint)t.Dimensions.Length);
            foreach (var d in t.Dimensions) w.Write(d);
            w.Write(t.Type); w.Write(t.Offset);
        }
        while (buffer.Position % alignment != 0) w.Write((byte)0);
        w.Write(new byte[payload]); return buffer.ToArray();
    }
    private static async Task<ModelOutcome<GgufInspection>> Inspect(byte[] bytes, ModelFailureCode? failure = null)
    {
        string path = Path.Combine(_root, Guid.NewGuid() + "-PRIVATE_PATH.gguf"); File.WriteAllBytes(path, bytes);
        string digest = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var result = await Inspector.InspectAsync(new(new(path, digest)), Timeout);
        if (failure is { } code) Check(result.Failure?.Code == code && result.Value is null, "expected-" + code + ":" + result.Failure?.Code);
        else Check(result.Succeeded, "successful-fixture:" + result.Failure?.Code);
        Check(!result.ToString().Contains("PRIVATE"), "safe-outcome");
        if (result.Value is { } v)
        {
            Check(v.Identity.Artifact.Sha256 == digest, "actual-identity");
            Check(!v.ToString().Contains("PRIVATE") && !v.Model.ToString().Contains("PRIVATE") && !v.Tensors[0].ToString().Contains("PRIVATE"), "safe-summaries");
        }
        using (var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            Check(exclusive.Length == bytes.Length, "released-handle");
        Check(File.ReadAllBytes(path).SequenceEqual(bytes), "read-only");
        File.Delete(path);
        return result;
    }
    private static async Task Synthetic()
    {
        foreach (uint version in new uint[] { 2, 3 })
        {
            var v = (await Inspect(Fixture(version))).Value!;
            Check(v.Version == version && v.Tensors.Length == 1 && v.Metadata.Count == 0, "header-layout");
            Check(v.Model.Architecture is null && v.Model.ContextCapacity is null, "missing-metadata");
            Check(v.Tensors[0].StoredElements == 4 && v.Tensors[0].StorageBytes == 16 && v.Layout.DataOffset % 32 == 0, "f32-layout");
        }
        var scalarWriters = new Action<BinaryWriter>[] {
            w => w.Write((byte)255), w => w.Write((sbyte)-2), w => w.Write((ushort)65535), w => w.Write((short)-3),
            w => w.Write(uint.MaxValue), w => w.Write(-4), w => w.Write(1.25f), w => w.Write(true), w => Text(w,"PRIVATE_TEMPLATE"),
            w => { }, w => w.Write(ulong.MaxValue), w => w.Write(long.MinValue), w => w.Write(2.5d) };
        object[] expected = [(byte)255, (sbyte)-2, (ushort)65535, (short)-3, uint.MaxValue, -4, 1.25f, true, "PRIVATE_TEMPLATE", 0, ulong.MaxValue, long.MinValue, 2.5d];
        for (uint type = 0; type <= 12; type++)
        {
            if (type == 9) continue;
            uint current = type;
            var v = (await Inspect(Fixture(metadata: [Meta("scalar", type, scalarWriters[type]),
                Meta("array", 9, w => { w.Write(current); w.Write(10UL); for (int i = 0; i < 10; i++) scalarWriters[current](w); })]))).Value!;
            Check(Equals(v.Metadata["scalar"].Scalar, expected[type]), "scalar-" + type);
            Check(v.Metadata["array"].ArrayLength == 10 && v.Metadata["array"].Preview.Length == 8 &&
                Equals(v.Metadata["array"].Preview[0].Scalar, expected[type]), "array-" + type);
        }
        var model = (await Inspect(Fixture(metadata: [Str("general.name", "PRIVATE_NAME"), Str("general.architecture", "qwen2"),
            Num("qwen2.context_length", 32768), Num("llama.context_length", 99), Num("qwen2.embedding_length", 896),
            Num("qwen2.block_count", 24), Num("qwen2.attention.head_count", 14), Num("qwen2.attention.head_count_kv", 2),
            Num("qwen2.attention.key_length", 64), Num("qwen2.attention.value_length", 64), Num("qwen2.feed_forward_length", 4864),
            Num("general.file_type", 15), Num("general.quantization_version", 2), Str("tokenizer.ggml.model", "gpt2"),
            Num("future.custom", 42)]))).Value!;
        Check(model.Model.ContextCapacity == 32768 && model.Model.EmbeddingLength == 896 && model.Model.BlockCount == 24 &&
            model.Model.AttentionHeads == 14 && model.Model.KeyValueHeads == 2 && model.Model.KeyLength == 64 &&
            model.Model.ValueLength == 64 && model.Model.FeedForwardLength == 4864, "architecture-scoped-observations");
        Check(model.Metadata.ContainsKey("future.custom") && model.Model.Origin == GgufObservationOrigin.FileDeclared &&
            model.Aggregates.Origin == GgufObservationOrigin.Derived, "unknown-keys-and-provenance");
        var unknownArch = (await Inspect(Fixture(metadata: [Str("general.architecture", "future"), Num("future.context_length", 12)]))).Value!;
        Check(unknownArch.Model.Architecture == "future" && unknownArch.Model.ContextCapacity is null, "unsupported-architecture-preserved");
        var wrongShape = (await Inspect(Fixture(metadata: [Num("general.architecture", 1), Str("general.file_type", "unknown")]))).Value!;
        Check(wrongShape.Model.Architecture is null && wrongShape.Metadata["general.architecture"].Type == GgufValueType.UInt32 && wrongShape.Model.FileType is null, "unsupported-shapes-preserved");
        (uint Type, ulong Block, ulong Bytes)[] storage = [(0,1,4),(1,1,2),(2,32,18),(3,32,20),(6,32,22),(7,32,24),(8,32,34),
            (10,256,84),(11,256,110),(12,256,144),(13,256,176),(14,256,210),(24,1,1),(25,1,2),(26,1,4),(27,1,8),(28,1,8),(30,1,2)];
        foreach (var s in storage)
        {
            var v = (await Inspect(Fixture(tensors: [new("PRIVATE_TENSOR", s.Type, [s.Block,2], 0)]))).Value!;
            Check(v.Aggregates.TensorStorageBytes == s.Bytes * 2 && v.Tensors[0].StoredElements == s.Block * 2, "type-storage-" + s.Type);
        }
        var mixed = (await Inspect(Fixture(tensors: [new("a",12,[256],0),new("b",14,[256],160),new("c",0,[4],384)]))).Value!;
        Check(mixed.Aggregates.Types.Length == 3 && mixed.Aggregates.TensorStorageBytes == 370 && mixed.Aggregates.StoredTensorElements == 516,
            "mixed-quantization-distribution");
        var unknown = (await Inspect(Fixture(tensors: [new("a",999,[4],0),new("b",0,[4],32)]))).Value!;
        Check(unknown.Tensors[0].StorageBytes is null && unknown.Tensors[0].SupportedTypeName is null && unknown.Aggregates.TensorStorageBytes is null &&
            unknown.Aggregates.Types[1].StorageBytes is null, "unknown-type-size-unavailable");
        var aligned = (await Inspect(Fixture(metadata: [Num("general.alignment",64)], alignment:64))).Value!;
        Check(aligned.Layout.Alignment == 64 && aligned.Layout.DataOffset % 64 == 0, "explicit-alignment");

        await Inspect(Fixture(1), ModelFailureCode.UnsupportedArtifact);
        await Inspect(Fixture(0x03000000), ModelFailureCode.UnsupportedArtifact);
        var badMagic = Fixture(); badMagic[0] = 0; await Inspect(badMagic, ModelFailureCode.MalformedGguf);
        byte[] normal = Fixture();
        foreach (int length in new[] { 0, 3, 7, 23, 31, 50, 63, 70 })
            await Inspect(normal[..length], ModelFailureCode.MalformedGguf);
        var huge = Fixture(); BinaryPrimitives.WriteUInt64LittleEndian(huge.AsSpan(8), ulong.MaxValue); await Inspect(huge, ModelFailureCode.InspectionLimit);
        huge = Fixture(); BinaryPrimitives.WriteUInt64LittleEndian(huge.AsSpan(16), 4097); await Inspect(huge, ModelFailureCode.InspectionLimit);
        huge = Fixture(); BinaryPrimitives.WriteUInt64LittleEndian(huge.AsSpan(24), ulong.MaxValue); await Inspect(huge, ModelFailureCode.InspectionLimit);
        await Inspect(Fixture(metadata: [Meta("huge",8,w=>w.Write(1_048_577UL))]), ModelFailureCode.InspectionLimit);
        await Inspect(Fixture(metadata: [Meta("huge",9,w=>{w.Write(0U);w.Write(1_000_001UL);})]), ModelFailureCode.InspectionLimit);
        await Inspect(Fixture(metadata: [Meta("unknown",999,_=>{})]), ModelFailureCode.UnsupportedArtifact);
        await Inspect(Fixture(metadata: [Meta("nested",9,w=>w.Write(9U))]), ModelFailureCode.UnsupportedArtifact);
        await Inspect(Fixture(metadata: [Meta("bool",7,w=>w.Write((byte)2))]), ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(metadata: [Meta("utf8",8,w=>{w.Write(1UL);w.Write((byte)255);})]), ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(metadata: [Num("duplicate",1),Num("duplicate",2)]), ModelFailureCode.MalformedGguf);
        foreach (uint align in new uint[] { 0, 3, 24 }) await Inspect(Fixture(metadata:[Num("general.alignment",align)]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(metadata:[Str("general.alignment","32")]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(metadata:[Num("general.alignment",2*1024*1024)]),ModelFailureCode.InspectionLimit);
        foreach (ulong[] dimensions in new ulong[][] { [], [0], [1,1,1,1,1], [ulong.MaxValue], [long.MaxValue,3] })
            await Inspect(Fixture(tensors:[new("x",0,dimensions,0)]),ModelFailureCode.MalformedGguf);
        foreach (ulong offset in new ulong[] { 1, 2048, ulong.MaxValue-31 })
            await Inspect(Fixture(tensors:[new("x",0,[4],offset)]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(tensors:[new("x",0,[4],0)],payload:15),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(tensors:[new("x",12,[255],0)]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(tensors:[new("x",0,[4],0),new("x",0,[4],32)]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(tensors:[new("x",0,[16],0),new("y",0,[4],32)]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(tensors:[new("x",999,[16],0),new("y",0,[4],0)]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(tensors:[new("x",0,[(ulong)long.MaxValue],0)]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(tensors:[new("x",999,[(ulong)long.MaxValue,2],0),new("y",999,[4],32)]),ModelFailureCode.MalformedGguf);

        var vocabulary = Fixture(metadata:[Meta("tokenizer.ggml.tokens",9,w=>{w.Write(8U);w.Write(100_000UL);for(int i=0;i<100_000;i++)Text(w,"test-token");})]);
        long allocated = GC.GetTotalAllocatedBytes();
        var bounded = (await Inspect(vocabulary)).Value!;
        long allocation = GC.GetTotalAllocatedBytes()-allocated;
        Check(bounded.Model.TokenCount == 100_000 && bounded.Metadata["tokenizer.ggml.tokens"].Preview.Length == 8 && allocation < 32*1024*1024,
            "bounded-vocabulary-allocation");
        Console.WriteLine($"OBSERVED 100k-token fixture managed allocations (including test I/O): {allocation} bytes.");
        await Inspect(Fixture(metadata:[Meta("unicode",9,w=>
        {w.Write(8U);w.Write(10UL);for(int i=0;i<10;i++)Text(w,new string('a',4093)+"\U0001F600"+new string('a',4095));})]));
        await Inspect(Fixture(metadata:[Meta("bad-tail",9,w=>
        {w.Write(8U);w.Write(9UL);for(int i=0;i<8;i++)Text(w,"preview");w.Write(1UL);w.Write((byte)255);})]),ModelFailureCode.MalformedGguf);
        await Inspect(Fixture(metadata:Enumerable.Range(0,17).Select(i=>Str("large"+i,new string('x',1024*1024))).ToArray()),ModelFailureCode.InspectionLimit);
        await Inspect(Fixture(metadata:Enumerable.Range(0,3).Select(i=>Meta("work"+i,9,w=>
        { w.Write(0U);w.Write(1_000_000UL);w.Write(new byte[1_000_000]); })).ToArray()),ModelFailureCode.InspectionLimit);
        await Inspect(Fixture(metadata:[Meta("directory",9,w=>
        { w.Write(8U);w.Write(65UL);for(int i=0;i<65;i++)Text(w,new string('x',1024*1024)); })]),ModelFailureCode.InspectionLimit);

        string path = Path.Combine(_root,"identity.gguf"); File.WriteAllBytes(path,normal);
        var references = new LocalModelReferences(); var imported = await references.ImportAsync(new(path,_root,Timeout));
        Check(imported.Succeeded,"reference-integration");
        normal[^1] ^= 1; File.WriteAllBytes(path,normal);
        Check((await Inspector.InspectAsync(imported.Value!.Identity,Timeout)).Failure?.Code==ModelFailureCode.IntegrityMismatch,"changed-reference-detected");
        var identity = new ModelIdentity(new(path,Convert.ToHexString(SHA256.HashData(normal))));
        using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        Check((await Inspector.InspectAsync(identity,Timeout,cancelled.Token)).Failure?.Code==ModelFailureCode.Cancelled,"cancelled");
        Check((await Inspector.InspectAsync(identity,TimeSpan.FromTicks(1))).Failure?.Code==ModelFailureCode.DeadlineExceeded,"deadline");
        Check((await Inspector.InspectAsync(identity,TimeSpan.Zero)).Failure?.Code==ModelFailureCode.InvalidRequest,"timeout-validation");
        using(var exclusive=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) Check(exclusive.Length>0,"failure-handle-release");
        File.Delete(path);

        // The async hash yields while retaining the same write/delete-denying handle used for parsing.
        string activePath=Path.Combine(_root,"active.gguf");
        using(var file=new FileStream(activePath,FileMode.Create,FileAccess.Write)) { file.Write(Fixture());file.SetLength(64*1024*1024); }
        string activeDigest;
        using(var file=File.OpenRead(activePath)) activeDigest=Convert.ToHexString(SHA256.HashData(file));
        var activeIdentity=new ModelIdentity(new(activePath,activeDigest));
        using var activeCancellation=new CancellationTokenSource();
        var pending=Inspector.InspectAsync(activeIdentity,Timeout,activeCancellation.Token);
        Check(!pending.IsCompleted,"active-inspection");
        try { using var denied=new FileStream(activePath,FileMode.Open,FileAccess.Write,FileShare.ReadWrite); Check(false,"write-pin"); }
        catch(IOException) { Check(true,"write-pin"); }
        activeCancellation.Cancel();
        Check((await pending).Failure?.Code==ModelFailureCode.Cancelled,"active-cancellation");
        using(var exclusive=new FileStream(activePath,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) Check(exclusive.Length==64*1024*1024,"active-handle-release");
        File.Delete(activePath);
    }
    private static async Task Starter(string repository)
    {
        var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(repository,"config/artifacts.json")));
        var m=manifest.RootElement.GetProperty("model");
        var identity=new ModelIdentity(new(Path.Combine(repository,m.GetProperty("local_destination").GetString()!.Replace('/',Path.DirectorySeparatorChar)),m.GetProperty("published_sha256").GetString()!));
        var outcome=await Inspector.InspectAsync(identity,TimeSpan.FromSeconds(30));
        Check(outcome.Succeeded,"pinned-starter:"+outcome.Failure?.Code);
        var v=outcome.Value!;
        Check(v.Model.Architecture=="qwen2" && v.Model.EmbeddingLength==896 && v.Model.BlockCount==24,"starter-known-architecture");
        Check(v.Layout.FileBytes==491400032 && v.Version==3 && v.Aggregates.TensorStorageBytes.HasValue,"starter-structure");
        Console.WriteLine("OBSERVED starter model: "+JsonSerializer.Serialize(v.Model));
        Console.WriteLine($"OBSERVED starter: tensors={v.Tensors.Length}; metadata={v.Metadata.Count}; elements={v.Aggregates.StoredTensorElements}; tensorBytes={v.Aggregates.TensorStorageBytes}; layout={JsonSerializer.Serialize(v.Layout)}");
        Console.WriteLine("OBSERVED types: "+JsonSerializer.Serialize(v.Aggregates.Types));
        foreach(var pair in v.Metadata.Where(p=>p.Key.StartsWith("qwen2.")||p.Key.StartsWith("tokenizer.ggml.")&&!p.Key.Contains("tokens")&&!p.Key.Contains("merges")&&!p.Key.Contains("scores")&&!p.Key.Contains("token_type")))
            Console.WriteLine("OBSERVED input "+pair.Key+"="+JsonSerializer.Serialize(pair.Value.Scalar));
        using var exclusive=new FileStream(identity.Artifact.Path,FileMode.Open,FileAccess.Read,FileShare.None);
        Check(exclusive.Length==491400032,"starter-read-pin-released");
    }
    public static async Task<int> Main(string[] args)
    {
        string repository=Path.GetFullPath(args[0]);
        _root=Path.Combine(repository,"temp","gguf-checks-"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(_root);
        try
        {
            await Synthetic();
            if(args.Contains("--starter")) await Starter(repository);
            Console.WriteLine($"PASS GGUF assertions: {_checks}."); return 0;
        }
        catch(Exception e) { Console.WriteLine(e is InvalidOperationException ? "FAIL "+e.Message : "FAIL "+e.GetType().Name); return 1; }
        finally { Directory.Delete(_root,true); }
    }
}
