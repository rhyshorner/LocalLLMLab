using System.Collections.Immutable;
using LocalLLMLab.Core.Inference;

namespace LocalLLMLab.Application.Models;

public enum GgufValueType : uint { UInt8, Int8, UInt16, Int16, UInt32, Int32, Float32, Bool, String, Array, UInt64, Int64, Float64 }
public enum GgufObservationOrigin { FileDeclared, ApplicationObserved, Derived }
/// <summary>Scalar is the corresponding immutable CLR primitive. Arrays expose a bounded preview, never weights.</summary>
public sealed record GgufMetadataValue(GgufValueType Type, object? Scalar, GgufValueType? ElementType,
    ulong? ArrayLength, ImmutableArray<GgufMetadataValue> Preview)
{
    public GgufObservationOrigin Origin => GgufObservationOrigin.FileDeclared;
    public override string ToString() => "GGUF metadata value (private content).";
}
/// <summary>Null means absent or unsupported shape/type; consult raw metadata to distinguish these cases.</summary>
public sealed record GgufModelMetadata(string? Name, string? Architecture, ulong? ContextCapacity,
    ulong? EmbeddingLength, ulong? BlockCount, ulong? AttentionHeads, ulong? KeyValueHeads,
    ulong? KeyLength, ulong? ValueLength, ulong? FeedForwardLength, ulong? VocabularySize,
    string? TokenizerModel, string? TokenizerPre, ulong? TokenCount, ulong? FileType, ulong? QuantizationVersion)
{
    public GgufObservationOrigin Origin => GgufObservationOrigin.FileDeclared;
    public override string ToString() => "GGUF model declarations (private content).";
}
public sealed record GgufTensor(string Name, ImmutableArray<ulong> Dimensions, uint StorageType,
    string? SupportedTypeName, ulong RelativeOffset, long AbsoluteOffset, ulong StoredElements, ulong? StorageBytes)
{
    public override string ToString() => "GGUF tensor descriptor (private content).";
}
public sealed record GgufTypeDistribution(uint StorageType, string? SupportedTypeName, int TensorCount, ulong? StorageBytes);
public sealed record GgufLayout(long FileBytes, long MetadataBytes, long TensorDirectoryBytes,
    uint Alignment, long DataOffset, long DataRegionBytes)
{
    public GgufObservationOrigin Origin => GgufObservationOrigin.ApplicationObserved;
}
public sealed record GgufAggregates(ulong StoredTensorElements, ulong? TensorStorageBytes,
    ImmutableArray<GgufTypeDistribution> Types)
{
    public GgufObservationOrigin Origin => GgufObservationOrigin.Derived;
    // Stored elements are not a claim about unique trainable parameters.
}
public sealed record GgufInspection(ModelIdentity Identity, DateTimeOffset InspectedUtc, uint Version,
    ImmutableDictionary<string, GgufMetadataValue> Metadata, GgufModelMetadata Model,
    ImmutableArray<GgufTensor> Tensors, GgufLayout Layout, GgufAggregates Aggregates)
{
    public bool HasCompleteTensorStorageRanges => Tensors.All(t => t.StorageBytes.HasValue);
    public override string ToString() => "GGUF structural inspection (private artifact data).";
}
public interface IGgufInspector
{
    Task<ModelOutcome<GgufInspection>> InspectAsync(ModelIdentity identity, TimeSpan timeout, CancellationToken cancellationToken = default);
}
