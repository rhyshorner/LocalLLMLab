namespace LocalLLMLab.Core.Inference;

/// <summary>Selected local bytes, not proof of provenance or verification at use time.</summary>
public sealed class LocalArtifactIdentity
{
    public LocalArtifactIdentity(string path, string sha256)
    {
        // Windows-first: exclude UNC/network, device and relative paths, URI references and ADS.
        if (string.IsNullOrWhiteSpace(path) || path.Length < 3 || !char.IsAsciiLetter(path[0]) ||
            path[1] != ':' || (path[2] != '\\' && path[2] != '/') ||
            path.AsSpan(2).Contains(':') || path.Any(char.IsControl) ||
            path.IndexOfAny(['"', '<', '>', '|', '*', '?']) >= 0)
            throw new ArgumentException("A fully qualified local drive file path is required.", nameof(path));
        if (sha256 is null || sha256.Length != 64 || !sha256.All(char.IsAsciiHexDigit))
            throw new ArgumentException("A SHA-256 digest is required.", nameof(sha256));
        Path = path;
        Sha256 = sha256.ToLowerInvariant();
    }
    public string Path { get; }
    public string Sha256 { get; }
    public override string ToString() => "Local artifact identity (private).";
}

public sealed class RuntimeIdentity(LocalArtifactIdentity executable)
{
    public LocalArtifactIdentity Executable { get; } = executable ?? throw new ArgumentNullException(nameof(executable));
    public override string ToString() => "Selected local runtime (private).";
}

public sealed class ModelIdentity(LocalArtifactIdentity artifact)
{
    public LocalArtifactIdentity Artifact { get; } = artifact ?? throw new ArgumentNullException(nameof(artifact));
    public override string ToString() => "Selected local model (private).";
}

public sealed class ContextCapacity
{
    public ContextCapacity(int tokens)
    {
        if (tokens <= 0) throw new ArgumentOutOfRangeException(nameof(tokens));
        Tokens = tokens;
    }
    public int Tokens { get; }
}

/// <summary>No default instance, unlimited sentinel or second output-limit alias exists.</summary>
public sealed class OutputTokenLimit
{
    public OutputTokenLimit(int tokens)
    {
        if (tokens <= 0) throw new ArgumentOutOfRangeException(nameof(tokens));
        Tokens = tokens;
    }
    public int Tokens { get; }
}

public sealed class CpuInferenceSettings
{
    public CpuInferenceSettings(int threads, int batchThreads)
    {
        if (threads <= 0) throw new ArgumentOutOfRangeException(nameof(threads));
        if (batchThreads <= 0) throw new ArgumentOutOfRangeException(nameof(batchThreads));
        Threads = threads;
        BatchThreads = batchThreads;
    }
    public int Threads { get; }
    public int BatchThreads { get; }
}

public sealed class ModelLoadConfiguration(ModelIdentity model, ContextCapacity context, CpuInferenceSettings cpu)
{
    public ModelIdentity Model { get; } = model ?? throw new ArgumentNullException(nameof(model));
    public ContextCapacity Context { get; } = context ?? throw new ArgumentNullException(nameof(context));
    public CpuInferenceSettings Cpu { get; } = cpu ?? throw new ArgumentNullException(nameof(cpu));
    public override string ToString() => "Local model load configuration (private).";
}

public sealed class SamplingSettings
{
    public SamplingSettings(double temperature, double topP, int topK, double minP, uint? seed = null)
    {
        if (!double.IsFinite(temperature) || temperature < 0) throw new ArgumentOutOfRangeException(nameof(temperature));
        if (!double.IsFinite(topP) || topP <= 0 || topP > 1) throw new ArgumentOutOfRangeException(nameof(topP));
        if (topK < 0) throw new ArgumentOutOfRangeException(nameof(topK));
        if (!double.IsFinite(minP) || minP < 0 || minP > 1) throw new ArgumentOutOfRangeException(nameof(minP));
        Temperature = temperature;
        TopP = topP;
        TopK = topK;
        MinP = minP;
        Seed = seed;
    }
    public double Temperature { get; }
    public double TopP { get; }
    /// <summary>Zero disables top-k filtering; it does not disable the output bound.</summary>
    public int TopK { get; }
    public double MinP { get; }
    public uint? Seed { get; }
}
