// NOTICE (third-party models and data). This source file is released under the BSD 3-Clause licence of this repository.
// The models and the databases it uses, and the data derived from them, are not part of it: each has its own licence, and some
// restrict use (for example to non-commercial research). Read THIRD-PARTY-NOTICES.md and the Terms of the AccessSources of the AIM.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using Microsoft.ML.OnnxRuntime;

namespace Mpai.Onnx;

// EVERY ONNX MODEL OF AN AIM IS OPENED HERE (the author, 2026/10/06: a server with a
// 16 GB GPU answered more slowly than a desktop with a 4 GB one - nothing but the
// language model used the GPU). A session is opened on the GPU where it can be and on
// the CPU otherwise, and the choice is said once per model:
//
//   MPAI_ONNX_DEVICE = auto  (default) CUDA if this build and this machine have it, else CPU
//                      cuda  CUDA or fail - for a machine that must not run slowly unnoticed
//                      cpu   the CPU, whatever the build
//
// A build has CUDA only with -p:MpaiOnnxGpu=true (Mpai.Onnx.csproj). Operators CUDA does
// not implement run on the CPU within the same session; ONNX Runtime places them itself.
public static class OnnxSessions
{
    private static readonly string Device =
        (Environment.GetEnvironmentVariable("MPAI_ONNX_DEVICE") ?? "auto").Trim().ToLowerInvariant();

