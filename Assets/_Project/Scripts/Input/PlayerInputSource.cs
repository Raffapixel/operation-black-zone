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
    /// Touch: left stick moves (a light push sneaks silently), right stick aims and fires once pushed
    /// past <see cref="FireThreshold"/>. Desktop: WASD + mouse (testing and future PC build).
    /// </summary>
    public sealed class PlayerInputSource : MonoBehaviour, ISoldierInput
    {
        public const float FireThreshold = 0.5f;

        public VirtualJoystick MoveStick { get; set; }
        public VirtualJoystick AimStick { get; set; }
        public Camera Cam { get; set; }
        /// <summary>When true the on-screen sticks are used and the mouse does not aim.</summary>
        public bool TouchControls { get; set; }

        /// <summary>Prototype-only weapon hotkeys 1-6 (index into <see cref="WeaponCatalog.All"/>).</summary>
        public event Action<int> WeaponHotkey;
        public event Action ToggleTouchControls;

        bool reloadQueued, grenadeQueued, semiPulse;

        public void QueueReload() => reloadQueued = true;
        public void QueueGrenade() => grenadeQueued = true;

        public SoldierCommand GetCommand(Soldier s)
        {
            var c = new SoldierCommand();
            Vector2 move = MoveStick != null ? MoveStick.Value : Vector2.zero;
            Vector2 aim = Vector2.zero;
            bool fire = false;
            float grenadeDistance = 6f;

            if (TouchControls && AimStick != null && AimStick.IsActive && AimStick.Magnitude > 0.08f)
            {
                aim = AimStick.Value;
                fire = AimStick.Magnitude >= FireThreshold;
                grenadeDistance = Mathf.Lerp(3f, 10f, AimStick.Magnitude);
                // Semi-auto weapons need the trigger released between shots; on a stick that would
                // mean wiggling the thumb, so pulse the trigger instead (fires at the weapon's max rate).
                if (fire && !s.Weapon.Stats.automatic)
                {
                    semiPulse = !semiPulse;
                    fire = semiPulse;
                }
            }

            ReadDesktop(s, ref move, ref aim, ref fire, ref grenadeDistance);

            c.Move = Vector2.ClampMagnitude(move, 1f);
            c.Aim = aim;
            c.Fire = fire;
            c.Reload = reloadQueued;
            c.ThrowGrenade = grenadeQueued;
            c.GrenadeDistance = grenadeDistance;
            reloadQueued = grenadeQueued = false;
            return c;
        }

        void Update()
        {
            // Hotkeys that must work even while dead / in menus.
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) ToggleTouchControls?.Invoke();
            if (kb.digit1Key.wasPressedThisFrame) WeaponHotkey?.Invoke(0);
            if (kb.digit2Key.wasPressedThisFrame) WeaponHotkey?.Invoke(1);
            if (kb.digit3Key.wasPressedThisFrame) WeaponHotkey?.Invoke(2);
            if (kb.digit4Key.wasPressedThisFrame) WeaponHotkey?.Invoke(3);
            if (kb.digit5Key.wasPressedThisFrame) WeaponHotkey?.Invoke(4);
            if (kb.digit6Key.wasPressedThisFrame) WeaponHotkey?.Invoke(5);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F1)) ToggleTouchControls?.Invoke();
            for (int i = 0; i < 6; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) WeaponHotkey?.Invoke(i);
#endif
        }

        void ReadDesktop(Soldier s, ref Vector2 move, ref Vector2 aim, ref bool fire, ref float grenadeDistance)
        {
            bool w, a, sKey, d, sneak, reload, grenade, lmb;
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
