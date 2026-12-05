using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Top-down orthographic follow camera with aim look-ahead and trauma-style shake.
    /// Also carries the AudioListener at the followed soldier's position (z = 0), so 3D audio
    /// distance matches gameplay hearing distance.
    /// </summary>
    public sealed class CameraRig : MonoBehaviour
    {
        const float Lookahead = 2.4f;
        const float HalfWidth = 12.5f; // metres visible either side of centre in landscape
        const float MinOrthoSize = 6.5f;

        public Camera Cam { get; set; }
        public Transform Listener { get; set; }
        public Soldier Target { get; set; }

        Vector2 pos, vel;
        float trauma;

        public void Shake(float amount) => trauma = Mathf.Min(1f, trauma + amount);

        public void Snap()
        {
            if (Target != null) pos = Desired();
            vel = Vector2.zero;
        }

        Vector2 Desired()
        {
            Vector2 p = Target.transform.position;
            return Target.IsAlive ? p + Target.Facing * Lookahead : p;
        }

        void LateUpdate()
        {
            if (Cam == null) return;
            if (Target != null)
            {
                pos = Vector2.SmoothDamp(pos, Desired(), ref vel, 0.14f);
                if (Listener != null) Listener.position = (Vector2)Target.transform.position;
            }

            trauma = Mathf.MoveTowards(trauma, 0f, Time.deltaTime * 1.8f);
            float s = trauma * trauma * 0.6f;
            Vector2 off = s > 0f ? new Vector2(Mathf.PerlinNoise(Time.time * 25f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 25f) - 0.5f) * 2f * s : Vector2.zero;

            Cam.transform.position = new Vector3(pos.x + off.x, pos.y + off.y, -10f);
            Cam.orthographicSize = Mathf.Max(MinOrthoSize, HalfWidth / Mathf.Max(0.5f, Cam.aspect));
        }
    }
}
