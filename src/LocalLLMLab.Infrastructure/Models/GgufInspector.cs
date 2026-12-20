using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using LocalLLMLab.Application.Models;
using LocalLLMLab.Core.Inference;
using LocalLLMLab.Infrastructure.Processes;

namespace LocalLLMLab.Infrastructure.Models;

/// <summary>Managed, little-endian GGUF v2/v3 inspection. No native code or tensor payload decoding.</summary>
public sealed class GgufInspector : IGgufInspector
{
    public const long MaximumArtifactBytes = 1L << 40;
    public async Task<ModelOutcome<GgufInspection>> InspectAsync(ModelIdentity identity, TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        try
        {
            ArgumentNullException.ThrowIfNull(identity);
            WindowsProcessLauncher.ValidateTimeout(timeout, false);
            deadline.CancelAfter(timeout); deadline.Token.ThrowIfCancellationRequested();
            string path = ModelOperationSupport.LocalPath(identity.Artifact.Path, false);
            if (!Path.GetExtension(path).Equals(".gguf", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(Path.GetFileName(path), @"-\d{5}-of-\d{5}\.gguf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.Asynchronous);
            long length = stream.Length;
            if (length > MaximumArtifactBytes) throw new ModelOperationException(ModelFailureCode.InspectionLimit);
            var digest = await LocalModelReferences.ComputeDigestAsync(stream, deadline.Token).ConfigureAwait(false);
            if (digest.Sha256 != identity.Artifact.Sha256 || stream.Length != length)
                throw new ModelOperationException(ModelFailureCode.IntegrityMismatch);
            stream.Position = 0;
            var result = new Reader(stream, deadline.Token).Parse(identity);
            deadline.Token.ThrowIfCancellationRequested();
            return ModelOutcome<GgufInspection>.Success(result);
        }
        catch (Exception error)
        {
            var code = cancellationToken.IsCancellationRequested ? ModelFailureCode.Cancelled
                : deadline.IsCancellationRequested ? ModelFailureCode.DeadlineExceeded
                : error is EndOfStreamException or OverflowException or DecoderFallbackException ? ModelFailureCode.MalformedGguf
                : ModelOperationSupport.Classify(error);
            return ModelOutcome<GgufInspection>.Failed(code, ModelOperation.InspectGguf);
        }
    }

    private sealed class Reader(FileStream stream, CancellationToken token)
    {
        // Bounds are deliberately fixed for this slice; oversized structures fail explicitly.
        private const ulong MaxMetadata = 4096, MaxTensors = 32768, MaxArray = 1_000_000;
        private const long MaxDirectoryBytes = 64 * 1024 * 1024, MaxRetainedStringBytes = 16 * 1024 * 1024;
        private readonly BinaryReader _binary = new(stream, new UTF8Encoding(false, true), leaveOpen: true);
        private readonly UTF8Encoding _utf8 = new(false, true);
        private readonly byte[] _skipBuffer = new byte[4096];
        // A pending UTF-8 sequence can complete a surrogate pair before an otherwise ASCII chunk.
        private readonly char[] _skipChars = new char[4098];
        private static readonly GgufMetadataValue Discarded = new(GgufValueType.UInt8, null, null, null, []);
        private long _work, _retained;
        private void Step(int bytes = 0)
        {
            token.ThrowIfCancellationRequested();
            if (++_work > 4_000_000 || stream.Position > MaxDirectoryBytes - bytes)
                throw new ModelOperationException(ModelFailureCode.InspectionLimit);
            if (bytes < 0 || bytes > stream.Length - stream.Position) Bad();
        }
        private uint U32() { Step(4); return _binary.ReadUInt32(); }
        private ulong U64() { Step(8); return _binary.ReadUInt64(); }
        private static void Bad() => throw new ModelOperationException(ModelFailureCode.MalformedGguf);
        private static void Limit(ulong value, ulong max)
        { if (value > max) throw new ModelOperationException(ModelFailureCode.InspectionLimit); }
        private string Text(int maxBytes, bool retain = true)
        {
            ulong length = U64(); Limit(length, (ulong)maxBytes); Step((int)length);
            if (retain)
            {
                _retained = checked(_retained + (long)length);
                if (_retained > MaxRetainedStringBytes) throw new ModelOperationException(ModelFailureCode.InspectionLimit);
            }
            // One bounded temporary string at a time, including discarded array entries; strict UTF-8.
            return _utf8.GetString(_binary.ReadBytes((int)length));
        }
        private GgufValueType ValueType()
        {
            uint value = U32();
            if (value > 12) throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
            return (GgufValueType)value;
        }
        private GgufMetadataValue Value(GgufValueType type, bool retain = true)
        {
            Step();
            if (!retain)
            {
                if (type == GgufValueType.String)
                {
                    ulong length = U64(); Limit(length, 1024 * 1024); Step((int)length);
                    var decoder = _utf8.GetDecoder();
                    while (length > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        int n = (int)Math.Min(length, (ulong)_skipBuffer.Length);
                        stream.ReadExactly(_skipBuffer.AsSpan(0, n)); length -= (ulong)n;
                        decoder.GetChars(_skipBuffer.AsSpan(0, n), _skipChars, length == 0);
                    }
                }
                else if (type == GgufValueType.Bool)
                { Step(1); if (_binary.ReadByte() > 1) Bad(); }
                else
                {
                    int bytes = type switch
                    {
                        GgufValueType.UInt8 or GgufValueType.Int8 => 1,
                        GgufValueType.UInt16 or GgufValueType.Int16 => 2,
                        GgufValueType.UInt32 or GgufValueType.Int32 or GgufValueType.Float32 => 4,
                        GgufValueType.UInt64 or GgufValueType.Int64 or GgufValueType.Float64 => 8,
                        _ => throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact)
                    };
                    Step(bytes); stream.Seek(bytes, SeekOrigin.Current);
                }
                return Discarded;
            }
            if (type == GgufValueType.Array)
            {
                var element = ValueType();
                // Arrays of arrays have no supported GGUF wire layout. Never guess a skip offset.
                if (element == GgufValueType.Array) throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
                ulong count = U64(); Limit(count, MaxArray);
                var preview = ImmutableArray.CreateBuilder<GgufMetadataValue>();
                for (ulong i = 0; i < count; i++)
                {
                    var item = Value(element, i < 8);
                    if (i < 8) preview.Add(item);
                }
                return new(type, null, element, count, preview.ToImmutable());
            }
            object value;
            switch (type)
            {
                case GgufValueType.UInt8: Step(1); value = _binary.ReadByte(); break;
                case GgufValueType.Int8: Step(1); value = _binary.ReadSByte(); break;
                case GgufValueType.UInt16: Step(2); value = _binary.ReadUInt16(); break;
                case GgufValueType.Int16: Step(2); value = _binary.ReadInt16(); break;
                case GgufValueType.UInt32: value = U32(); break;
                case GgufValueType.Int32: Step(4); value = _binary.ReadInt32(); break;
                case GgufValueType.Float32: Step(4); value = _binary.ReadSingle(); break;
                case GgufValueType.Bool:
                    Step(1); byte boolean = _binary.ReadByte(); if (boolean > 1) Bad(); value = boolean == 1; break;
                case GgufValueType.String: value = Text(1024 * 1024, retain); break;
                case GgufValueType.UInt64: value = U64(); break;
                case GgufValueType.Int64: Step(8); value = _binary.ReadInt64(); break;
                case GgufValueType.Float64: Step(8); value = _binary.ReadDouble(); break;
                default: throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
            }
            return new(type, value, null, null, []);
        }

        internal GgufInspection Parse(ModelIdentity identity)
        {
            if (U32() != 0x46554747) Bad();
            uint version = U32();
            if (version is not (2 or 3)) throw new ModelOperationException(ModelFailureCode.UnsupportedArtifact);
            ulong tensorCount = U64(), metadataCount = U64(); Limit(tensorCount, MaxTensors); Limit(metadataCount, MaxMetadata);
            var metadata = ImmutableDictionary.CreateBuilder<string, GgufMetadataValue>(StringComparer.Ordinal);
            for (ulong i = 0; i < metadataCount; i++)
            {
                string key = Text(1024);
                if (key.Length == 0 || key.Contains('\0') || metadata.ContainsKey(key)) Bad();
                metadata.Add(key, Value(ValueType()));
            }
            long directoryStart = stream.Position;
            uint alignment = 32;
            if (metadata.TryGetValue("general.alignment", out var align))
            {
                if (align.Type != GgufValueType.UInt32) Bad();
                alignment = (uint)align.Scalar!;
                if (alignment == 0 || alignment % 8 != 0 || (alignment & (alignment - 1)) != 0) Bad();
                Limit(alignment, 1024 * 1024);
            }
            var tensors = ImmutableArray.CreateBuilder<GgufTensor>((int)tensorCount);
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (ulong i = 0; i < tensorCount; i++)
            {
                string name = Text(64);
                if (name.Length == 0 || name.Contains('\0') || !names.Add(name)) Bad();
                uint rank = U32(); if (rank is < 1 or > 4) Bad();
                var dimensions = ImmutableArray.CreateBuilder<ulong>((int)rank);
                ulong elements = 1;
                for (uint d = 0; d < rank; d++)
                {
                    ulong size = U64(); if (size == 0 || size > long.MaxValue) Bad();
                    elements = checked(elements * size); dimensions.Add(size);
                }
                uint type = U32(); ulong offset = U64();
                if (offset % alignment != 0) Bad();
                var semantics = Storage(type);
                ulong? bytes = null;
                if (semantics is { } known)
                {
                    if (dimensions[0] % known.Block != 0) Bad();
                    bytes = checked(elements / known.Block * known.Bytes);
                }
                tensors.Add(new(name, dimensions.ToImmutable(), type, semantics?.Name, offset, 0, elements, bytes));
            }
            long directoryEnd = stream.Position;
            long dataStart = checked(directoryEnd + (alignment - directoryEnd % alignment) % alignment);
            if (dataStart > stream.Length) Bad();
            ulong totalElements = 0; ulong? totalBytes = 0;
            for (int i = 0; i < tensors.Count; i++)
            {
                var tensor = tensors[i];
                long absolute = checked(dataStart + checked((long)tensor.RelativeOffset));
                if (absolute >= stream.Length || tensor.StorageBytes is ulong size && size > (ulong)(stream.Length - absolute)) Bad();
                tensors[i] = tensor with { AbsoluteOffset = absolute };
                totalElements = checked(totalElements + tensor.StoredElements);
                totalBytes = totalBytes is ulong total && tensor.StorageBytes is ulong bytes ? checked(total + bytes) : null;
            }
            // Known ranges must not overlap any later tensor start, including unknown types.
            var ordered = tensors.OrderBy(t => t.AbsoluteOffset).ToArray();
            for (int i = 1; i < ordered.Length; i++)
                if (ordered[i - 1].AbsoluteOffset == ordered[i].AbsoluteOffset ||
                    ordered[i - 1].StorageBytes is ulong bytes && bytes > (ulong)(ordered[i].AbsoluteOffset - ordered[i - 1].AbsoluteOffset)) Bad();
            var distribution = tensors.GroupBy(t => t.StorageType).OrderBy(g => g.Key).Select(g =>
            {
                ulong? bytes = 0;
                foreach (var t in g) bytes = bytes is ulong b && t.StorageBytes is ulong s ? checked(b + s) : null;
                return new GgufTypeDistribution(g.Key, g.First().SupportedTypeName, g.Count(), bytes);
            }).ToImmutableArray();
            return new(identity, DateTimeOffset.UtcNow, version, metadata.ToImmutable(), Extract(metadata), tensors.ToImmutable(),
                new(stream.Length, directoryStart - 24, directoryEnd - directoryStart, alignment, dataStart, stream.Length - dataStart),
                new(totalElements, totalBytes, distribution));
        }

        private static GgufModelMetadata Extract(ImmutableDictionary<string, GgufMetadataValue>.Builder values)
        {
            string? TextValue(string key) => values.TryGetValue(key, out var v) && v.Type == GgufValueType.String ? (string?)v.Scalar : null;
            ulong? Number(string key) => values.TryGetValue(key, out var v) ? v.Scalar switch
            { byte b => b, ushort s => s, uint u => u, ulong u => u, _ => null } : null;
            ulong? Count(string key) => values.TryGetValue(key, out var v) && v.ElementType == GgufValueType.String ? v.ArrayLength : null;
            string? architecture = TextValue("general.architecture");
            // Established shared transformer keys only. Other architectures remain in raw metadata.
            bool supported = architecture is "llama" or "qwen2";
            ulong? Arch(string suffix) => supported ? Number(architecture + "." + suffix) : null;
            return new(TextValue("general.name"), architecture, Arch("context_length"), Arch("embedding_length"), Arch("block_count"),
                Arch("attention.head_count"), Arch("attention.head_count_kv"), Arch("attention.key_length"), Arch("attention.value_length"),
                Arch("feed_forward_length"), Arch("vocab_size"), TextValue("tokenizer.ggml.model"), TextValue("tokenizer.ggml.pre"),
                Count("tokenizer.ggml.tokens"), Number("general.file_type"), Number("general.quantization_version"));
        }

        // ggml type traits: block element count and bytes, not a declared model-wide quantisation label.
        private static (string Name, ulong Block, ulong Bytes)? Storage(uint type) => type switch
        {
            0 => ("F32", 1, 4), 1 => ("F16", 1, 2), 2 => ("Q4_0", 32, 18), 3 => ("Q4_1", 32, 20),
            6 => ("Q5_0", 32, 22), 7 => ("Q5_1", 32, 24), 8 => ("Q8_0", 32, 34),
            10 => ("Q2_K", 256, 84), 11 => ("Q3_K", 256, 110), 12 => ("Q4_K", 256, 144),
            13 => ("Q5_K", 256, 176), 14 => ("Q6_K", 256, 210),
            24 => ("I8", 1, 1), 25 => ("I16", 1, 2), 26 => ("I32", 1, 4), 27 => ("I64", 1, 8),
            28 => ("F64", 1, 8), 30 => ("BF16", 1, 2), _ => null
        };
    }
}
