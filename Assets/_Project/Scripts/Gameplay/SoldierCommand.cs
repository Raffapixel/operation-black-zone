using UnityEngine;

namespace BlackZone
{
    public enum Team { Vanguard = 0, IronCrest = 1 }

    /// <summary>
    /// Everything a soldier can be told to do in one tick. Humans, bots and (Phase 3) network
    /// input all produce this struct, so gameplay code never knows who is controlling a soldier.
    /// This is the payload that will be sent to the authoritative server each tick.
    /// </summary>
    public struct SoldierCommand
    {
        /// <summary>Movement, magnitude 0..1. At or below <see cref="Soldier.SneakThreshold"/> the soldier sneaks silently.</summary>
        public Vector2 Move;
        /// <summary>Aim direction (not necessarily normalised). Zero = keep facing / face movement.</summary>
        public Vector2 Aim;
        public bool Fire;
        public bool Reload;
        public bool ThrowGrenade;
        /// <summary>Requested grenade throw distance in metres.</summary>
        public float GrenadeDistance;
    }

    public interface ISoldierInput
    {
        SoldierCommand GetCommand(Soldier soldier);
    }

    public struct DamageInfo
    {
        public Soldier Attacker;
        public float Amount;
        public Vector2 Origin;
        public string Source; // weapon or "Frag"
        public bool IsGrenade;
    }
}
