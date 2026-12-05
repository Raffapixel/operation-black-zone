using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    public enum DoorEvent { Opened, Closed, KickFailed, Breached }

    /// <summary>
    /// Hinged door. Closed: a thin collider on the Wall layer blocks movement, bullets and vision.
    /// Swings away from whoever opens it. Locked doors must be kicked open by police; suspects and
    /// civilians have the keys.
    /// </summary>
    public sealed class Door : MonoBehaviour
    {
        public static readonly List<Door> All = new List<Door>();
        public static event Action<Door, DoorEvent> Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Changed = null; }

        public bool IsOpen { get; private set; }
        public bool IsLocked { get; private set; }
        /// <summary>True when the wall runs along X (door panel horizontal when closed).</summary>
        public bool AlongX { get; private set; }
        public Vector2 Center { get; private set; }

        BoxCollider2D col;
        Transform hinge;
        SpriteRenderer leaf;
        float baseAngle, angle, targetAngle;

        public static Door Create(Transform parent, Vector2 center, bool alongX, bool locked)
        {
            var go = new GameObject(locked ? "Door (locked)" : "Door") { layer = GameLayers.Wall };
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var d = go.AddComponent<Door>();
            d.Center = center;
            d.AlongX = alongX;
            d.IsLocked = locked;

            d.col = go.AddComponent<BoxCollider2D>();
            d.col.size = alongX ? new Vector2(1f, 0.22f) : new Vector2(0.22f, 1f);

            d.hinge = new GameObject("Hinge").transform;
            d.hinge.SetParent(go.transform, false);
            d.hinge.localPosition = alongX ? new Vector3(-0.5f, 0f, 0f) : new Vector3(0f, -0.5f, 0f);
            d.baseAngle = alongX ? 0f : 90f;
            d.angle = d.targetAngle = d.baseAngle;
            d.hinge.localRotation = Quaternion.Euler(0f, 0f, d.baseAngle);

            var leafGo = new GameObject("Leaf");
            leafGo.transform.SetParent(d.hinge, false);
            leafGo.transform.localPosition = new Vector3(0.5f, 0f, 0f);
            leafGo.transform.localScale = new Vector3(0.96f, 0.16f, 1f);
            d.leaf = leafGo.AddComponent<SpriteRenderer>();
            d.leaf.sprite = ProceduralArt.Square;
            d.leaf.sharedMaterial = ProceduralArt.SpriteMaterial;
            d.leaf.sortingOrder = SortOrder.Tracers + 1;
            d.leaf.color = locked ? new Color(0.46f, 0.36f, 0.3f) : new Color(0.52f, 0.42f, 0.3f);
            return d;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        public void Toggle(Soldier by)
        {
            if (IsOpen) Close();
            else Open(by);
        }

        public void Open(Soldier by)
        {
            if (IsOpen) return;
            if (IsLocked)
            {
                if (by != null && by.Team == Team.Police) return; // police must breach
                IsLocked = false; // occupants have the key
            }
            IsOpen = true;
            col.enabled = false;

            // Swing away from the person opening it.
            float sign = 1f;
            if (by != null)
            {
                Vector2 rel = by.Position - Center;
                sign = AlongX ? (rel.y > 0f ? -1f : 1f) : (rel.x > 0f ? 1f : -1f);
            }
            targetAngle = baseAngle + 90f * sign;
            NoiseSystem.Emit(Center, 5f, by, NoiseKind.Door);
            Changed?.Invoke(this, DoorEvent.Opened);
        }

        public void Close()
        {
            if (!IsOpen) return;
            // Don't close on someone standing in the doorway.
            Collider2D blocker = Physics2D.OverlapBox(Center, AlongX ? new Vector2(0.9f, 0.5f) : new Vector2(0.5f, 0.9f), 0f, GameLayers.ActorMask);
            if (blocker != null) return;
            IsOpen = false;
            col.enabled = true;
            targetAngle = baseAngle;
            NoiseSystem.Emit(Center, 5f, null, NoiseKind.Door);
            Changed?.Invoke(this, DoorEvent.Closed);
        }

        /// <summary>Police breach. Returns true when the door gives way.</summary>
        public bool Kick(Soldier by)
        {
            bool breacher = by != null && by.Operator != null && by.Operator.AlwaysBreaches;
            NoiseSystem.Emit(Center, 16f, by, NoiseKind.Kick);
            if (!breacher && UnityEngine.Random.value > 0.45f)
            {
                Changed?.Invoke(this, DoorEvent.KickFailed);
                return false;
            }

            IsLocked = false;
            Open(by);
            Changed?.Invoke(this, DoorEvent.Breached);

            // A breacher's entry staggers whoever is right behind the door.
            if (breacher)
            {
                foreach (Soldier s in Soldier.All)
                {
                    if (!s.IsAlive || s.Team == by.Team) continue;
                    if ((s.Position - Center).sqrMagnitude < 9f) s.Stun(2f);
                }
            }
            return true;
        }

        void Update()
        {
            if (Mathf.Approximately(angle, targetAngle)) return;
            angle = Mathf.MoveTowards(angle, targetAngle, 540f * Time.deltaTime);
            hinge.localRotation = Quaternion.Euler(0f, 0f, angle);
        }
    }
}
