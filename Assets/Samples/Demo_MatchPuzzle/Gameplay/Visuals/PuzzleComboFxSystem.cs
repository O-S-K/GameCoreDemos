using System;
using UnityEngine;
using UnityEngine.UI;

namespace GameCore.Demo.MatchPuzzle
{
    /// <summary>
    /// Ultra-fast 0-GC UI-Canvas Combo FX Engine for Demo3_MatchPuzzle:
    /// - Lives on its own isolated nested Sub-Canvas (zero parent HUD/Board Canvas rebuilds)
    /// - Packs Glow Dot, Fire Spark, Shockwave Ring, and Plasma/Lightning Streak into ONE 256x64 procedural atlas -> 1 single UI Draw Call!
    /// - Drives up to 220 sparks/embers, 64 jagged lightning segments, 28 shockwave/fireball rings, 16 row/col plasma beams,
    ///   plus full-board flash and border fire aura inside ONE flat Tick() loop (0 MonoBehaviour.Update(), 0 bytes GC during blasts).
    /// </summary>
    public sealed class PuzzleComboFxSystem : IDisposable
    {
        private const int MaxSparks = 220;
        private const int MaxRings = 28;
        private const int MaxBeams = 16;
        private const int MaxLightningSegs = 64;

        private struct SparkSlot
        {
            public bool Active;
            public RectTransform Rect;
            public Image Img;
            public CanvasRenderer Cr;
            public Vector2 Pos;
            public Vector2 Vel;
            public float Age;
            public float Life;
            public float Size;
            public float Gravity;
            public float Drag;
            public float Stretch;
            public Color StartColor;
            public Color EndColor;
        }

        private struct RingSlot
        {
            public bool Active;
            public RectTransform Rect;
            public Image Img;
            public CanvasRenderer Cr;
            public float Age;
            public float Life;
            public float StartSize;
            public float EndSize;
            public Color Color;
        }

        private struct BeamSlot
        {
            public bool Active;
            public RectTransform Rect;
            public Image Img;
            public CanvasRenderer Cr;
            public float Age;
            public float Life;
            public float Length;
            public float Thickness;
            public bool Horizontal;
            public Color Color;
        }

        private struct LightningSegSlot
        {
            public bool Active;
            public RectTransform Rect;
            public Image Img;
            public CanvasRenderer Cr;
            public float Age;
            public float Life;
            public float Thickness;
            public Color Color;
        }

        private readonly RectTransform _root;
        private readonly SparkSlot[] _sparks = new SparkSlot[MaxSparks];
        private readonly RingSlot[] _rings = new RingSlot[MaxRings];
        private readonly BeamSlot[] _beams = new BeamSlot[MaxBeams];
        private readonly LightningSegSlot[] _lightning = new LightningSegSlot[MaxLightningSegs];

        private int _sparkCursor;
        private int _ringCursor;
        private int _beamCursor;
        private int _lightningCursor;

        // Full-board impact flash & fiery border aura (all sharing the SAME single atlas texture!)
        private Image _flashOverlay;
        private CanvasRenderer _flashCr;
        private float _flashAlpha;
        private Color _flashColor = Color.white;

        private readonly Image[] _borderEdges = new Image[4];
        private readonly CanvasRenderer[] _borderCrs = new CanvasRenderer[4];
        private float _heatIntensity;
        private float _targetHeat;
        private float _emberTimer;
        private float _clock;

        private Texture2D _atlasTex;
        private Sprite _dotSprite;
        private Sprite _sparkSprite;
        private Sprite _ringSprite;
        private Sprite _beamSprite;
        private bool _disposed;

        public int ActiveSparkCount { get; private set; }
        public int ActiveRingCount { get; private set; }
        public int ActiveBeamCount { get; private set; }
        public int ActiveLightningCount { get; private set; }
        public int TotalActiveFx => ActiveSparkCount + ActiveRingCount + ActiveBeamCount + ActiveLightningCount;
        public float CurrentHeat => _heatIntensity;

