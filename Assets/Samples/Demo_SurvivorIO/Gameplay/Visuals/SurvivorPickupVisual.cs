using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Kernel;
using GameCore.Kernel.Jobs;
using UnityEngine;

namespace GameCore.Demo.SurvivorIO
{
    public sealed class SurvivorPickupVisual : MonoBehaviour, IPoolable
    {
        public FieldPickupType PickupType;
        public int Value;
        public float BobPhase;
        public bool IsBeingPulled;

        private JobBobAndSpinner _jobBob;
        private Renderer _renderer;
        private MaterialPropertyBlock _mpb;
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public void SetTint(Color color)
        {
            if (_renderer == null) _renderer = GetComponentInChildren<Renderer>();
            if (_renderer == null) return;
            _mpb ??= new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_mpb);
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
                _jobBob.Configure(bobAmplitude: 0.16f, bobFrequency: 4.0f, spinSpeedDeg: 120f, basePosition: basePos);
        }

        public void OnSpawned()
        {
            IsBeingPulled = false;
            BobPhase = UnityEngine.Random.Range(0f, 6.28f);
        }

        public void OnDespawned()
        {
            IsBeingPulled = false;
            if (_jobBob != null) _jobBob.enabled = false;
        }
    }
}
