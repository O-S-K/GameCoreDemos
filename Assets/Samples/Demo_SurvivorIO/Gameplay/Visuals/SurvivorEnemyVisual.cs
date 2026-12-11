using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Kernel;
using UnityEngine;

namespace GameCore.Demo.SurvivorIO
{
    // ===========================
    // DUMB POOLABLE VISUALS (0 Update() methods!)
    // ===========================
    public sealed class SurvivorEnemyVisual : MonoBehaviour, IPoolable
    {
        public EnemyArchetype Archetype;
        public int Hp;
        public int MaxHp;
        public float Speed;
        public bool IsBoss;
        public string BossTitle;
        public float ContactRadius = 0.65f;
        public int ContactDamage = 10;
        public int XpDropValue = 1;
        public byte AiState;
        public float StateTimer;
        public float ActionCooldown;
        public float HitFlashTimer;
        public float SawHitCooldown;
        public Vector3 ChargeDir;
        public Vector3 KnockbackVel;
        public Color BaseColor = Color.red;
        public uint GenerationId;
        public int SimIndex = -1;
        public Vector3 CachedPos;
        public Quaternion CachedRot = Quaternion.identity;
        public Transform CachedTransform;
        public bool IsActiveInSim;
        public SurvivorBossTelegraphVisual ActiveTelegraph;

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

        public void OnSpawned()
        {
            if (CachedTransform == null) CachedTransform = transform;
            CachedPos = CachedTransform.position;
            CachedRot = CachedTransform.rotation;
            IsActiveInSim = true;
            AiState = 0;
            StateTimer = 0f;
            ActionCooldown = 1.2f;
            HitFlashTimer = 0f;
            SawHitCooldown = 0f;
            ChargeDir = Vector3.zero;
            KnockbackVel = Vector3.zero;
            ActiveTelegraph = null;
        }

        public void OnDespawned()
        {
            IsActiveInSim = false;
            Hp = 0;
            ActiveTelegraph = null;
            KnockbackVel = Vector3.zero;
        }
    }
}