        public PuzzleComboFxSystem(RectTransform fxRoot)
        {
            _root = fxRoot ?? throw new ArgumentNullException(nameof(fxRoot));
            BuildSharedAtlas();
            BuildOverlays();
            PreallocatePools();
        }

        // ===========================
        // PUBLIC HIGH-IMPACT FX TRIGGERS
        // ===========================
        public void SetComboHeat(int comboLevel)
        {
            _targetHeat = comboLevel <= 1 ? 0f : Mathf.Clamp01((comboLevel - 1) * 0.34f);
            if (_targetHeat > _heatIntensity)
                _heatIntensity = Mathf.Max(_heatIntensity, _targetHeat);
        }

        public void CoolDownHeat()
        {
            _targetHeat = 0f;
        }

        /// <summary>Spawns fiery sparks + glowing core burst at a cleared gem's anchored position.</summary>
        public void EmitGemBurst(Vector2 pos, Color gemColor, int comboLevel, bool isBigSpecial)
        {
            if (_disposed) return;

            int sparkCount = Mathf.Clamp(7 + comboLevel * 4 + (isBigSpecial ? 8 : 0), 7, 26);
            Color hotCore = Color.Lerp(gemColor, Color.white, 0.72f);
            Color fieryEnd = comboLevel >= 2
                ? new Color(1f, 0.32f, 0.05f, 1f)
                : Color.Lerp(gemColor, new Color(1f, 0.78f, 0.25f, 1f), 0.45f);

            // Core pop glow
            SpawnRing(pos, 26f, isBigSpecial ? 170f : (105f + comboLevel * 18f), 0.24f, hotCore, filledGlow: true);
            if (comboLevel >= 2 || isBigSpecial)
            {
                SpawnRing(pos, 32f, isBigSpecial ? 240f : (145f + comboLevel * 28f), 0.32f,
                    comboLevel >= 3 ? new Color(1f, 0.52f, 0.10f, 1f) : gemColor, filledGlow: false);
            }

            float speedBase = 240f + comboLevel * 75f + (isBigSpecial ? 140f : 0f);
            for (int i = 0; i < sparkCount; i++)
            {
                float angle = (6.283185f * i / sparkCount) + UnityEngine.Random.Range(-0.22f, 0.22f);
                float spd = speedBase * UnityEngine.Random.Range(0.45f, 1.35f);
                Vector2 vel = new Vector2(Mathf.Cos(angle) * spd, Mathf.Sin(angle) * spd + (comboLevel >= 2 ? 90f : 35f));

                bool isEmber = comboLevel >= 2 && (i & 3) == 0;
                Color cStart = isEmber ? new Color(1f, 0.96f, 0.62f, 1f) : hotCore;
                Color cEnd = isEmber ? new Color(1f, 0.18f, 0.02f, 1f) : fieryEnd;
                float size = isEmber ? UnityEngine.Random.Range(14f, 24f) : UnityEngine.Random.Range(10f, 20f);
                float life = UnityEngine.Random.Range(0.28f, 0.56f) + comboLevel * 0.04f;

                SpawnSpark(pos, vel, size, life, gravity: isEmber ? -240f : 520f, drag: 2.6f, stretch: isEmber ? 1.8f : 2.8f, cStart, cEnd);
            }
        }

