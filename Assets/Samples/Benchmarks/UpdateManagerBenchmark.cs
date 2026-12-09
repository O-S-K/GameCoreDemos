using System;
using System.Collections.Generic;
using System.Diagnostics;
using GameCore.Kernel;
using GameCore.Kernel.Jobs;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Jobs;
using Debug = UnityEngine.Debug;

namespace GameCore.Demos.Benchmarks
{
    // =========================================================================
    // IDENTICAL WORKLOAD ACROSS ALL 3 MODES (Position + Sin Bob + Rotation)
    // =========================================================================

    /// <summary>Mode 1: Standard Unity MonoBehaviour with individual Update().</summary>
    public sealed class BenchStandardUpdater : MonoBehaviour
    {
        public Vector3 BasePos;
        public Vector3 Velocity;
        public float BobAmp = 0.25f;
        public float BobFreq = 3.2f;
        public float SpinDeg = 90f;
        public float Elapsed;

        private void Update()
        {
            float dt = Time.deltaTime;
            Elapsed += dt;
            BasePos += Velocity * dt;
            Vector3 p = BasePos;
            p.y += Mathf.Sin(Elapsed * BobFreq) * BobAmp;
            transform.position = p;
            transform.rotation = transform.rotation * Quaternion.Euler(0f, SpinDeg * dt, 0f);
        }
    }

    /// <summary>Mode 2: ManagedBehaviour registered with TickRunner (ZERO Unity Update() methods).</summary>
    public sealed class BenchManagedUpdater : ManagedBehaviour, ITickable
    {
        public Vector3 BasePos;
        public Vector3 Velocity;
        public float BobAmp = 0.25f;
        public float BobFreq = 3.2f;
        public float SpinDeg = 90f;
        public float Elapsed;

        public void Tick(float dt)
        {
            Elapsed += dt;
            BasePos += Velocity * dt;
            Vector3 p = BasePos;
            p.y += Mathf.Sin(Elapsed * BobFreq) * BobAmp;
            transform.position = p;
            transform.rotation = transform.rotation * Quaternion.Euler(0f, SpinDeg * dt, 0f);
        }
    }

    /// <summary>Mode 3: Multi-threaded IJobParallelForTransform via TransformJobUpdateManager.</summary>
    public struct BenchJobData
    {
        public Vector3 BasePos;
        public Vector3 Velocity;
        public float BobAmp;
        public float BobFreq;
        public float SpinDeg;
        public float Elapsed;
    }

    public struct BenchTransformJob : ITransformDataJob<BenchJobData>
    {
        public NativeArray<BenchJobData> Data;
        public float DeltaTime;

        public void Prepare(NativeArray<BenchJobData> data, float deltaTime)
        {
            Data = data;
            DeltaTime = deltaTime;
        }

        public void Execute(int index, TransformAccess transform)
        {
            BenchJobData d = Data[index];
            d.Elapsed += DeltaTime;
            d.BasePos += d.Velocity * DeltaTime;
            Data[index] = d;

            Vector3 p = d.BasePos;
            p.y += Mathf.Sin(d.Elapsed * d.BobFreq) * d.BobAmp;
            transform.position = p;
            transform.rotation = transform.rotation * Quaternion.Euler(0f, d.SpinDeg * DeltaTime, 0f);
        }
    }

    public sealed class BenchJobUpdater : JobTransformBehaviour<BenchJobData, BenchTransformJob>
    {
        public Vector3 BasePos;
        public Vector3 Velocity;
        public float BobAmp = 0.25f;
        public float BobFreq = 3.2f;
        public float SpinDeg = 90f;

        protected override BenchJobData InitialJobData => new BenchJobData
        {
            BasePos = BasePos,
            Velocity = Velocity,
            BobAmp = BobAmp,
            BobFreq = BobFreq,
            SpinDeg = SpinDeg,
            Elapsed = 0f
        };
    }

    /// <summary>
    /// Live PlayMode Benchmark Runner comparing:
    /// 1) Standard Unity MonoBehaviour.Update()
    /// 2) ManagedBehaviour + TickRunner
    /// 3) JobTransformBehaviour + TransformJobUpdateManager (IJobParallelForTransform)
    /// across identical object counts and identical transform + math workloads.
    /// </summary>
    public sealed class UpdateManagerBenchmark : MonoBehaviour
    {
        public struct ModeResult
        {
            public string ModeName;
            public int ObjectCount;
            public double AvgFrameMs;
            public double MedianFrameMs;
            public double P95FrameMs;
            public double AvgFps;
            public long GcBytesPerFrame;
        }

        public static bool IsRunning { get; private set; }
        public static string LastReport { get; private set; } = string.Empty;
        public static List<ModeResult> LastResults { get; } = new();

        private int _objectCount = 5000;
        private int _warmupFrames = 20;
        private int _measureFrames = 80;

        private int _phase; // 0=Baseline, 1=Standard, 2=Managed, 3=Job, 4=Done
        private int _frameInPhase;
        private GameObject _container;
        private readonly List<double> _frameSamplesMs = new(128);
        private readonly Stopwatch _frameTimer = new();
        private long _gcStart;
        private int _prevVSync;
        private int _prevTargetFps;
        private double _baselineAvgMs;

        public static UpdateManagerBenchmark StartBenchmark(int objectCount = 10000, int warmupFrames = 15, int measureFrames = 60)
        {
            var existing = FindFirstObjectByType<UpdateManagerBenchmark>();
            if (existing != null) Destroy(existing.gameObject);

            var go = new GameObject("[Benchmark] UpdateManagerBenchmark");
            DontDestroyOnLoad(go);
            var bench = go.AddComponent<UpdateManagerBenchmark>();
            bench._objectCount = objectCount;
            bench._warmupFrames = warmupFrames;
            bench._measureFrames = measureFrames;
            bench.Begin();
            return bench;
        }

