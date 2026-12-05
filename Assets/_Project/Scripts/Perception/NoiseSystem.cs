using System;
using UnityEngine;

namespace BlackZone
{
    public enum NoiseKind { Footstep, Gunshot, Reload, Explosion, Shout, Door, Kick }

    public struct NoiseEvent
    {
        public Vector2 Position;
        public float Radius;
        public Soldier Source;
        public NoiseKind Kind;
    }

    /// <summary>
    /// Every audible action goes through here. Bots hear it, the HUD shows pings for it and the
    /// audio layer plays it, so what you hear is exactly what gameplay "hears" (GDD section 6).
    /// </summary>
    public static class NoiseSystem
    {
        public static event Action<NoiseEvent> Emitted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Emitted = null; }

        public static void Emit(Vector2 position, float radius, Soldier source, NoiseKind kind)
        {
            if (radius <= 0f) return;
            Emitted?.Invoke(new NoiseEvent { Position = position, Radius = radius, Source = source, Kind = kind });
        }

        public static bool CanHear(Vector2 listener, in NoiseEvent e) =>
            (listener - e.Position).sqrMagnitude <= e.Radius * e.Radius;
    }
}
