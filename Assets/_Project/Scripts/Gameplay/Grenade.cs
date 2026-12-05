using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Frag grenade: slides with exponential drag, bounces off walls (flies over low cover),
    /// explodes after a fuse. Walls block the blast. GDD 5.4.
    /// </summary>
    public sealed class Grenade : MonoBehaviour
    {
        public const float Fuse = 1.6f;
        public const float BlastRadius = 3.5f;
        public const float MaxDamage = 120f;
        public const float Drag = 2.4f;
        public const float NoiseRadius = 30f;
        const float BodyRadius = 0.1f;

        public static readonly List<Grenade> Live = new List<Grenade>();
        public static event Action<Vector2> Exploded;
        public static event Action<Vector2> Bounced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Live.Clear(); Exploded = null; Bounced = null; }

        public Soldier Thrower { get; private set; }
        public Vector2 Position => transform.position;
        public float TimeLeft => Fuse - timer;

        Vector2 velocity;
        float timer;
        Transform warningRing;

        public static Grenade Spawn(Soldier thrower, Vector2 position, Vector2 direction, float distance)
        {
            var go = new GameObject("Frag");
            go.transform.position = position;
            var g = go.AddComponent<Grenade>();
            g.Thrower = thrower;
            // Distance travelled by the end of the fuse with v(t) = v0 * e^(-kt) is v0/k * (1 - e^(-k*Fuse)).
            float v0 = distance * Drag / (1f - Mathf.Exp(-Drag * Fuse));
            g.velocity = direction.normalized * v0;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralArt.Grenade;
            sr.sharedMaterial = ProceduralArt.SpriteMaterial;
            sr.sortingOrder = SortOrder.ActorEffects;

            var ring = new GameObject("Warning");
            ring.transform.SetParent(go.transform, false);
            var rsr = ring.AddComponent<SpriteRenderer>();
            rsr.sprite = ProceduralArt.Ring;
            rsr.sharedMaterial = ProceduralArt.SpriteMaterial;
            rsr.color = new Color(1f, 0.25f, 0.15f, 0.35f);
            rsr.sortingOrder = SortOrder.ActorEffects;
            ring.transform.localScale = Vector3.one * BlastRadius * 2f;
            g.warningRing = ring.transform;
            return g;
        }

        void OnEnable() => Live.Add(this);
        void OnDisable() => Live.Remove(this);

        void Update()
        {
            float dt = Time.deltaTime;
            Vector2 pos = transform.position;
            Vector2 step = velocity * dt;
            float len = step.magnitude;

            if (len > 1e-5f)
            {
                RaycastHit2D hit = Physics2D.CircleCast(pos, BodyRadius, step / len, len, GameLayers.WallMask);
                if (hit.collider != null)
                {
                    pos = hit.centroid + hit.normal * 0.02f;
                    velocity = Vector2.Reflect(velocity, hit.normal) * 0.45f;
                    if (velocity.sqrMagnitude > 0.5f) Bounced?.Invoke(pos);
                }
                else
                {
                    pos += step;
                }
            }

            velocity *= Mathf.Exp(-Drag * dt);
            transform.position = pos;
            transform.Rotate(0f, 0f, velocity.magnitude * 90f * dt);

            timer += dt;
            if (warningRing != null)
            {
                float pulse = 0.9f + 0.1f * Mathf.Sin(timer * 20f);
                warningRing.localScale = Vector3.one * BlastRadius * 2f * pulse;
            }
            if (timer >= Fuse) Explode(pos);
        }

        void Explode(Vector2 pos)
        {
            for (int i = 0; i < Soldier.All.Count; i++)
            {
                Soldier s = Soldier.All[i];
                if (!s.IsAlive) continue;
                float d = Vector2.Distance(pos, s.Position);
                if (d > BlastRadius + Soldier.Radius) continue;
                if (Physics2D.Linecast(pos, s.Position, GameLayers.WallMask).collider != null) continue;

                float dmg = MaxDamage * (1f - Mathf.Clamp01(d / BlastRadius) * 0.75f);
                s.TakeDamage(new DamageInfo { Attacker = Thrower, Amount = dmg, Origin = pos, Source = "Frag", IsGrenade = true });
            }

            NoiseSystem.Emit(pos, NoiseRadius, Thrower, NoiseKind.Explosion);
            Exploded?.Invoke(pos);
            Destroy(gameObject);
        }
    }
}
