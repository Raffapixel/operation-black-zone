using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Plays sounds for gameplay events. 3D rolloff max distance equals the gameplay noise radius,
    /// so if you can hear it, the game says you heard it (and vice versa).
    /// </summary>
    public sealed class AudioFeedback : MonoBehaviour
    {
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource ui;
        int next;

        void Awake()
        {
            for (int i = 0; i < 28; i++)
            {
                var go = new GameObject("Sfx" + i);
                go.transform.SetParent(transform, false);
                var a = go.AddComponent<AudioSource>();
                a.playOnAwake = false;
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Linear;
                a.dopplerLevel = 0f;
                a.spread = 70f;
                pool.Add(a);
            }
            ui = gameObject.AddComponent<AudioSource>();
            ui.playOnAwake = false;
            ui.spatialBlend = 0f;
        }

        void OnEnable()
        {
            NoiseSystem.Emitted += OnNoise;
            Grenade.Bounced += OnBounce;
            Soldier.AnyDamaged += OnDamaged;
            Soldier.AnyStunned += OnStunned;
            Soldier.AnyStatusChanged += OnStatus;
        }

        void OnDisable()
        {
            NoiseSystem.Emitted -= OnNoise;
            Grenade.Bounced -= OnBounce;
            Soldier.AnyDamaged -= OnDamaged;
            Soldier.AnyStunned -= OnStunned;
            Soldier.AnyStatusChanged -= OnStatus;
        }

        public void PlayAt(AudioClip clip, Vector2 pos, float volume, float maxDistance, float pitchJitter = 0.05f, float pitch = 1f)
        {
            if (clip == null) return;
            AudioSource a = pool[next];
            next = (next + 1) % pool.Count;
            a.transform.position = new Vector3(pos.x, pos.y, 0f);
            a.clip = clip;
            a.volume = volume;
            a.pitch = pitch + Random.Range(-pitchJitter, pitchJitter);
            a.minDistance = Mathf.Min(3f, maxDistance * 0.3f);
            a.maxDistance = Mathf.Max(1f, maxDistance);
            a.Play();
        }

        void OnNoise(NoiseEvent e)
        {
            bool mine = e.Source != null && e.Source.IsLocalPlayer;
            switch (e.Kind)
            {
                case NoiseKind.Footstep:
                    var steps = ProceduralAudio.Footsteps;
                    PlayAt(steps[Random.Range(0, steps.Length)], e.Position, mine ? 0.18f : 0.45f, e.Radius * 1.2f, 0.12f);
                    break;
                case NoiseKind.Gunshot:
                    if (e.Source == null) return;
                    PlayAt(ProceduralAudio.Shot(e.Source.Weapon.Stats.weaponClass), e.Position, mine ? 0.55f : 0.8f, e.Radius * 1.2f);
                    break;
                case NoiseKind.Reload:
                    PlayAt(ProceduralAudio.Reload, e.Position, 0.5f, e.Radius * 1.3f);
                    break;
                case NoiseKind.Explosion:
                    PlayAt(ProceduralAudio.Explosion, e.Position, 1f, e.Radius * 1.3f, 0.08f);
                    break;
                case NoiseKind.Shout:
                    // Each officer gets a slightly different voice pitch.
                    float pitch = e.Source != null ? 0.85f + (Mathf.Abs(e.Source.Callsign.GetHashCode()) % 30) / 100f : 1f;
                    PlayAt(ProceduralAudio.Shout, e.Position, mine ? 0.7f : 0.85f, e.Radius * 1.4f, 0.03f, pitch);
                    break;
                case NoiseKind.Door:
                    PlayAt(ProceduralAudio.DoorMove, e.Position, 0.45f, e.Radius * 1.5f, 0.15f);
                    break;
                case NoiseKind.Kick:
                    PlayAt(ProceduralAudio.Kick, e.Position, 1f, e.Radius * 1.3f, 0.1f);
                    break;
            }
        }

        void OnBounce(Vector2 pos) => PlayAt(ProceduralAudio.Bounce, pos, 0.4f, 10f, 0.15f);

        void OnDamaged(Soldier victim, DamageInfo info)
        {
            if (info.Attacker == null || !info.Attacker.IsLocalPlayer || victim == info.Attacker) return;
            bool killed = victim.Health <= 0f; // AnyDamaged fires before death is applied
            ui.PlayOneShot(killed ? ProceduralAudio.KillConfirm : ProceduralAudio.HitMarker, killed ? 0.7f : 0.5f);
        }

        void OnStunned(Soldier s, float seconds)
        {
            if (s.IsLocalPlayer && seconds > 1f) ui.PlayOneShot(ProceduralAudio.Tinnitus, Mathf.Clamp01(seconds / 5f));
        }

        void OnStatus(Soldier s, SoldierStatus status, Soldier by)
        {
            if (status == SoldierStatus.Restrained) PlayAt(ProceduralAudio.Cuffs, s.Position, 0.6f, 8f, 0.1f);
        }
    }
}