        /// <summary>Fires a blazing plasma laser across a full row or column (StripedH / StripedV).</summary>
        public void EmitPlasmaBeam(Vector2 centerPos, bool horizontal, float boardSpan, Color color)
        {
            if (_disposed) return;

            // Outer fiery aura beam + hot white core beam
            SpawnBeam(centerPos, horizontal, boardSpan, 56f, 0.28f, color);
            SpawnBeam(centerPos, horizontal, boardSpan, 20f, 0.22f, new Color(1f, 0.98f, 0.88f, 1f));

            // Spray sizzling sparks along the beam path
            const int samples = 14;
            float half = boardSpan * 0.46f;
            for (int i = 0; i < samples; i++)
            {
                float t = (i / (float)(samples - 1)) * 2f - 1f;
                Vector2 p = horizontal
                    ? new Vector2(centerPos.x + t * half, centerPos.y)
                    : new Vector2(centerPos.x, centerPos.y + t * half);

                float perp = UnityEngine.Random.Range(-320f, 320f);
                Vector2 vel = horizontal
                    ? new Vector2(t * 140f, perp)
                    : new Vector2(perp, t * 140f);
                SpawnSpark(p, vel, UnityEngine.Random.Range(11f, 18f), UnityEngine.Random.Range(0.24f, 0.44f),
                    gravity: 220f, drag: 3.0f, stretch: 3.2f, Color.white, color);
            }

            TriggerFlash(color, 0.16f);
        }

        /// <summary>Fires a jagged electric lightning arc between two board positions with impact sparks.</summary>
        public void EmitLightningArc(Vector2 from, Vector2 to, Color color, float thickness = 11f, float duration = 0.24f)
        {
            if (_disposed) return;

            Vector2 delta = to - from;
            float dist = delta.magnitude;
            if (dist < 4f) return;

            int segs = Mathf.Clamp(Mathf.RoundToInt(dist / 78f), 3, 7);
            Vector2 dir = delta / dist;
            Vector2 perp = new Vector2(-dir.y, dir.x);

            Vector2 prev = from;
            for (int i = 1; i <= segs; i++)
            {
                float u = i / (float)segs;
                Vector2 next = Vector2.Lerp(from, to, u);
                if (i < segs)
                    next += perp * UnityEngine.Random.Range(-28f, 28f);

                // Outer colored electric glow + hot white core
                SpawnLightningSegment(prev, next, thickness * 1.9f, duration, color);
                SpawnLightningSegment(prev, next, thickness * 0.65f, duration * 0.85f, new Color(0.95f, 0.99f, 1f, 1f));
                prev = next;
            }

            // Impact electric ring + sparks at target
            SpawnRing(to, 20f, 130f, 0.22f, color, filledGlow: false);
            for (int k = 0; k < 6; k++)
            {
                float a = UnityEngine.Random.Range(0f, 6.283185f);
                float spd = UnityEngine.Random.Range(220f, 520f);
                SpawnSpark(to, new Vector2(Mathf.Cos(a) * spd, Mathf.Sin(a) * spd),
                    UnityEngine.Random.Range(10f, 16f), 0.28f, 120f, 3.5f, 3.6f, Color.white, color);
            }
        }

