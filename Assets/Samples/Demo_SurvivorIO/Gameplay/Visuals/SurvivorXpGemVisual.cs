using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Kernel;
using GameCore.Kernel.Jobs;
using UnityEngine;

namespace GameCore.Demo.SurvivorIO
{
    public sealed class SurvivorXpGemVisual : MonoBehaviour, IPoolable
    {
        public int Value = 1;
        public int Tier; // 0 = Green(1), 1 = Blue(5), 2 = Gold(15)
        public bool IsMagnetized;
        public float MagnetSpeed;
        public float BobPhase;
        public int SimIndex = -1;
        public Vector3 CachedPos;
        public Transform CachedTransform;
        public bool IsActiveInSim;

        private JobBobAndSpinner _jobBob;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private Color _lastTint;
        private bool _hasLastTint;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public void SetTint(Color color)
        {
            if (_hasLastTint && _lastTint == color) return;
            if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();
            if (_renderer == null) return;
            _hasLastTint = true;
            _lastTint = color;
            _mpb ??= new MaterialPropertyBlock();
            _mpb.SetColor(ColorId, color);
            _mpb.SetColor(BaseColorId, color);
            _renderer.SetPropertyBlock(_mpb);
        }

        public void SetJobBobActive(bool active, Vector3 basePos)
        {
            if (_jobBob == null)
                _jobBob = GetComponent<JobBobAndSpinner>() ?? gameObject.AddComponent<JobBobAndSpinner>();

            if (_jobBob.enabled != active)
                _jobBob.enabled = active;

            if (active)
                _jobBob.Configure(bobAmplitude: 0.12f, bobFrequency: 3.5f, spinSpeedDeg: 90f, basePosition: basePos);
        }

        public void OnSpawned()
        {
            if (CachedTransform == null) CachedTransform = transform;
            CachedPos = CachedTransform.position;
            IsActiveInSim = true;
            Value = 1;
            Tier = 0;
            IsMagnetized = false;
            MagnetSpeed = 14f;
            BobPhase = UnityEngine.Random.Range(0f, 6.28f);
        }

        public void OnDespawned()
        {
            IsActiveInSim = false;
            IsMagnetized = false;
            if (_jobBob != null) _jobBob.enabled = false;
        }
    }
}
