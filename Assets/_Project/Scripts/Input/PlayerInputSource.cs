using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace BlackZone
{
    /// <summary>
    /// Local human input → <see cref="SoldierCommand"/>.
    /// Touch: left stick moves (light push = silent), right stick aims and fires past
    /// <see cref="FireThreshold"/>, buttons for shout / use (hold) / reload / tactical / swap.
    /// Desktop: WASD + mouse, F shout, E use, R reload, G tactical, Q swap, C squad order.
    /// </summary>
    public sealed class PlayerInputSource : MonoBehaviour, ISoldierInput
    {
        public const float FireThreshold = 0.5f;

        public VirtualJoystick MoveStick { get; set; }
        public VirtualJoystick AimStick { get; set; }
        public Camera Cam { get; set; }
        /// <summary>When true the on-screen sticks are used and the mouse does not aim.</summary>
        public bool TouchControls { get; set; }
        /// <summary>Held state of the on-screen USE button.</summary>
        public bool UseButtonHeld { get; set; }

        public event Action ToggleTouchControls;
        public event Action ToggleSquadOrder;

        bool reloadQueued, grenadeQueued, shoutQueued, swapQueued, semiPulse;

        public void QueueReload() => reloadQueued = true;
        public void QueueGrenade() => grenadeQueued = true;
        public void QueueShout() => shoutQueued = true;
        public void QueueSwap() => swapQueued = true;

        public SoldierCommand GetCommand(Soldier s)
        {
            var c = new SoldierCommand();
            Vector2 move = MoveStick != null && TouchControls ? MoveStick.Value : Vector2.zero;
            Vector2 aim = Vector2.zero;
            bool fire = false, use = UseButtonHeld;
            float grenadeDistance = 6f;

            if (TouchControls && AimStick != null && AimStick.IsActive && AimStick.Magnitude > 0.08f)
            {
                aim = AimStick.Value;
                fire = AimStick.Magnitude >= FireThreshold;
                grenadeDistance = Mathf.Lerp(3f, 10f, AimStick.Magnitude);
                // Semi-auto on a stick: pulse the trigger so holding fires at the weapon's max rate.
                if (fire && !s.Weapon.Stats.automatic)
                {
                    semiPulse = !semiPulse;
                    fire = semiPulse;
                }
            }

            ReadDesktop(s, ref move, ref aim, ref fire, ref use, ref grenadeDistance);

            c.Move = Vector2.ClampMagnitude(move, 1f);
            c.Aim = aim;
            c.Fire = fire;
            c.Use = use;
            c.Reload = reloadQueued;
            c.ThrowGrenade = grenadeQueued;
            c.Shout = shoutQueued;
            c.Swap = swapQueued;
            c.GrenadeDistance = grenadeDistance;
            reloadQueued = grenadeQueued = shoutQueued = swapQueued = false;
            return c;
        }

        void Update()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) ToggleTouchControls?.Invoke();
            if (kb.cKey.wasPressedThisFrame) ToggleSquadOrder?.Invoke();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1)) ToggleTouchControls?.Invoke();
            if (Input.GetKeyDown(KeyCode.C)) ToggleSquadOrder?.Invoke();
#endif
        }

        void ReadDesktop(Soldier s, ref Vector2 move, ref Vector2 aim, ref bool fire, ref bool use, ref float grenadeDistance)
        {
            bool w, a, sKey, d, sneak, reload, grenade, shout, swap, useKey, lmb;
            Vector2 mousePos;
            bool hasMouse;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            w = kb != null && kb.wKey.isPressed;
            a = kb != null && kb.aKey.isPressed;
            sKey = kb != null && kb.sKey.isPressed;
            d = kb != null && kb.dKey.isPressed;
            sneak = kb != null && kb.leftShiftKey.isPressed;
            reload = kb != null && kb.rKey.wasPressedThisFrame;
            grenade = kb != null && kb.gKey.wasPressedThisFrame;
            shout = kb != null && kb.fKey.wasPressedThisFrame;
            swap = kb != null && kb.qKey.wasPressedThisFrame;
            useKey = kb != null && kb.eKey.isPressed;
            hasMouse = mouse != null;
            mousePos = hasMouse ? mouse.position.ReadValue() : Vector2.zero;
            lmb = hasMouse && mouse.leftButton.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            w = Input.GetKey(KeyCode.W);
            a = Input.GetKey(KeyCode.A);
            sKey = Input.GetKey(KeyCode.S);
            d = Input.GetKey(KeyCode.D);
            sneak = Input.GetKey(KeyCode.LeftShift);
            reload = Input.GetKeyDown(KeyCode.R);
            grenade = Input.GetKeyDown(KeyCode.G);
            shout = Input.GetKeyDown(KeyCode.F);
            swap = Input.GetKeyDown(KeyCode.Q);
            useKey = Input.GetKey(KeyCode.E);
            hasMouse = Input.mousePresent;
            mousePos = Input.mousePosition;
            lmb = Input.GetMouseButton(0);
#else
            return;
#endif
            Vector2 k = new Vector2((d ? 1f : 0f) - (a ? 1f : 0f), (w ? 1f : 0f) - (sKey ? 1f : 0f));
            if (k != Vector2.zero) move = k.normalized * (sneak ? 0.5f : 1f);
            if (reload) reloadQueued = true;
            if (grenade) grenadeQueued = true;
            if (shout) shoutQueued = true;
            if (swap) swapQueued = true;
            use |= useKey;

            if (!TouchControls && hasMouse && Cam != null && aim == Vector2.zero)
            {
                Vector2 world = Cam.ScreenToWorldPoint(new Vector3(mousePos.x, mousePos.y, -Cam.transform.position.z));
                Vector2 toMouse = world - (Vector2)s.transform.position;
                if (toMouse.sqrMagnitude > 0.01f)
                {
                    aim = toMouse;
                    grenadeDistance = toMouse.magnitude;
                }
                bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
                fire = lmb && !overUi;
            }
        }
    }
}