        /// <summary>Detonates a massive multi-ring fiery + electric board-wide shockwave explosion!</summary>
        public void EmitMegaBoardBlast(Vector2 epicenter, int intensityTier)
        {
            if (_disposed) return;

            float scale = 1f + Mathf.Clamp(intensityTier, 1, 5) * 0.22f;
            // Triple layered shockwave: white-hot core -> fiery orange blast -> electric cyan/violet outer wave
            SpawnRing(epicenter, 48f, 520f * scale, 0.30f, new Color(1f, 0.98f, 0.86f, 1f), filledGlow: true);
            SpawnRing(epicenter, 60f, 760f * scale, 0.44f, new Color(1f, 0.44f, 0.08f, 1f), filledGlow: false);
            SpawnRing(epicenter, 90f, 960f * scale, 0.56f, new Color(0.32f, 0.90f, 1f, 1f), filledGlow: false);

            // Radial eruption of fire sparks & glowing embers
            int burstSparks = Mathf.Clamp(32 + intensityTier * 14, 36, 86);
            for (int i = 0; i < burstSparks; i++)
            {
                float angle = (6.283185f * i / burstSparks) + UnityEngine.Random.Range(-0.12f, 0.12f);
                float spd = UnityEngine.Random.Range(320f, 960f) * scale * 0.85f;
                Vector2 vel = new Vector2(Mathf.Cos(angle) * spd, Mathf.Sin(angle) * spd);
                bool electric = (i % 3 == 0);
                Color cStart = electric ? new Color(0.88f, 0.98f, 1f, 1f) : new Color(1f, 0.96f, 0.58f, 1f);
                Color cEnd = electric ? new Color(0.24f, 0.72f, 1f, 1f) : new Color(1f, 0.18f, 0.04f, 1f);
                SpawnSpark(epicenter, vel, UnityEngine.Random.Range(14f, 26f), UnityEngine.Random.Range(0.38f, 0.74f),
                    gravity: electric ? 60f : 380f, drag: 2.1f, stretch: 3.4f, cStart, cEnd);
            }

            // Crackling radial lightning bolts from epicenter outward across the board!
            int boltCount = Mathf.Clamp(3 + intensityTier, 4, 8);
            for (int b = 0; b < boltCount; b++)
            {
                float a = (6.283185f * b / boltCount) + UnityEngine.Random.Range(-0.3f, 0.3f);
                float r = UnityEngine.Random.Range(240f, 440f);
                Vector2 end = epicenter + new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                Color boltColor = (b & 1) == 0 ? new Color(0.35f, 0.92f, 1f, 1f) : new Color(1f, 0.78f, 0.22f, 1f);
                EmitLightningArc(epicenter, end, boltColor, thickness: 13f, duration: 0.28f);
            }

            TriggerFlash(intensityTier >= 3 ? new Color(1f, 0.86f, 0.52f, 1f) : new Color(1f, 0.95f, 0.82f, 1f),
                Mathf.Clamp(0.24f + intensityTier * 0.06f, 0.24f, 0.48f));
        }

        public void TriggerFlash(Color color, float alpha)
        {
            if (_flashOverlay == null) return;
            _flashColor = color;
            _flashAlpha = Mathf.Max(_flashAlpha, Mathf.Clamp01(alpha));
            if (!_flashOverlay.enabled) _flashOverlay.enabled = true;
            _flashCr.SetColor(new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flashAlpha));
        }

