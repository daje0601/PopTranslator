using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace PopTranslator;

/// <summary>
/// Samples whole-system CPU and memory, Ollama's processes and the PopTranslator app once a second, on Windows only
/// (the Mac uses macmon instead, which also reads power and temperature). Uses Win32 calls rather than performance
/// counters, whose names are translated on Korean Windows. The samples go into the bench JSON, on the same clock as the phases.
/// </summary>
sealed class WinSampler
{
    public sealed record Sample(long Ms, double CpuPercent, long RamUsedBytes, long RamTotalBytes,
        long OllamaWorkingSetBytes, long OllamaPrivateBytes, double OllamaCpuPercent, long AppWorkingSetBytes);

    readonly List<Sample> samples = new();
    readonly CancellationTokenSource stop = new();
    readonly Task loop;

    public WinSampler(TimeSpan interval)
    {
        loop = OperatingSystem.IsWindows() ? Task.Run(() => Loop(interval, stop.Token)) : Task.CompletedTask;
    }

    public async Task<List<Sample>> StopAsync()
    {
        stop.Cancel();
        await loop;
        lock (samples) return samples.ToList();
    }

    async Task Loop(TimeSpan interval, CancellationToken ct)
    {
        GetSystemTimes(out ulong idle0, out ulong kernel0, out ulong user0);
        var ollamaCpu0 = OllamaCpuTimes();
        var clock = Stopwatch.StartNew();
        double last = 0;
        while (!ct.IsCancellationRequested)
        {
            try { await Task.Delay(interval, ct); } catch (OperationCanceledException) { break; }

            GetSystemTimes(out ulong idle, out ulong kernel, out ulong user);
            ulong busyPlusIdle = (kernel - kernel0) + (user - user0);  // kernel time includes idle time
            double cpu = busyPlusIdle == 0 ? 0 : 100.0 * (busyPlusIdle - (idle - idle0)) / busyPlusIdle;
            (idle0, kernel0, user0) = (idle, kernel, user);

            // Per process, so a runner that starts or exits between samples doesn't count as negative time.
            double now = clock.Elapsed.TotalSeconds;
            var ollamaCpu = OllamaCpuTimes();
            double ollamaSeconds = ollamaCpu.Sum(p => Math.Max(0, p.Value - ollamaCpu0.GetValueOrDefault(p.Key)));
            double ollamaPercent = 100.0 * ollamaSeconds / ((now - last) * Environment.ProcessorCount);
            (ollamaCpu0, last) = (ollamaCpu, now);

            var memory = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            GlobalMemoryStatusEx(ref memory);
            var (ollamaWorkingSet, ollamaPrivate, appWorkingSet) = Memory();

            lock (samples)
                samples.Add(new Sample(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), cpu,
                    (long)(memory.ullTotalPhys - memory.ullAvailPhys), (long)memory.ullTotalPhys,
                    ollamaWorkingSet, ollamaPrivate, ollamaPercent, appWorkingSet));
        }
    }

    /// <summary>The server ("ollama"), the tray app ("ollama app") and the model runners, whatever a version calls them.</summary>
    static bool IsOllama(Process p) =>
        p.ProcessName.StartsWith("ollama", StringComparison.OrdinalIgnoreCase) ||
        p.ProcessName.StartsWith("llama", StringComparison.OrdinalIgnoreCase);

    static Dictionary<int, double> OllamaCpuTimes()
    {
        var times = new Dictionary<int, double>();
        foreach (var p in Process.GetProcesses())
            using (p)
                try { if (IsOllama(p)) times[p.Id] = p.TotalProcessorTime.TotalSeconds; }
                catch (Exception) { }  // exited, or not ours to read
        return times;
    }

    static (long OllamaWorkingSet, long OllamaPrivate, long AppWorkingSet) Memory()
    {
        long workingSet = 0, privateBytes = 0, app = 0;
        foreach (var p in Process.GetProcesses())
            using (p)
                try
                {
                    if (IsOllama(p)) { workingSet += p.WorkingSet64; privateBytes += p.PrivateMemorySize64; }
                    else if (p.ProcessName.Equals("PopTranslator", StringComparison.OrdinalIgnoreCase)) app += p.WorkingSet64;
                }
                catch (Exception) { }
        return (workingSet, privateBytes, app);
    }

    public sealed record PhaseStats(string Name, double Seconds, double CpuPercentMean, double CpuPercentMax,
        double OllamaCpuPercentMean, long RamUsedMeanBytes, long RamTotalBytes, long OllamaWorkingSetMaxBytes, long OllamaPrivateMaxBytes);

    /// <summary>Per-phase averages and peaks, for the JSON and the printed table.</summary>
    public static List<PhaseStats> Summarize(IEnumerable<(string Name, long Start, long End)> phases, List<Sample> samples)
    {
        var rows = new List<PhaseStats>();
        foreach (var (name, start, end) in phases)
        {
            var inside = samples.Where(s => s.Ms >= start && s.Ms <= end).ToList();
            if (inside.Count == 0) continue;
            rows.Add(new PhaseStats(name, (end - start) / 1000.0,
                inside.Average(s => s.CpuPercent), inside.Max(s => s.CpuPercent), inside.Average(s => s.OllamaCpuPercent),
                (long)inside.Average(s => s.RamUsedBytes), inside[0].RamTotalBytes,
                inside.Max(s => s.OllamaWorkingSetBytes), inside.Max(s => s.OllamaPrivateBytes)));
        }
        return rows;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);
}
