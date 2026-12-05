using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>Pooled tracers, impacts, explosions and scorch marks. Listens to gameplay events only.</summary>
    public sealed class Effects : MonoBehaviour
    {
        public CameraRig Rig { get; set; }

        sealed class Tracer { public LineRenderer Line; public float Age, Life; public bool Active; }

        sealed class Particle
        {
            public SpriteRenderer Renderer;
            public Vector2 Velocity;
            public float Age, Life, Scale0, Scale1, Drag;
            public Color Color;
            public bool Active;
        }

        readonly List<Tracer> tracers = new List<Tracer>();
        readonly List<Particle> particles = new List<Particle>();
        readonly Queue<SpriteRenderer> scorches = new Queue<SpriteRenderer>();
        const int MaxScorches = 24;

        void OnEnable()
        {
            WeaponController.ShotFired += OnShot;
            Grenade.Exploded += OnExplosion;
        }

        void OnDisable()
        {
            WeaponController.ShotFired -= OnShot;
            Grenade.Exploded -= OnExplosion;
        }

        void OnShot(ShotInfo s)
        {
            Tracer t = GetTracer();
            t.Line.SetPosition(0, s.From);
            t.Line.SetPosition(1, s.To);
            t.Age = 0f;
            t.Life = 0.07f;
            t.Line.enabled = true;

            Vector2 back = (s.From - s.To).normalized;
            switch (s.Impact)
            {
                case ImpactKind.Wall:
                case ImpactKind.Cover:
                    for (int i = 0; i < 3; i++)
                        Spawn(ProceduralArt.Soft, s.To, MathUtil.Rotate(back, Random.Range(-60f, 60f)) * Random.Range(1.5f, 4f),
                              0.12f, 0.05f, 0.25f, new Color(0.75f, 0.7f, 0.6f, 0.8f), SortOrder.Tracers, 6f);
                    Spawn(ProceduralArt.Soft, s.To, Vector2.zero, 0.25f, 0.05f, 0.08f, new Color(1f, 0.8f, 0.4f, 0.9f), SortOrder.Tracers, 0f);
                    break;
                case ImpactKind.Body:
                    for (int i = 0; i < 2; i++)
                        Spawn(ProceduralArt.Soft, s.To, MathUtil.Rotate(-back, Random.Range(-30f, 30f)) * Random.Range(0.5f, 1.5f),
                              0.18f, 0.1f, 0.2f, new Color(0.45f, 0.08f, 0.06f, 0.7f), SortOrder.ActorEffects, 5f);
                    break;
            }

            if (s.FirstPellet && s.Shooter != null && s.Shooter.IsLocalPlayer && Rig != null) Rig.Shake(0.12f);
        }

        void OnExplosion(Vector2 pos, GrenadeType type)
        {
            if (type == GrenadeType.Smoke) return;
            if (type == GrenadeType.Flashbang)
            {
                Spawn(ProceduralArt.Soft, pos, Vector2.zero, 3f, 14f, 0.35f, new Color(1f, 1f, 0.95f, 1f), SortOrder.ActorEffects, 0f);
                Spawn(ProceduralArt.Soft, pos, Vector2.zero, 1f, 4f, 0.2f, Color.white, SortOrder.ActorEffects, 0f);
                if (Rig != null) Rig.Shake(0.35f);
                return;
            }
            Spawn(ProceduralArt.Soft, pos, Vector2.zero, 2f, 8f, 0.3f, new Color(1f, 0.65f, 0.25f, 0.95f), SortOrder.ActorEffects, 0f);
            Spawn(ProceduralArt.Soft, pos, Vector2.zero, 1f, 3.5f, 0.15f, new Color(1f, 0.95f, 0.8f, 1f), SortOrder.ActorEffects, 0f);
            for (int i = 0; i < 10; i++)
                Spawn(ProceduralArt.Soft, pos, Random.insideUnitCircle * 3f, 1f, 3f, Random.Range(1f, 1.8f),
                      new Color(0.32f, 0.31f, 0.3f, 0.55f), SortOrder.Tracers, 2.5f);

            SpriteRenderer scorch = scorches.Count >= MaxScorches ? scorches.Dequeue() : MakeRenderer("Scorch", ProceduralArt.Soft, SortOrder.Decals);
            scorch.transform.position = pos;
            scorch.transform.localScale = Vector3.one * 3.2f;
            scorch.color = new Color(0f, 0f, 0f, 0.55f);
            scorch.enabled = true;
            scorches.Enqueue(scorch);

            if (Rig != null && Rig.Target != null)
            {
                float d = Vector2.Distance(Rig.Target.transform.position, pos);
                Rig.Shake(Mathf.Clamp01(1f - d / 18f) * 0.8f);
            }
        }

        void Spawn(Sprite sprite, Vector2 pos, Vector2 vel, float s0, float s1, float life, Color c, int order, float drag)
        {
            Particle p = null;
            foreach (var q in particles) if (!q.Active) { p = q; break; }
            if (p == null)
            {
                p = new Particle { Renderer = MakeRenderer("Fx", sprite, order) };
                particles.Add(p);
            }
            p.Renderer.sprite = sprite;
            p.Renderer.sortingOrder = order;
            p.Renderer.transform.position = pos;
            p.Renderer.enabled = true;
            p.Velocity = vel;
            p.Scale0 = s0;
            p.Scale1 = s1;
            p.Life = life;
            p.Age = 0f;
            p.Color = c;
            p.Drag = drag;
            p.Active = true;
        }

        SpriteRenderer MakeRenderer(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sharedMaterial = ProceduralArt.SpriteMaterial;
            sr.sortingOrder = order;
            return sr;
        }

        Tracer GetTracer()
        {
            foreach (var t in tracers) if (!t.Active) { t.Active = true; return t; }
            var go = new GameObject("Tracer");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = ProceduralArt.SpriteMaterial;
            lr.positionCount = 2;
            lr.useWorldSpace = true;
            lr.startWidth = 0.045f;
            lr.endWidth = 0.025f;
            lr.numCapVertices = 0;
            lr.sortingOrder = SortOrder.Tracers;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            var tracer = new Tracer { Line = lr, Active = true };
            tracers.Add(tracer);
            return tracer;
        }

        void Update()
        {
            float dt = Time.deltaTime;

            foreach (var t in tracers)
            {
                if (!t.Active) continue;
                t.Age += dt;
                float k = t.Age / t.Life;
                if (k >= 1f) { t.Active = false; t.Line.enabled = false; continue; }
                var c0 = new Color(1f, 0.9f, 0.6f, 0.15f * (1f - k));
                var c1 = new Color(1f, 0.85f, 0.5f, 0.9f * (1f - k));
                t.Line.startColor = c0;
                t.Line.endColor = c1;
            }

            foreach (var p in particles)
            {
                if (!p.Active) continue;
                p.Age += dt;
                float k = p.Age / p.Life;
                if (k >= 1f) { p.Active = false; p.Renderer.enabled = false; continue; }
                p.Velocity *= Mathf.Exp(-p.Drag * dt);
                Transform tr = p.Renderer.transform;
                tr.position += (Vector3)(p.Velocity * dt);
                tr.localScale = Vector3.one * Mathf.Lerp(p.Scale0, p.Scale1, k);
                Color c = p.Color;
                c.a *= 1f - k;
                p.Renderer.color = c;
            }
        }
    }
}
