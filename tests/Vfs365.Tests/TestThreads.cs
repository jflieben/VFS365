using System.Runtime.CompilerServices;

namespace Vfs365.Tests;

/// <summary>
/// Enough thread pool threads from the start. The pool begins with one per core and adds none while the processor is busy, so on a build
/// machine work waited up to 7 s for a thread while other tests ran, and tests with timeouts of a few seconds failed at random.
/// </summary>
static class TestThreads
{
    [ModuleInitializer]
    internal static void Start()
    {
        ThreadPool.GetMinThreads(out var workers, out var completionPorts);
        ThreadPool.SetMinThreads(Math.Max(workers, 64), completionPorts);
    }
}