        // ===========================
        // SINGLE CENTRALIZED 0-GC TICK
        // ===========================
        public void Tick(float dt)
        {
            if (_disposed) return;
            float clampedDt = Mathf.Min(dt, 0.05f);
            _clock += clampedDt;

            // 1. Update full-board impact flash
            if (_flashAlpha > 0.002f && _flashOverlay != null)
            {
                _flashAlpha = Mathf.Max(0f, _flashAlpha - clampedDt * 2.4f);
                if (_flashAlpha <= 0.002f)
                {
                    _flashAlpha = 0f;
                    _flashOverlay.enabled = false;
                }
                else
                {
                    _flashCr.SetColor(new Color(_flashColor.r, _flashColor.g, _flashColor.b, _flashAlpha));
                }
            }

            // 2. Update fiery combo border aura + ambient rising fire embers
            float heatSpeed = _targetHeat > _heatIntensity ? 6.5f : 1.6f;
            _heatIntensity = Mathf.MoveTowards(_heatIntensity, _targetHeat, clampedDt * heatSpeed);
            UpdateBorderFireAura(clampedDt);

            // 3. Update Sparks & Fire Embers
            int activeSparks = 0;
            for (int i = 0; i < MaxSparks; i++)
            {
                if (!_sparks[i].Active) continue;
                ref var s = ref _sparks[i];
                s.Age += clampedDt;
                if (s.Age >= s.Life)
                {
                    s.Active = false;
                    s.Img.enabled = false;
                    continue;
                }

                activeSparks++;
                float u = s.Age / s.Life;
                float damp = Mathf.Max(0f, 1f - s.Drag * clampedDt);
                s.Vel.x *= damp;
                s.Vel.y = (s.Vel.y - s.Gravity * clampedDt) * damp;
                s.Pos += s.Vel * clampedDt;

                s.Rect.anchoredPosition = s.Pos;

                // Velocity-aligned streak stretch
                float speed = s.Vel.magnitude;
                if (speed > 20f)
                {
                    float angle = Mathf.Atan2(s.Vel.y, s.Vel.x) * Mathf.Rad2Deg;
                    s.Rect.localRotation = Quaternion.Euler(0f, 0f, angle);
                }

                float shrink = 1f - u * u;
                float len = s.Size * (1f + Mathf.Min(s.Stretch, speed * 0.0045f)) * (0.4f + 0.6f * shrink);
                float wid = s.Size * (0.45f + 0.55f * shrink);
                s.Rect.sizeDelta = new Vector2(len, wid);

                Color c = Color.Lerp(s.StartColor, s.EndColor, u);
                c.a = u < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.65f) / 0.35f);
                s.Cr.SetColor(c);
            }
            ActiveSparkCount = activeSparks;

            // 4. Update Shockwave Rings & Fireballs
            int activeRings = 0;
            for (int i = 0; i < MaxRings; i++)
            {
                if (!_rings[i].Active) continue;
                ref var r = ref _rings[i];
                r.Age += clampedDt;
                if (r.Age >= r.Life)
                {
                    r.Active = false;
                    r.Img.enabled = false;
                    continue;
                }

                activeRings++;
                float u = r.Age / r.Life;
                float ease = 1f - (1f - u) * (1f - u) * (1f - u);
                float sz = Mathf.Lerp(r.StartSize, r.EndSize, ease);
                r.Rect.sizeDelta = new Vector2(sz, sz);

                Color c = r.Color;
                c.a = (1f - u) * (1f - u * 0.45f);
                r.Cr.SetColor(c);
            }
            ActiveRingCount = activeRings;

            // 5. Update Row/Col Plasma Beams
            int activeBeams = 0;
            for (int i = 0; i < MaxBeams; i++)
            {
                if (!_beams[i].Active) continue;
                ref var b = ref _beams[i];
                b.Age += clampedDt;
                if (b.Age >= b.Life)
                {
                    b.Active = false;
                    b.Img.enabled = false;
                    continue;
                }

                activeBeams++;
                float u = b.Age / b.Life;
                float pulse = u < 0.22f ? Mathf.Lerp(0.35f, 1.25f, u / 0.22f) : Mathf.Lerp(1.25f, 0.08f, (u - 0.22f) / 0.78f);
                float thick = b.Thickness * pulse;
                b.Rect.sizeDelta = b.Horizontal ? new Vector2(b.Length, thick) : new Vector2(thick, b.Length);

                Color c = b.Color;
                c.a = u < 0.3f ? 1f : Mathf.Lerp(1f, 0f, (u - 0.3f) / 0.7f);
                b.Cr.SetColor(c);
            }
            ActiveBeamCount = activeBeams;

            // 6. Update Jagged Lightning Segments (with electric flicker!)
            int activeLightning = 0;
            for (int i = 0; i < MaxLightningSegs; i++)
            {
                if (!_lightning[i].Active) continue;
                ref var l = ref _lightning[i];
                l.Age += clampedDt;
                if (l.Age >= l.Life)
                {
                    l.Active = false;
                    l.Img.enabled = false;
                    continue;
                }

                activeLightning++;
                float u = l.Age / l.Life;
                float flicker = ((int)(_clock * 45f + i) & 1) == 0 ? 1f : 0.62f;
                Color c = l.Color;
                c.a = (1f - u) * flicker;
                l.Cr.SetColor(c);
            }
            ActiveLightningCount = activeLightning;
        }

        private void UpdateBorderFireAura(float dt)
        {
            bool show = _heatIntensity > 0.01f;
            float flicker = 0.78f + 0.22f * Mathf.Sin(_clock * 22f);
            Color fireCol = Color.Lerp(new Color(1f, 0.52f, 0.08f, 1f), new Color(1f, 0.20f, 0.06f, 1f), 0.5f + 0.5f * Mathf.Sin(_clock * 14f));
            fireCol.a = _heatIntensity * 0.72f * flicker;

            for (int i = 0; i < 4; i++)
            {
                if (_borderEdges[i] == null) continue;
                if (_borderEdges[i].enabled != show) _borderEdges[i].enabled = show;
                if (show) _borderCrs[i].SetColor(fireCol);
            }

            if (!show) return;

            _emberTimer -= dt;
            float interval = Mathf.Lerp(0.08f, 0.018f, _heatIntensity);
            if (_emberTimer <= 0f)
            {
                _emberTimer = interval;
                Rect rect = _root.rect;
                float hw = rect.width * 0.48f;
                float hh = rect.height * 0.48f;
                int edge = UnityEngine.Random.Range(0, 4);
                Vector2 pos = edge switch
                {
                    0 => new Vector2(UnityEngine.Random.Range(-hw, hw), -hh), // bottom
                    1 => new Vector2(UnityEngine.Random.Range(-hw, hw), hh),  // top
                    2 => new Vector2(-hw, UnityEngine.Random.Range(-hh, hh)), // left
                    _ => new Vector2(hw, UnityEngine.Random.Range(-hh, hh))   // right
                };
                Vector2 vel = new Vector2(UnityEngine.Random.Range(-70f, 70f), UnityEngine.Random.Range(140f, 340f));
                SpawnSpark(pos, vel, UnityEngine.Random.Range(12f, 22f), UnityEngine.Random.Range(0.42f, 0.75f),
                    gravity: -180f, drag: 1.4f, stretch: 1.5f,
                    new Color(1f, 0.94f, 0.42f, 1f), new Color(1f, 0.16f, 0.02f, 1f));
            }
        }

        // ===========================
        // RING-BUFFER POOL SPAWNERS (0 ALLOC)
        // ===========================
        private void SpawnSpark(Vector2 pos, Vector2 vel, float size, float life, float gravity, float drag, float stretch, Color startCol, Color endCol)
        {
            int idx = _sparkCursor;
            _sparkCursor = (_sparkCursor + 1) % MaxSparks;
            ref var s = ref _sparks[idx];
            s.Active = true;
            s.Pos = pos;
            s.Vel = vel;
            s.Age = 0f;
            s.Life = Mathf.Max(0.05f, life);
            s.Size = size;
            s.Gravity = gravity;
            s.Drag = drag;
            s.Stretch = stretch;
            s.StartColor = startCol;
            s.EndColor = endCol;
            s.Rect.anchoredPosition = pos;
            s.Rect.sizeDelta = new Vector2(size, size);
            s.Img.enabled = true;
            s.Cr.SetColor(startCol);
        }

        private void SpawnRing(Vector2 pos, float startSize, float endSize, float life, Color color, bool filledGlow)
        {
            int idx = _ringCursor;
            _ringCursor = (_ringCursor + 1) % MaxRings;
            ref var r = ref _rings[idx];
            r.Active = true;
            r.Age = 0f;
            r.Life = Mathf.Max(0.05f, life);
            r.StartSize = startSize;
            r.EndSize = endSize;
            r.Color = color;
            r.Img.sprite = filledGlow ? _dotSprite : _ringSprite;
            r.Rect.anchoredPosition = pos;
            r.Rect.sizeDelta = new Vector2(startSize, startSize);
            r.Img.enabled = true;
            r.Cr.SetColor(color);
        }

        private void SpawnBeam(Vector2 pos, bool horizontal, float length, float thickness, float life, Color color)
        {
            int idx = _beamCursor;
            _beamCursor = (_beamCursor + 1) % MaxBeams;
            ref var b = ref _beams[idx];
            b.Active = true;
            b.Age = 0f;
            b.Life = Mathf.Max(0.05f, life);
            b.Length = length;
            b.Thickness = thickness;
            b.Horizontal = horizontal;
            b.Color = color;
            b.Rect.anchoredPosition = pos;
            b.Rect.localRotation = Quaternion.identity;
            b.Rect.sizeDelta = horizontal ? new Vector2(length, thickness) : new Vector2(thickness, length);
            b.Img.enabled = true;
            b.Cr.SetColor(color);
        }

        private void SpawnLightningSegment(Vector2 a, Vector2 b, float thickness, float life, Color color)
        {
            int idx = _lightningCursor;
            _lightningCursor = (_lightningCursor + 1) % MaxLightningSegs;
            ref var l = ref _lightning[idx];
            Vector2 d = b - a;
            float len = d.magnitude;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

            l.Active = true;
            l.Age = 0f;
            l.Life = Mathf.Max(0.05f, life);
            l.Thickness = thickness;
            l.Color = color;
            l.Rect.anchoredPosition = (a + b) * 0.5f;
            l.Rect.localRotation = Quaternion.Euler(0f, 0f, angle);
            l.Rect.sizeDelta = new Vector2(len + thickness * 0.45f, thickness);
            l.Img.enabled = true;
            l.Cr.SetColor(color);
        }

        // ===========================
        // ONE-TIME PROCEDURAL ATLAS & POOL BUILDER
        // ===========================
        private void BuildSharedAtlas()
        {
            // 256x64 single texture split into 4 x (64x64) sprites:
            // [0] Soft Radial Glow Dot | [1] Sharp Diamond Spark | [2] Shockwave Ring | [3] Bright Laser/Lightning Beam Core
            const int tile = 64;
            const int w = tile * 4;
            const int h = tile;

            _atlasTex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = "PuzzleComboFxAtlas",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[w * h];
            float half = (tile - 1) * 0.5f;

            for (int y = 0; y < h; y++)
            {
                float ny = (y - half) / half; // -1..1
                for (int x = 0; x < tile; x++)
                {
                    float nx = (x - half) / half; // -1..1
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    // 0: Soft Glow Dot
                    float dotA = Mathf.Clamp01(1f - dist);
                    dotA = dotA * dotA;
                    pixels[y * w + x] = new Color(1f, 1f, 1f, dotA);

                    // 1: Sharp Star/Diamond Spark
                    float diamond = Mathf.Abs(nx) * 0.7f + Mathf.Abs(ny) * 1.25f;
                    float sparkA = Mathf.Clamp01(1f - diamond);
                    sparkA = Mathf.Pow(sparkA, 1.35f);
                    pixels[y * w + tile + x] = new Color(1f, 1f, 1f, sparkA);

                    // 2: Shockwave Ring (crisp glowing ring at radius 0.78)
                    float ringDist = Mathf.Abs(dist - 0.78f);
                    float ringA = Mathf.Clamp01(1f - ringDist / 0.20f);
                    ringA = ringA * ringA;
                    pixels[y * w + tile * 2 + x] = new Color(1f, 1f, 1f, ringA);

                    // 3: Plasma / Lightning Streak (bright center band horizontally, soft top/bottom edges)
                    float edgeFadeX = Mathf.Clamp01((1f - Mathf.Abs(nx)) * 4.5f);
                    float coreY = Mathf.Clamp01(1f - Mathf.Abs(ny));
                    float beamA = edgeFadeX * (coreY * coreY);
                    pixels[y * w + tile * 3 + x] = new Color(1f, 1f, 1f, beamA);
                }
            }

            _atlasTex.SetPixels(pixels);
            _atlasTex.Apply(false, makeNoLongerReadable: true);

            _dotSprite = Sprite.Create(_atlasTex, new Rect(0, 0, tile, tile), new Vector2(0.5f, 0.5f), 100f);
            _sparkSprite = Sprite.Create(_atlasTex, new Rect(tile, 0, tile, tile), new Vector2(0.5f, 0.5f), 100f);
            _ringSprite = Sprite.Create(_atlasTex, new Rect(tile * 2, 0, tile, tile), new Vector2(0.5f, 0.5f), 100f);
            _beamSprite = Sprite.Create(_atlasTex, new Rect(tile * 3, 0, tile, tile), new Vector2(0.5f, 0.5f), 100f);
        }

        private void BuildOverlays()
        {
            // Fiery border glow edges (4 thin strips around board frame)
            Vector2[] mins = { new(0f, 0f), new(0f, 1f), new(0f, 0f), new(1f, 0f) };
            Vector2[] maxs = { new(1f, 0f), new(1f, 1f), new(0f, 1f), new(1f, 1f) };
            Vector2[] pivs = { new(0.5f, 0f), new(0.5f, 1f), new(0f, 0.5f), new(1f, 0.5f) };
            Vector2[] sizes = { new(0f, 26f), new(0f, 26f), new(26f, 0f), new(26f, 0f) };

            for (int i = 0; i < 4; i++)
            {
                var go = new GameObject($"FireEdge_{i}");
                go.transform.SetParent(_root, false);
                var rt = go.AddComponent<RectTransform>();
                rt.anchorMin = mins[i];
                rt.anchorMax = maxs[i];
                rt.pivot = pivs[i];
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = sizes[i];

                var img = go.AddComponent<Image>();
                img.sprite = _beamSprite;
                img.raycastTarget = false;
                img.enabled = false;
                _borderEdges[i] = img;
                _borderCrs[i] = img.canvasRenderer;
            }

            // Full-board impact flash overlay
            var flashGo = new GameObject("ImpactFlash");
            flashGo.transform.SetParent(_root, false);
            var flashRt = flashGo.AddComponent<RectTransform>();
            flashRt.anchorMin = Vector2.zero;
            flashRt.anchorMax = Vector2.one;
            flashRt.offsetMin = Vector2.zero;
            flashRt.offsetMax = Vector2.zero;
            _flashOverlay = flashGo.AddComponent<Image>();
            _flashOverlay.sprite = _dotSprite;
            _flashOverlay.raycastTarget = false;
            _flashOverlay.enabled = false;
            _flashCr = _flashOverlay.canvasRenderer;
        }

        private void PreallocatePools()
        {
            for (int i = 0; i < MaxRings; i++)
            {
                CreateFxImage($"Ring_{i}", _ringSprite, out var rt, out var img);
                _rings[i] = new RingSlot { Rect = rt, Img = img, Cr = img.canvasRenderer };
            }
            for (int i = 0; i < MaxBeams; i++)
            {
                CreateFxImage($"Beam_{i}", _beamSprite, out var rt, out var img);
                _beams[i] = new BeamSlot { Rect = rt, Img = img, Cr = img.canvasRenderer };
            }
            for (int i = 0; i < MaxLightningSegs; i++)
            {
                CreateFxImage($"Bolt_{i}", _beamSprite, out var rt, out var img);
                _lightning[i] = new LightningSegSlot { Rect = rt, Img = img, Cr = img.canvasRenderer };
            }
            for (int i = 0; i < MaxSparks; i++)
            {
                CreateFxImage($"Spark_{i}", _sparkSprite, out var rt, out var img);
                _sparks[i] = new SparkSlot { Rect = rt, Img = img, Cr = img.canvasRenderer };
            }
        }

        private void CreateFxImage(string name, Sprite sprite, out RectTransform rt, out Image img)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            img.enabled = false;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            DestroySafe(_dotSprite);
            DestroySafe(_sparkSprite);
            DestroySafe(_ringSprite);
            DestroySafe(_beamSprite);
            DestroySafe(_atlasTex);
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }
}
