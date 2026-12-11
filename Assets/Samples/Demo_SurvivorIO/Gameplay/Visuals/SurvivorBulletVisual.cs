using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using GameCore.Abstractions;
using GameCore.Kernel;
using UnityEngine;

namespace GameCore.Demo.SurvivorIO
{
    public sealed class SurvivorBulletVisual : MonoBehaviour, IPoolable
    {
        public Vector3 Velocity;
        public float Life;
        public int Damage;
        public bool IsCrit;
        public int PierceLeft;
        public bool IsFireball;
        public float BlastRadius;
        public bool IsEnemyOrb;
        public uint LastHitGeneration;
        public int SimIndex = -1;
        public Vector3 CachedPos;
        public Transform CachedTransform;
        public bool IsActiveInSim;

        public void OnSpawned()
        {
            if (CachedTransform == null) CachedTransform = transform;
            CachedPos = CachedTransform.position;
            IsActiveInSim = true;
            PierceLeft = 0;
            IsFireball = false;
            BlastRadius = 0f;
            IsEnemyOrb = false;
            IsCrit = false;
            LastHitGeneration = 0;
        }

        public void OnDespawned()
        {
            IsActiveInSim = false;
            Velocity = Vector3.zero;
            Life = 0f;
        }
    }
}
