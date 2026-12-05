using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Red "sound pings" at the approximate position of enemy noises the viewer can hear but not
    /// see. Positions are jittered on purpose: sound tells you roughly where, not exactly where.
    /// </summary>
    public sealed class NoiseIndicators : MonoBehaviour
    {
        const float Jitter = 0.7f;
        const float FootstepThrottle = 0.3f;

        public FogOfWar Fog { get; set; }

        sealed class Ping
        {
            public SpriteRenderer Renderer;
            public float Age, Life, Size;
            public Color Tint;
            public bool Active;
        }

        readonly List<Ping> pings = new List<Ping>();
        readonly Dictionary<Soldier, float> lastFootstepPing = new Dictionary<Soldier, float>();

        void OnEnable() => NoiseSystem.Emitted += OnNoise;
        void OnDisable() => NoiseSystem.Emitted -= OnNoise;

        void OnNoise(NoiseEvent e)
        {
            Soldier viewer = Fog != null ? Fog.Viewer : null;
            if (viewer == null || !viewer.IsAlive) return;
            if (e.Source == null || e.Source.Team == viewer.Team) return;
            if (!NoiseSystem.CanHear(viewer.Position, e)) return;
            if (e.Source.View != null && e.Source.View.IsVisible) return;

            float size, life;
            switch (e.Kind)
            {
                case NoiseKind.Gunshot: size = 1.6f; life = 1.3f; break;
                case NoiseKind.Explosion: size = 3f; life = 1.5f; break;
                case NoiseKind.Reload: size = 0.9f; life = 1.0f; break;
                default:
                    if (lastFootstepPing.TryGetValue(e.Source, out float last) && Time.time - last < FootstepThrottle) return;
                    lastFootstepPing[e.Source] = Time.time;
                    size = 0.8f; life = 0.9f;
                    break;
            }

            Ping p = Get();
            p.Age = 0f;
            p.Life = life;
            p.Size = size;
            p.Tint = e.Source.Team == Team.Civilians ? new Color(1f, 0.8f, 0.25f) : new Color(1f, 0.22f, 0.12f);
            p.Renderer.transform.position = e.Position + Random.insideUnitCircle * Jitter;
            p.Renderer.enabled = true;
        }

        Ping Get()
        {
            foreach (var p in pings) if (!p.Active) { p.Active = true; return p; }
            var go = new GameObject("NoisePing");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralArt.Ring;
            sr.sharedMaterial = ProceduralArt.SpriteMaterial;
            sr.sortingOrder = SortOrder.Indicators;
            var ping = new Ping { Renderer = sr, Active = true };
            pings.Add(ping);
            return ping;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var p in pings)
            {
                if (!p.Active) continue;
                p.Age += dt;
                float k = p.Age / p.Life;
                if (k >= 1f)
                {
                    p.Active = false;
                    p.Renderer.enabled = false;
                    continue;
                }
                p.Renderer.transform.localScale = Vector3.one * p.Size * (0.4f + 0.8f * k);
                p.Renderer.color = new Color(p.Tint.r, p.Tint.g, p.Tint.b, (1f - k) * 0.9f);
            }
        }
    }
}