    // Once CUDA has been found absent, it is not tried for every further model.
    // MODELS THAT STAY ON THE PROCESSOR (2027-01-02): the file names in MPAI_ONNX_CPU, separated by semicolons. Every other model goes to the graphics card; where the card has to hold a language model, the voice
    // engine and a CAV too, those that take much of it and gain little (the translation: 3.5 GB) leave it the room.
    private static readonly string[] Processor = (Environment.GetEnvironmentVariable("MPAI_ONNX_CPU") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    private static bool OnTheProcessor(string modelPath) => Processor.Contains(Path.GetFileName(modelPath), StringComparer.OrdinalIgnoreCase);

    private static volatile bool cudaAbsent;
    private static readonly ConcurrentDictionary<string, string> said = new(StringComparer.Ordinal);

    public static InferenceSession Create(string modelPath)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var session = CreateOn(modelPath);
        Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} [ONNX] {Path.GetFileName(modelPath)}: loaded in {clock.ElapsedMilliseconds} ms");
        return session;
    }

    private static InferenceSession CreateOn(string modelPath)
    {
        if (Device != "cpu" && !cudaAbsent && !OnTheProcessor(modelPath))
        {
            SessionOptions? options = null;
            try
            {
                options = new SessionOptions();
                // THE GPU MEMORY OF A SESSION (2026-12-18, the user: "look at what runs in the GPU"): on the Thalia server the personal CAV's program held 6.3 GB of the 16 GB card for seven small models
                // (the card was full: 15.9 of 16.3 GB, its use 8%). By default each session's arena grows by doubling and the convolution search tries every algorithm (a workspace for each, a pause at
                // each new input shape). Here the arena grows by what is asked and the algorithm is chosen by heuristic (MPAI_ONNX_CUDA_EXHAUSTIVE=1 restores the search).
                using var cuda = new OrtCUDAProviderOptions();
                cuda.UpdateOptions(new Dictionary<string, string>
                {
                    ["device_id"] = "0", ["arena_extend_strategy"] = "kSameAsRequested",
                    ["cudnn_conv_algo_search"] = Environment.GetEnvironmentVariable("MPAI_ONNX_CUDA_EXHAUSTIVE") == "1" ? "EXHAUSTIVE" : "HEURISTIC"
                });
                options.AppendExecutionProvider_CUDA(cuda);
                var session = new InferenceSession(modelPath, options);
                Say(modelPath, "CUDA");
                return session;
            }
            catch (Exception e) when (Device != "cuda")
            {
                options?.Dispose();
                cudaAbsent = true;
                Say(modelPath, "CPU (CUDA unavailable: " + e.GetBaseException().Message.Split('\n')[0].Trim() + ")");
            }
        }
        else Say(modelPath, "CPU");
        return new InferenceSession(modelPath, CpuOptions());
    }

    // THE THREADS OF A CPU SESSION (2026-12-18): by default a session keeps one thread per logical core and lets them spin between runs. The personal CAV on the Thalia server (18 cores) has several
    // models run many times a second and held 17 threads at full speed all the time - the whole machine slowed down. A session now has a few threads (MPAI_ONNX_THREADS, default a quarter of the
    // cores, 2 to 6) and its idle threads sleep instead of spinning.
    private static SessionOptions CpuOptions()
    {
        var options = new SessionOptions();
        var threads = int.TryParse(Environment.GetEnvironmentVariable("MPAI_ONNX_THREADS"), out var n) && n > 0 ? n : Math.Clamp(Environment.ProcessorCount / 4, 2, 6);
        options.IntraOpNumThreads = threads;
        options.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        return options;
    }

    // ONE SESSION OF A MODEL FOR EVERY AIM THAT HOLDS IT (N-51, 2026-11-27). On the MAS instance every Module Instance has a Controller of its own and so AIMs of its own; an
    // AIM that opened its model with Create loaded it again for every client. Shared gives the session of that model file already open in this process, or opens it; each
    // holder gives it back with Release, and the last one closes it. ONNX Runtime lets several threads Run one session at once. For a model an AIM only Runs (no state in it).
    private sealed class Held
    {
        public required InferenceSession Session;
        public int Holders;
    }

    private static readonly Dictionary<string, Held> shared = new(StringComparer.Ordinal);

    // THE SAME MODEL IN ANOTHER FILE IS THE SAME MODEL (2026-11-27). Apps that use one model often have it in a folder of their own (the copies in AIF\Access\view): at the
    // start of the MAS instance glintr100 was loaded three times, ECAPA four, w2v2-emotion twice. A model is therefore known by what it is - the SHA-256 of the model file
    // and of its external data files beside it (name.data, name.onnx.data, name_data) - not by where it is. Each file is read for this once while it is unchanged.
    private static readonly ConcurrentDictionary<string, string> fingerprints = new(StringComparer.OrdinalIgnoreCase);

    private static string KeyOf(string modelPath)
    {
        var file = new FileInfo(Path.GetFullPath(modelPath));
        var stamp = $"{file.FullName}|{file.Length}|{file.LastWriteTimeUtc.Ticks}";
        return fingerprints.GetOrAdd(stamp, _ =>
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            var parts = new List<string> { file.FullName };
            var stem = Path.GetFileNameWithoutExtension(file.Name);
            foreach (var data in new[] { file.Name + ".data", stem + ".data", file.Name + "_data", stem + "_data" })
            {
                var p = Path.Combine(file.DirectoryName!, data);
                if (File.Exists(p) && !parts.Contains(p, StringComparer.OrdinalIgnoreCase)) parts.Add(p);
            }
            var all = new System.Text.StringBuilder();
            foreach (var p in parts)
            {
                using var s = File.OpenRead(p);
                all.Append(Path.GetFileName(p) == file.Name ? "model:" : "data:").Append(Convert.ToHexString(sha.ComputeHash(s))).Append(';');
            }
            return all.ToString();
        });
    }

    public static InferenceSession Shared(string modelPath)
    {
        var key = KeyOf(modelPath);
        lock (shared)
        {
            if (!shared.TryGetValue(key, out var held))
                shared[key] = held = new Held { Session = Create(modelPath) };
            held.Holders++;
            return held.Session;
        }
    }

    public static void Release(InferenceSession session)
    {
        lock (shared)
        {
            foreach (var (key, held) in shared)
            {
                if (!ReferenceEquals(held.Session, session)) continue;
                if (--held.Holders == 0)
                {
                    shared.Remove(key);
                    session.Dispose();
                }
                return;
            }
        }
        session.Dispose();      // not a shared session: it is the holder's own
    }

    // How many AIMs hold the shared session of this model file (0: none is open); for the tests.
    public static int HoldersOf(string modelPath)
    {
        var key = KeyOf(modelPath);
        lock (shared) return shared.TryGetValue(key, out var held) ? held.Holders : 0;
    }

    private static void Say(string modelPath, string device)
    {
        if (said.TryAdd(modelPath, device))
            Console.WriteLine($"[ONNX] {Path.GetFileName(modelPath)}: {device}");
    }
}
