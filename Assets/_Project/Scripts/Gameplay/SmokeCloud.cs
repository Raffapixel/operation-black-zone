using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Smoke screen: a growing circle collider on the Smoke layer. Vision rays stop at it, bullets
    /// and people pass through. Drawn as drifting soft puffs above everything.
    /// </summary>
    public sealed class SmokeCloud : MonoBehaviour
    {
        const float MaxRadius = 2.8f;
        const float GrowTime = 1.5f;
        const float Duration = 16f;
        const float FadeTime = 2.5f;

        CircleCollider2D col;
        readonly List<SpriteRenderer> puffs = new List<SpriteRenderer>();
        readonly List<Vector2> offsets = new List<Vector2>();
        float age;

        public static SmokeCloud Spawn(Vector2 pos)
        {
            var go = new GameObject("Smoke") { layer = GameLayers.Smoke };
            go.transform.position = pos;
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            var cloud = go.AddComponent<SmokeCloud>();
            cloud.col = go.AddComponent<CircleCollider2D>();
            cloud.col.radius = 0.2f;

            for (int i = 0; i < 9; i++)
            {
                var p = new GameObject("Puff");
                p.transform.SetParent(go.transform, false);
                var sr = p.AddComponent<SpriteRenderer>();
                sr.sprite = ProceduralArt.Soft;
                sr.sharedMaterial = ProceduralArt.SpriteMaterial;
                sr.sortingOrder = SortOrder.Canopy + 1;
                cloud.puffs.Add(sr);
                cloud.offsets.Add(i == 0 ? Vector2.zero : Random.insideUnitCircle * 0.75f);
            }
            return cloud;
        }

        void Update()
        {
            age += Time.deltaTime;
            float grow = Mathf.Clamp01(age / GrowTime);
            float fade = Mathf.Clamp01((Duration - age) / FadeTime);
            float r = MaxRadius * Mathf.SmoothStep(0.1f, 1f, grow) * (0.6f + 0.4f * fade);
            col.radius = fade > 0.25f ? r : 0.01f;

            for (int i = 0; i < puffs.Count; i++)
            {
                Transform t = puffs[i].transform;
                Vector2 o = offsets[i] * r;
                t.localPosition = o + new Vector2(Mathf.Sin(age * 0.4f + i), Mathf.Cos(age * 0.3f + i * 2f)) * 0.15f;
                t.localScale = Vector3.one * r * (i == 0 ? 2.4f : 1.6f);
                puffs[i].color = new Color(0.62f, 0.64f, 0.62f, 0.75f * fade);
            }

            if (age >= Duration) Destroy(gameObject);
        }
    }
}
