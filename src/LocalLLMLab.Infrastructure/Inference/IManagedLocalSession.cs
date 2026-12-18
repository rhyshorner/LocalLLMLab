using LocalLLMLab.Application.Connectivity;
using LocalLLMLab.Application.Processes;

namespace LocalLLMLab.Infrastructure.Inference;

// Internal bridge to the accepted endpoint/process owners, never exposed to inference callers.
internal interface IManagedLocalSession : IProtectedLocalSession
{
    Task<int> WaitForExitAsync(CancellationToken cancellationToken = default);
    Task<ProcessShutdownResult> ShutdownAsync(ProcessShutdownOptions options, CancellationToken cancellationToken = default);
}
