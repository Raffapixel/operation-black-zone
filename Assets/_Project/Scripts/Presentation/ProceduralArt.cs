using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Generates every sprite the prototype needs at startup: no external assets, no licensing
    /// risk. Production art replaces these entry points (same names, imported sprites).
    /// </summary>
    public static class ProceduralArt
    {
        public static Material SpriteMaterial { get; private set; }
        public static Sprite Circle { get; private set; }
        public static Sprite Ring { get; private set; }
        public static Sprite Square { get; private set; }
        public static Sprite Soft { get; private set; }
        public static Sprite Grenade { get; private set; }
        public static Sprite MuzzleFlash { get; private set; }
        public static Sprite Canopy { get; private set; }

        static readonly Dictionary<string, Sprite> bodies = new Dictionary<string, Sprite>();
        static readonly Dictionary<WeaponClass, Sprite> weapons = new Dictionary<WeaponClass, Sprite>();
        static bool initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { initialized = false; bodies.Clear(); weapons.Clear(); }

        public static readonly Color PoliceColor = new Color32(96, 150, 210, 255);
        public static readonly Color SuspectColor = new Color32(206, 74, 58, 255);
        public static readonly Color CivilianColor = new Color32(222, 186, 80, 255);
        public static Color TeamColor(Team t) => t == Team.Police ? PoliceColor : t == Team.Suspects ? SuspectColor : CivilianColor;

        public static void Init()
        {
            if (initialized) return;
            initialized = true;

            // Unlit sprite shader works in both the Built-in RP and URP. Fall back to the default
            // sprite material if it was stripped from the build.
            // BZ_Sprite.mat (created by the build script in Resources/) guarantees the shader is in the build.
            var shipped = Resources.Load<Material>("BZ_Sprite");
            Shader sh = shipped != null ? shipped.shader : Shader.Find("Sprites/Default");
            if (shipped != null) SpriteMaterial = shipped;
            else if (sh != null) SpriteMaterial = new Material(sh) { name = "BZ_Sprite" };
            else
            {
                var tmp = new GameObject("tmp").AddComponent<SpriteRenderer>();
                SpriteMaterial = tmp.sharedMaterial;
                Object.Destroy(tmp.gameObject);
            }

            Circle = MakeCircle(64, 0f);
            Ring = MakeCircle(64, 4f);
            Soft = MakeSoft(64);
            Square = MakeSquare();
            Grenade = MakeGrenade();
            MuzzleFlash = MakeMuzzleFlash();
            Canopy = MakeCanopy();
        }

        // ------------------------------------------------------------------ pixel canvas

        sealed class PixelCanvas
        {
            public readonly int W, H;
            public readonly Color32[] Px;

            public PixelCanvas(int w, int h)
            {
                W = w; H = h;
                Px = new Color32[w * h];
            }

            public void Blend(int x, int y, Color c, float coverage = 1f)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                float a = c.a * Mathf.Clamp01(coverage);
                if (a <= 0f) return;
                int i = y * W + x;
                Color d = Px[i];
                float outA = a + d.a * (1f - a);
                if (outA <= 0f) return;
                Color o = (c * a + d * d.a * (1f - a)) / outA;
                o.a = outA;
                Px[i] = o;
            }

            public void Ellipse(float cx, float cy, float rx, float ry, Color c)
            {
                int x0 = Mathf.FloorToInt(cx - rx - 1), x1 = Mathf.CeilToInt(cx + rx + 1);
                int y0 = Mathf.FloorToInt(cy - ry - 1), y1 = Mathf.CeilToInt(cy + ry + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float edge = (1f - d) * Mathf.Min(rx, ry); // approx distance to edge in px
                        Blend(x, y, c, Mathf.Clamp01(edge + 0.5f));
                    }
            }

            public void FillRect(float x0, float y0, float x1, float y1, Color c)
            {
                for (int y = Mathf.FloorToInt(y0); y < Mathf.CeilToInt(y1); y++)
                    for (int x = Mathf.FloorToInt(x0); x < Mathf.CeilToInt(x1); x++)
                    {
                        float cov = Mathf.Clamp01(Mathf.Min(x + 1, x1) - Mathf.Max(x, x0)) *
                                    Mathf.Clamp01(Mathf.Min(y + 1, y1) - Mathf.Max(y, y0));
                        Blend(x, y, c, cov);
                    }
            }

            public Texture2D ToTexture(FilterMode filter = FilterMode.Bilinear)
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false)
                {
                    filterMode = filter,
                    wrapMode = TextureWrapMode.Clamp,
                };
                t.SetPixels32(Px);
                t.Apply(false, true);
                return t;
            }

            public Sprite ToSprite(float ppu, Vector2 pivot) =>
                Sprite.Create(ToTexture(), new Rect(0, 0, W, H), pivot, ppu, 0, SpriteMeshType.FullRect);
        }

        static Color C(byte r, byte g, byte b, byte a = 255) => new Color32(r, g, b, a);

        // ------------------------------------------------------------------ primitives

        static Sprite MakeCircle(int size, float ringWidth)
        {
            var cv = new PixelCanvas(size, size);
            float r = size * 0.5f - 1f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                    float outer = Mathf.Clamp01(r - d + 0.5f);
                    float inner = ringWidth > 0f ? Mathf.Clamp01(d - (r - ringWidth) + 0.5f) : 1f;
                    cv.Blend(x, y, Color.white, outer * inner);
                }
            return cv.ToSprite(size, new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeSoft(int size)
        {
            var cv = new PixelCanvas(size, size);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f)) / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    cv.Blend(x, y, Color.white, a * a);
                }
            return cv.ToSprite(size, new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeSquare()
        {
            var cv = new PixelCanvas(4, 4);
            for (int i = 0; i < cv.Px.Length; i++) cv.Px[i] = new Color32(255, 255, 255, 255);
            return cv.ToSprite(4, new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeGrenade()
        {
            var cv = new PixelCanvas(16, 16);
            cv.Ellipse(8, 8, 6.5f, 6.5f, C(52, 60, 40));
            cv.Ellipse(7, 9, 3f, 3f, C(84, 94, 66));
            cv.FillRect(10, 6, 15, 9, C(150, 150, 140));
            return cv.ToSprite(64, new Vector2(0.5f, 0.5f));
        }

        static Sprite MakeMuzzleFlash()
        {
            var cv = new PixelCanvas(32, 16);
            cv.Ellipse(12, 8, 12, 5, C(255, 170, 60, 200));
            cv.Ellipse(9, 8, 8, 3, C(255, 236, 170, 255));
            cv.Ellipse(20, 12, 6, 1.5f, C(255, 200, 90, 160));
            cv.Ellipse(20, 4, 6, 1.5f, C(255, 200, 90, 160));
            return cv.ToSprite(48, new Vector2(0f, 0.5f));
        }

        static Sprite MakeCanopy()
        {
            const int s = 64;
            var cv = new PixelCanvas(s, s);
            var rnd = new System.Random(7);
            cv.Ellipse(34, 30, 28, 28, C(0, 0, 0, 70)); // shadow
            for (int i = 0; i < 26; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float d = (float)rnd.NextDouble() * 18f;
                float r = 8f + (float)rnd.NextDouble() * 8f;
                byte g = (byte)(58 + rnd.Next(30));
                cv.Ellipse(32 + Mathf.Cos(a) * d, 32 + Mathf.Sin(a) * d, r, r, C((byte)(g - 22), g, (byte)(g - 30)));
            }
            for (int i = 0; i < 10; i++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float d = (float)rnd.NextDouble() * 14f;
                cv.Ellipse(28 + Mathf.Cos(a) * d, 36 + Mathf.Sin(a) * d, 4f, 4f, C(98, 116, 70, 140));
            }
            return cv.ToSprite(40f, new Vector2(0.5f, 0.5f));
        }

        // ------------------------------------------------------------------ soldiers & weapons

        /// <summary>Top-down person facing +X, drawn from an <see cref="Appearance"/>. 64 px = 1 m.</summary>
        public static Sprite SoldierBody(Appearance a)
        {
            string key = a.Key;
            if (bodies.TryGetValue(key, out var s)) return s;

            Color uniform = a.Uniform, vest = a.Vest, head = a.Head, pack = a.Pack, gloves = a.Gloves, accent = a.Accent, skin = a.Skin;
            var cv = new PixelCanvas(64, 64);
            cv.Ellipse(34, 30, 22, 24, C(0, 0, 0, 80));                       // drop shadow
            if (a.HasPack)
            {
                cv.FillRect(11, 22, 22, 42, pack);                            // backpack
                cv.FillRect(13, 24, 20, 40, Color.Lerp(pack, Color.black, 0.2f));
            }
            cv.Ellipse(30, 32, 12, 21, uniform);                              // shoulders / torso
            Color sleeve = a.HasVest ? uniform : Color.Lerp(uniform, Color.black, 0.08f);
            cv.Ellipse(44, 24, 8, 4.5f, sleeve);                              // support arm
            cv.Ellipse(42, 38, 8, 4.5f, sleeve);                              // trigger arm
            cv.Ellipse(51, 27, 3.2f, 3.2f, gloves);                           // hands
            cv.Ellipse(48, 35, 3.2f, 3.2f, gloves);
            if (a.HasVest)
            {
                cv.Ellipse(33, 32, 9, 15, vest);                              // plate carrier
                cv.FillRect(38, 24, 42, 29, Color.Lerp(vest, Color.black, 0.25f));
                cv.FillRect(38, 35, 42, 40, Color.Lerp(vest, Color.black, 0.25f));
            }
            else
            {
                cv.Ellipse(33, 32, 7, 13, Color.Lerp(uniform, Color.white, 0.06f)); // shirt fold
            }
            cv.FillRect(26, 50, 33, 53, accent);                              // shoulder patch

            switch (a.HeadStyle)
            {
                case HeadStyle.Helmet:
                    cv.Ellipse(31, 32, 10, 10, head);
                    cv.Ellipse(29, 34, 6, 6, Color.Lerp(head, Color.white, 0.18f));
                    cv.FillRect(22, 31, 26, 33, Color.Lerp(head, Color.black, 0.3f)); // NVG mount
                    break;
                case HeadStyle.Cap:
                    cv.Ellipse(31, 32, 9, 9, head);
                    cv.Ellipse(40, 32, 4, 7, Color.Lerp(head, Color.black, 0.25f));   // brim
                    cv.Ellipse(29, 34, 4, 4, Color.Lerp(head, Color.white, 0.15f));
                    break;
                case HeadStyle.Balaclava:
                    cv.Ellipse(31, 32, 8.5f, 8.5f, head);
                    cv.FillRect(37, 29, 39, 35, skin);                              // eye slit
                    break;
                default: // hair
                    cv.Ellipse(32, 32, 8.5f, 8.5f, skin);
                    cv.Ellipse(29, 32, 7.5f, 8f, head);
                    break;
            }

            s = cv.ToSprite(64, new Vector2(0.5f, 0.5f));
            bodies[key] = s;
            return s;
        }

        /// <summary>Weapon sprite, pivot at the grip (left-centre), barrel toward +X.</summary>
        public static Sprite Weapon(WeaponClass wc)
        {
            if (weapons.TryGetValue(wc, out var s)) return s;

            Color metal = C(36, 38, 40), dark = C(22, 23, 24), poly = C(58, 56, 50);
            var cv = new PixelCanvas(64, 16);
            switch (wc)
            {
                case WeaponClass.AssaultRifle:
                    cv.FillRect(0, 6, 8, 10, poly); cv.FillRect(8, 5.5f, 30, 10.5f, metal); cv.FillRect(30, 7, 42, 9, dark);
                    cv.FillRect(16, 2, 21, 6, dark); cv.FillRect(14, 10.5f, 24, 12, dark);
                    break;
                case WeaponClass.SMG:
                    cv.FillRect(0, 6.5f, 6, 9.5f, poly); cv.FillRect(6, 5.5f, 22, 10.5f, metal); cv.FillRect(22, 7, 30, 9, dark);
                    cv.FillRect(12, 1, 16, 5.5f, dark);
                    break;
                case WeaponClass.Shotgun:
                    cv.FillRect(0, 5.5f, 10, 10.5f, poly); cv.FillRect(10, 5, 28, 11, metal); cv.FillRect(28, 6.5f, 42, 9.5f, dark);
                    cv.FillRect(20, 9.5f, 34, 12, poly);
                    break;
                case WeaponClass.Sniper:
                    cv.FillRect(0, 5.5f, 12, 10.5f, poly); cv.FillRect(12, 6, 32, 10, metal); cv.FillRect(32, 7.2f, 58, 8.8f, dark);
                    cv.FillRect(16, 9.5f, 30, 13.5f, dark); cv.Ellipse(16, 11.5f, 2, 2, C(80, 120, 140));
                    break;
                case WeaponClass.LMG:
                    cv.FillRect(0, 5.5f, 9, 10.5f, poly); cv.FillRect(9, 4.5f, 32, 11.5f, metal); cv.FillRect(32, 6.8f, 46, 9.2f, dark);
                    cv.FillRect(14, 0, 24, 4.5f, C(70, 66, 50)); cv.FillRect(38, 3, 40, 13, dark);
                    break;
                case WeaponClass.Taser:
                    cv.FillRect(0, 6, 12, 10, C(200, 170, 40)); cv.FillRect(2, 2, 6, 6, dark); cv.FillRect(12, 6.5f, 15, 9.5f, dark);
                    break;
                default: // pistol
                    cv.FillRect(0, 6, 16, 10, metal); cv.FillRect(2, 2, 6, 6, dark);
                    break;
            }
            s = cv.ToSprite(64, new Vector2(0f, 0.5f));
            weapons[wc] = s;
            return s;
        }

        public static float WeaponLength(WeaponClass wc)
        {
            switch (wc)
            {
                case WeaponClass.SMG: return 30f / 64f;
                case WeaponClass.Sniper: return 58f / 64f;
                case WeaponClass.LMG: return 46f / 64f;
                case WeaponClass.Pistol: return 16f / 64f;
                case WeaponClass.Taser: return 15f / 64f;
                default: return 42f / 64f;
            }
        }

        // ------------------------------------------------------------------ map

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        /// <summary>Bakes floor, walls, cover and contact shadows into one texture (1 draw call).</summary>
        public static Sprite BuildMapSprite(MapLayout map, int ppc)
        {
            int W = map.Width * ppc, H = map.Height * ppc;
            var px = new Color32[W * H];

            Color outdoorA = C(56, 54, 46), outdoorB = C(84, 80, 66);
            Color grass = C(58, 68, 46);
            Color concrete = C(88, 90, 88);
            Color wallTop = C(54, 56, 59), wallEdge = C(26, 27, 29), wallHi = C(74, 76, 80);
            Color vehicle = C(56, 64, 48), vehicleEdge = C(30, 34, 26), vehicleHi = C(76, 86, 64);
            Color wood = C(112, 90, 60), woodDark = C(66, 50, 32);
            Color bag = C(140, 126, 96), bagDark = C(92, 82, 62);

            for (int py = 0; py < H; py++)
            {
                int cellYFromBottom = py / ppc;
                int row = map.Height - 1 - cellYFromBottom;
                float v = (py % ppc + 0.5f) / ppc; // 0 bottom .. 1 top of cell
                for (int pxX = 0; pxX < W; pxX++)
                {
                    int cx = pxX / ppc;
                    float u = (pxX % ppc + 0.5f) / ppc;
                    char ch = map.At(cx, row);

                    bool indoorFloor = MapLayout.IsIndoor(ch) ||
                        (MapLayout.IsCover(ch) && (MapLayout.IsIndoor(map.At(cx - 1, row)) || MapLayout.IsIndoor(map.At(cx + 1, row)) ||
                                                    MapLayout.IsIndoor(map.At(cx, row - 1)) || MapLayout.IsIndoor(map.At(cx, row + 1))));

                    // --- floor
                    Color col;
                    if (indoorFloor)
                    {
                        float n = Mathf.PerlinNoise(pxX * 0.08f, py * 0.08f) * 0.06f + Hash(pxX, py) * 0.03f;
                        col = concrete * (0.94f + n);
                        if (u < 0.05f || v < 0.05f) col *= 0.86f; // tile seams
                    }
                    else
                    {
                        float n = Mathf.PerlinNoise(pxX * 0.03f, py * 0.03f) * 0.65f + Mathf.PerlinNoise(pxX * 0.14f + 50f, py * 0.14f) * 0.35f;
                        col = Color.Lerp(outdoorA, outdoorB, n);
                        if (ch == 't' || map.At(cx - 1, row) == 't' || map.At(cx + 1, row) == 't' || map.At(cx, row - 1) == 't' || map.At(cx, row + 1) == 't')
                            col = Color.Lerp(col, grass, 0.55f * Mathf.PerlinNoise(pxX * 0.2f, py * 0.2f) + 0.2f);
                        float g = Hash(pxX, py);
                        if (g > 0.985f) col *= 1.25f;      // gravel
                        else if (g < 0.01f) col *= 0.75f;
                    }

                    // --- contact shadows (light from top-left): darken under/right of blockers
                    if (!MapLayout.IsBlocking(ch) || MapLayout.IsCover(ch))
                    {
                        char above = map.At(cx, row - 1), left = map.At(cx - 1, row);
                        if (MapLayout.IsWallLike(above) && above != 't' && v > 0.62f) col *= Mathf.Lerp(1f, 0.55f, (v - 0.62f) / 0.38f);
                        if (MapLayout.IsWallLike(left) && left != 't' && u < 0.3f) col *= Mathf.Lerp(0.6f, 1f, u / 0.3f);
                    }

                    // --- blockers
                    if (ch == '#')
                    {
                        float n = Mathf.PerlinNoise(pxX * 0.1f, py * 0.1f) * 0.08f + Hash(pxX, py) * 0.04f;
                        col = wallTop * (0.94f + n);
                        const float e = 0.12f;
                        bool openL = map.At(cx - 1, row) != '#', openR = map.At(cx + 1, row) != '#';
                        bool openU = map.At(cx, row - 1) != '#', openD = map.At(cx, row + 1) != '#';
                        if ((openU && v > 1f - e) || (openL && u < e)) col = wallHi;
                        if ((openD && v < e) || (openR && u > 1f - e)) col = wallEdge;
                    }
                    else if (ch == 'v')
                    {
                        col = vehicle * (0.95f + Hash(pxX, py) * 0.05f);
                        const float e = 0.1f;
                        bool openL = map.At(cx - 1, row) != 'v', openR = map.At(cx + 1, row) != 'v';
                        bool openU = map.At(cx, row - 1) != 'v', openD = map.At(cx, row + 1) != 'v';
                        if ((openU && v > 1f - e) || (openL && u < e)) col = vehicleHi;
                        if ((openD && v < e) || (openR && u > 1f - e)) col = vehicleEdge;
                        if (Mathf.Abs(u - 0.5f) < 0.02f && !openL && !openR) col *= 0.8f; // panel seams
                    }
                    else if (ch == 'c')
                    {
                        if (u > 0.06f && u < 0.94f && v > 0.06f && v < 0.94f)
                        {
                            col = wood * (0.92f + Hash(cx, (int)(v * 5f) + row * 7) * 0.12f);
                            if (u < 0.13f || u > 0.87f || v < 0.13f || v > 0.87f) col = woodDark;
                            else if (Mathf.Abs(u - v) < 0.05f) col = woodDark;       // brace
                            else if (Mathf.Repeat(v * 4f, 1f) < 0.08f) col *= 0.85f; // planks
                        }
                        else col *= 0.55f; // shadow ring
                    }
                    else if (ch == 'b')
                    {
                        // bed / sofa: fabric with a pillow band toward the wall
                        Color fabric = C(78, 88, 104), pillow = C(196, 194, 186);
                        if (u > 0.05f && u < 0.95f && v > 0.05f && v < 0.95f)
                        {
                            col = fabric * (0.9f + Mathf.PerlinNoise(pxX * 0.3f, py * 0.3f) * 0.15f);
                            if (v > 0.78f) col = pillow;
                            if (u < 0.1f || u > 0.9f) col *= 0.8f;
                        }
                        else col *= 0.55f;
                    }
                    else if (ch == 's')
                    {
                        float vv = v < 0.5f ? (v - 0.08f) / 0.42f : (v - 0.5f) / 0.42f;
                        float off = v < 0.5f ? 0f : 0.25f;
                        float uu = Mathf.Repeat(u + off, 0.5f) / 0.5f;
                        float dx = (uu - 0.5f) / 0.5f, dy = (vv - 0.5f) / 0.5f;
                        float d = dx * dx + dy * dy;
                        if (vv >= 0f && vv <= 1f && d < 1f) col = d > 0.7f ? bagDark : bag * (0.9f + 0.15f * (1f - d));
                        else col *= 0.6f;
                    }

                    col.a = 1f;
                    px[py * W + pxX] = col;
                }
            }

            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, W, H), Vector2.zero, ppc, 0, SpriteMeshType.FullRect);
        }
    }
}