        private void Begin()
        {
            IsRunning = true;
            LastResults.Clear();
            LastReport = string.Empty;

            _prevVSync = QualitySettings.vSyncCount;
            _prevTargetFps = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            StartPhase(0);
        }

        private void OnDestroy()
        {
            CleanupContainer();
            QualitySettings.vSyncCount = _prevVSync;
            Application.targetFrameRate = _prevTargetFps;
            IsRunning = false;
        }

        private void Update()
        {
            if (_phase < 0 || _phase > 3) return;

            if (_frameInPhase > 0)
            {
                double elapsedMs = _frameTimer.Elapsed.TotalMilliseconds;
                if (_frameInPhase > _warmupFrames)
                {
                    _frameSamplesMs.Add(elapsedMs);
                }
                else if (_frameInPhase == _warmupFrames)
                {
                    _gcStart = GC.GetTotalMemory(false);
                }
            }

            _frameTimer.Restart();
            _frameInPhase++;

            if (_frameInPhase > _warmupFrames + _measureFrames)
            {
                FinishCurrentPhase();
                if (_phase < 3)
                {
                    StartPhase(_phase + 1);
                }
                else
                {
                    FinalizeBenchmark();
                }
            }
        }

        private void StartPhase(int phase)
        {
            CleanupContainer();
            GC.Collect();
            GC.WaitForPendingFinalizers();

            _phase = phase;
            _frameInPhase = 0;
            _frameSamplesMs.Clear();
            _frameTimer.Reset();

            _container = new GameObject($"BenchPhase_{phase}");
            DontDestroyOnLoad(_container);

            if (phase == 0) return; // Baseline empty scene measurement

            // Spawn inactive first so InitialJobData / fields are set BEFORE OnEnable() registers!
            _container.SetActive(false);

            for (int i = 0; i < _objectCount; i++)
            {
                var go = new GameObject();
                go.transform.SetParent(_container.transform, false);
                Vector3 basePos = new Vector3((i % 100) * 1.5f, 0f, (i / 100) * 1.5f);
                Vector3 vel = new Vector3(0.1f, 0f, 0.2f);
                go.transform.position = basePos;

                if (phase == 1)
                {
                    var c = go.AddComponent<BenchStandardUpdater>();
                    c.BasePos = basePos;
                    c.Velocity = vel;
                }
                else if (phase == 2)
                {
                    var c = go.AddComponent<BenchManagedUpdater>();
                    c.BasePos = basePos;
                    c.Velocity = vel;
                }
                else if (phase == 3)
                {
                    var c = go.AddComponent<BenchJobUpdater>();
                    c.BasePos = basePos;
                    c.Velocity = vel;
                }
            }

            _container.SetActive(true);
        }

        private void FinishCurrentPhase()
        {
            long gcEnd = GC.GetTotalMemory(false);
            long gcPerFrame = Math.Max(0L, gcEnd - _gcStart) / Math.Max(1, _frameSamplesMs.Count);

            _frameSamplesMs.Sort();
            double sum = 0;
            for (int i = 0; i < _frameSamplesMs.Count; i++) sum += _frameSamplesMs[i];
            double avg = sum / Math.Max(1, _frameSamplesMs.Count);
            double median = _frameSamplesMs[_frameSamplesMs.Count / 2];
            double p95 = _frameSamplesMs[Mathf.Clamp((int)(_frameSamplesMs.Count * 0.95f), 0, _frameSamplesMs.Count - 1)];

            if (_phase == 0)
            {
                _baselineAvgMs = avg;
                return;
            }

            string name = _phase == 1
                ? "1. Standard MonoBehaviour.Update()"
                : (_phase == 2 ? "2. ManagedBehaviour (Core.Tick)" : "3. JobTransformBehaviour (IJobParallelForTransform)");

            LastResults.Add(new ModeResult
            {
                ModeName = name,
                ObjectCount = _objectCount,
                AvgFrameMs = avg,
                MedianFrameMs = median,
                P95FrameMs = p95,
                AvgFps = avg > 0.001 ? 1000.0 / avg : 0.0,
                GcBytesPerFrame = gcPerFrame
            });
        }

        private void FinalizeBenchmark()
        {
            CleanupContainer();
            QualitySettings.vSyncCount = _prevVSync;
            Application.targetFrameRate = _prevTargetFps;
            _phase = 4;
            IsRunning = false;

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"=== UPDATE MANAGER BENCHMARK ({_objectCount:N0} Active Objects, {_measureFrames} Measured Frames, CPU Cores: {SystemInfo.processorCount}, Baseline Scene: {_baselineAvgMs:0.00} ms) ===");
            foreach (var r in LastResults)
            {
                double netMs = Math.Max(0.0, r.AvgFrameMs - _baselineAvgMs);
                sb.AppendLine($"{r.ModeName,-52} | Total: {r.AvgFrameMs,6:0.00} ms (Net: {netMs,5:0.00} ms) | {r.AvgFps,5:0.0} FPS | Med: {r.MedianFrameMs,5:0.00} ms | P95: {r.P95FrameMs,5:0.00} ms | GC/f: {r.GcBytesPerFrame} B");
            }
            LastReport = sb.ToString();
            Debug.Log(LastReport);
            Destroy(gameObject);
        }

        private void CleanupContainer()
        {
            if (_container != null)
            {
                DestroyImmediate(_container);
                _container = null;
            }
            JobUpdateRegistry.DisposeAll();
        }
    }
}
