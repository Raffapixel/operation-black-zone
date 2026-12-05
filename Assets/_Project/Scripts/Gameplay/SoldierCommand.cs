using UnityEngine;

namespace BlackZone
{
    public enum Team { Police = 0, Suspects = 1, Civilians = 2 }

    public enum SoldierStatus { Active, Surrendered, Restrained }

    /// <summary>
    /// Everything a person can be told to do in one tick. The player, the AI and (later) network
    /// input all produce this struct, so gameplay code never knows who is in control.
    /// </summary>
    public struct SoldierCommand
    {
        /// <summary>Movement, magnitude 0..1. At or below <see cref="Soldier.SneakThreshold"/> the soldier moves silently.</summary>
        public Vector2 Move;
        /// <summary>Aim direction (not necessarily normalised). Zero = keep facing / face movement.</summary>
        public Vector2 Aim;
        public bool Fire;
        public bool Reload;
        /// <summary>Throw the equipped tactical device (flashbang / smoke).</summary>
        public bool ThrowGrenade;
        public float GrenadeDistance;
        /// <summary>Held: restrain a compliant person. Pressed: open / close / kick a door.</summary>
        public bool Use;
        /// <summary>Shout "Police! Get down!": asks visible suspects and civilians to comply.</summary>
        public bool Shout;
        /// <summary>Swap between primary and secondary weapon.</summary>
        public bool Swap;
    }

    public interface ISoldierInput
    {
        SoldierCommand GetCommand(Soldier soldier);
    }

    /// <summary>Implemented by AI that can be ordered to comply (suspects, civilians).</summary>
    public interface IComplianceAgent
    {
        void OnShoutedAt(Soldier officer);
    }

    public struct DamageInfo
    {
        public Soldier Attacker;
        public float Amount;
        public Vector2 Origin;
        public string Source; // weapon or device name
        public bool IsGrenade;
    }
}
