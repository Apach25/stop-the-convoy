using Unity.Profiling;
using UnityEngine;

namespace StopConvoy
{
    // Runtime counterpart of the Profiler's "GC Alloc" column: counts frames that allocated managed memory.
    // Enabled with the -perf command-line flag (and in -autoplay runs); logs a line every few seconds.
    public sealed class PerfProbe : MonoBehaviour
    {
        const float Window = 5f;
        ProfilerRecorder gcAlloc, mainThread;
        int frames, allocFrames;
        long allocBytes, maxAlloc;
        float timer;
        bool skipNext;

        public static System.Func<string> Context;   // extra info for the log line (pool sizes etc.)

        void OnEnable()
        {
            gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
        }

        void OnDisable()
        {
            gcAlloc.Dispose();
            mainThread.Dispose();
        }

        void Update()
        {
            if (skipNext) { skipNext = false; return; }   // the log line itself allocates
            long a = gcAlloc.LastValue;
            frames++;
            if (a > 0) { allocFrames++; allocBytes += a; if (a > maxAlloc) maxAlloc = a; }
            timer += Time.unscaledDeltaTime;
            if (timer < Window) return;
            double ms = mainThread.Valid && mainThread.LastValue > 0 ? mainThread.LastValue * 1e-6 : Time.unscaledDeltaTime * 1000;
            Debug.Log($"[Perf] frames={frames} framesWithGC={allocFrames} gcBytes={allocBytes} maxFrameGC={maxAlloc} mainThreadMs={ms:0.00} {Context?.Invoke()}");
            frames = allocFrames = 0;
            allocBytes = maxAlloc = 0;
            timer = 0;
            skipNext = true;
        }
    }
}
