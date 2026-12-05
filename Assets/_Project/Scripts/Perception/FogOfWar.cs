using UnityEngine;

namespace BlackZone
{
    /// <summary>Vision rules shared by players, bots and (later) the server's interest management.</summary>
    public static class Vision
    {
        public const float ConeHalfAngle = 45f;
        public const float ConeSoftEdge = 10f;
        public const float ConeRange = 14f;
        public const float AwarenessRange = 3.2f;

        /// <summary>How far a soldier facing <paramref name="facing"/> sees along <paramref name="dir"/> (both normalised).</summary>
        public static float RangeAt(Vector2 facing, Vector2 dir)
        {
            float ang = Vector2.Angle(facing, dir);
            if (ang <= ConeHalfAngle) return ConeRange;
            if (ang >= ConeHalfAngle + ConeSoftEdge) return AwarenessRange;
            float t = Mathf.SmoothStep(0f, 1f, (ang - ConeHalfAngle) / ConeSoftEdge);
            return Mathf.Lerp(ConeRange, AwarenessRange, t);
        }

        /// <summary>Per-person range: includes the operator vision perk.</summary>
        public static float RangeAt(Soldier viewer, Vector2 dir) =>
            RangeAt(viewer.Facing, dir) * (viewer != null ? viewer.VisionMultiplier : 1f);

        public static bool CanSee(Soldier viewer, Vector2 target, float targetRadius = Soldier.Radius)
        {
            if (viewer.IsStunned) return false; // flashed
            Vector2 from = viewer.Position;
            Vector2 to = target - from;
            float d = to.magnitude;
            if (d < 0.001f) return true;
            if (d - targetRadius > RangeAt(viewer, to / d)) return false;
            return Physics2D.Linecast(from, target, GameLayers.VisionMask).collider == null;
        }
    }

    /// <summary>
    /// Darkens everything the viewer can't see with a ray-cast "shadow" mesh, and hides enemy
    /// soldiers outside line of sight. Zero allocations per frame.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FogOfWar : MonoBehaviour
    {
        const int Rays = 180;
        const float FarDistance = 90f;
        const float Feather = 0.9f;   // soft edge width
        const float WallBleed = 0.3f; // let light reach a little into walls so their faces read

        public Soldier Viewer { get; set; }

        static readonly Color32 FogColor = new Color32(4, 6, 8, 228);
        static readonly Color32 Clear = new Color32(4, 6, 8, 0);

        Mesh mesh;
        Vector3[] verts;
        Vector2 lastOrigin;

        void Awake()
        {
            mesh = new Mesh { name = "FogOfWar" };
            mesh.MarkDynamic();
            verts = new Vector3[Rays * 3];
            var colors = new Color32[Rays * 3];
            var tris = new int[Rays * 12];
            for (int i = 0; i < Rays; i++)
            {
                colors[i * 3] = Clear;
                colors[i * 3 + 1] = FogColor;
                colors[i * 3 + 2] = FogColor;

                int j = (i + 1) % Rays;
                int inI = i * 3, midI = i * 3 + 1, outI = i * 3 + 2;
                int inJ = j * 3, midJ = j * 3 + 1, outJ = j * 3 + 2;
                int t = i * 12;
                tris[t + 0] = inI; tris[t + 1] = midI; tris[t + 2] = midJ;
                tris[t + 3] = inI; tris[t + 4] = midJ; tris[t + 5] = inJ;
                tris[t + 6] = midI; tris[t + 7] = outI; tris[t + 8] = outJ;
                tris[t + 9] = midI; tris[t + 10] = outJ; tris[t + 11] = midJ;
            }
            mesh.vertices = verts;
            mesh.colors32 = colors;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 10000f);

            GetComponent<MeshFilter>().sharedMesh = mesh;
            var mr = GetComponent<MeshRenderer>();
            mr.sharedMaterial = ProceduralArt.SpriteMaterial;
            mr.sortingOrder = SortOrder.Fog;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            transform.position = Vector3.zero;
        }

        void LateUpdate()
        {
            bool hasViewer = Viewer != null && Viewer.IsAlive;
            Vector2 origin = hasViewer ? (Vector2)Viewer.transform.position : lastOrigin;
            Vector2 facing = hasViewer ? Viewer.Facing : Vector2.right;
            lastOrigin = origin;

            for (int i = 0; i < Rays; i++)
            {
                Vector2 dir = MathUtil.FromAngle(i * (360f / Rays));
                float d = 0f;
                if (hasViewer)
                {
                    float r = Vision.RangeAt(facing, dir) * Viewer.VisionMultiplier;
                    RaycastHit2D hit = Physics2D.Raycast(origin, dir, r, GameLayers.VisionMask);
                    d = hit.collider != null ? Mathf.Min(r, hit.distance + WallBleed) : r;
                }
                verts[i * 3] = origin + dir * d;
                verts[i * 3 + 1] = origin + dir * (d + Feather);
                verts[i * 3 + 2] = origin + dir * FarDistance;
            }
            mesh.vertices = verts;

            // Visibility of other soldiers: allies always, enemies only when seen.
            for (int i = 0; i < Soldier.All.Count; i++)
            {
                Soldier s = Soldier.All[i];
                if (s.View == null) continue;
                bool visible = Viewer != null &&
                               (s.Team == Viewer.Team || (hasViewer && Vision.CanSee(Viewer, s.transform.position)));
                s.View.SetVisible(visible);
            }
        }
    }
}
