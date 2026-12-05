using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    public enum GrenadeType { Frag, Flashbang, Smoke }

    /// <summary>
    /// Thrown device: slides with exponential drag, bounces off walls and closed doors (flies over
    /// low furniture), then detonates. Flashbang stuns everyone with line of sight; smoke spawns a
    /// vision-blocking cloud; frag deals blast damage.
    /// </summary>
    public sealed class Grenade : MonoBehaviour
    {
        public const float Drag = 2.4f;
        const float BodyRadius = 0.1f;

        public const float FragRadius = 3.5f;
        public const float FragDamage = 120f;
        public const float FlashRadius = 7f;

        public static readonly List<Grenade> Live = new List<Grenade>();
        /// <summary>position, type</summary>
        public static event Action<Vector2, GrenadeType> Exploded;
        public static event Action<Vector2> Bounced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Live.Clear(); Exploded = null; Bounced = null; }

        public Soldier Thrower { get; private set; }
        public GrenadeType Type { get; private set; }
        public Vector2 Position => transform.position;

        Vector2 velocity;
        float timer, fuse;
        Transform warningRing;

        public static float FuseOf(GrenadeType t) => t == GrenadeType.Smoke ? 1.2f : t == GrenadeType.Flashbang ? 1.5f : 1.6f;

        public static Grenade Spawn(Soldier thrower, Vector2 position, Vector2 direction, float distance, GrenadeType type)
        {
            var go = new GameObject(type.ToString());
            go.transform.position = position;
            var g = go.AddComponent<Grenade>();
            g.Thrower = thrower;
            g.Type = type;
            g.fuse = FuseOf(type);
            // Distance travelled by the end of the fuse with v(t) = v0 * e^(-kt) is v0/k * (1 - e^(-k*fuse)).
            float v0 = distance * Drag / (1f - Mathf.Exp(-Drag * g.fuse));
            g.velocity = direction.normalized * v0;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralArt.Grenade;
            sr.sharedMaterial = ProceduralArt.SpriteMaterial;
            sr.sortingOrder = SortOrder.ActorEffects;
            sr.color = type == GrenadeType.Flashbang ? new Color(0.75f, 0.8f, 0.85f) : type == GrenadeType.Smoke ? new Color(0.6f, 0.65f, 0.6f) : Color.white;

            if (type != GrenadeType.Smoke)
            {
                var ring = new GameObject("Warning");
                ring.transform.SetParent(go.transform, false);
                var rsr = ring.AddComponent<SpriteRenderer>();
                rsr.sprite = ProceduralArt.Ring;
                rsr.sharedMaterial = ProceduralArt.SpriteMaterial;
                rsr.color = type == GrenadeType.Flashbang ? new Color(1f, 1f, 0.8f, 0.25f) : new Color(1f, 0.25f, 0.15f, 0.35f);
                rsr.sortingOrder = SortOrder.ActorEffects;
                g.warningRing = ring.transform;
            }
            return g;
        }

        void OnEnable() => Live.Add(this);
        void OnDisable() => Live.Remove(this);

        float Radius => Type == GrenadeType.Flashbang ? FlashRadius : FragRadius;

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
                else pos += step;
            }

            velocity *= Mathf.Exp(-Drag * dt);
            transform.position = pos;
            transform.Rotate(0f, 0f, velocity.magnitude * 90f * dt);

            timer += dt;
            if (warningRing != null)
            {
                float pulse = 0.9f + 0.1f * Mathf.Sin(timer * 20f);
                warningRing.localScale = Vector3.one * Radius * 2f * pulse;
            }
            if (timer >= fuse) Detonate(pos);
        }

        void Detonate(Vector2 pos)
        {
            switch (Type)
            {
                case GrenadeType.Frag:
                    foreach (Soldier s in Soldier.All.ToArray())
                    {
                        if (!s.IsAlive || !InBlast(pos, s, FragRadius)) continue;
                        float d = Vector2.Distance(pos, s.Position);
                        float dmg = FragDamage * (1f - Mathf.Clamp01(d / FragRadius) * 0.75f);
                        s.TakeDamage(new DamageInfo { Attacker = Thrower, Amount = dmg, Origin = pos, Source = "Frag", IsGrenade = true });
                    }
                    NoiseSystem.Emit(pos, 30f, Thrower, NoiseKind.Explosion);
                    break;

                case GrenadeType.Flashbang:
                    foreach (Soldier s in Soldier.All)
                    {
                        if (!s.IsAlive || !InBlast(pos, s, FlashRadius)) continue;
                        float d = Vector2.Distance(pos, s.Position);
                        Vector2 toBang = (pos - s.Position).normalized;
                        bool facing = Vector2.Dot(s.Facing, toBang) > 0.2f;
                        float seconds = Mathf.Lerp(5f, 1.5f, d / FlashRadius) * (facing ? 1f : 0.6f);
                        s.Stun(seconds);
                    }
                    NoiseSystem.Emit(pos, 25f, Thrower, NoiseKind.Explosion);
                    break;

                case GrenadeType.Smoke:
                    SmokeCloud.Spawn(pos);
                    NoiseSystem.Emit(pos, 8f, Thrower, NoiseKind.Reload);
                    break;
            }

            Exploded?.Invoke(pos, Type);
            Destroy(gameObject);
        }

        static bool InBlast(Vector2 pos, Soldier s, float radius)
        {
            if (Vector2.Distance(pos, s.Position) > radius + Soldier.Radius) return false;
            return Physics2D.Linecast(pos, s.Position, GameLayers.WallMask).collider == null;
        }
    }
}
