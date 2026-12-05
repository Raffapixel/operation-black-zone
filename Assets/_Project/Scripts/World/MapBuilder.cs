using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Turns a <see cref="MapLayout"/> into a baked floor sprite, merged colliders and tree canopies.
    /// Production path: swap for a Tilemap + TilemapCollider2D/CompositeCollider2D importer.
    /// </summary>
    public static class MapBuilder
    {
        const int PixelsPerCell = 20;

        /// <param name="extraLockChance">Chance that an ordinary interior door starts locked (varies each mission).</param>
        public static GameObject Build(MapLayout map, Transform parent, float extraLockChance = 0.2f)
        {
            var root = new GameObject("Map_" + map.Name);
            root.transform.SetParent(parent, false);

            var floor = new GameObject("Floor");
            floor.transform.SetParent(root.transform, false);
            var sr = floor.AddComponent<SpriteRenderer>();
            sr.sprite = ProceduralArt.BuildMapSprite(map, PixelsPerCell);
            sr.sharedMaterial = ProceduralArt.SpriteMaterial;
            sr.sortingOrder = SortOrder.Floor;

            var walls = new GameObject("Walls") { layer = GameLayers.Wall };
            walls.transform.SetParent(root.transform, false);
            var cover = new GameObject("Cover") { layer = GameLayers.Cover };
            cover.transform.SetParent(root.transform, false);
            var trees = new GameObject("Trees") { layer = GameLayers.Wall };
            trees.transform.SetParent(root.transform, false);

            // Static bodies: one static Rigidbody2D per group keeps the physics broadphase tidy.
            AddStaticBody(walls);
            AddStaticBody(cover);
            AddStaticBody(trees);

            for (int row = 0; row < map.Height; row++)
            {
                int x = 0;
                while (x < map.Width)
                {
                    char c = map.At(x, row);
                    if (c == 't')
                    {
                        Vector2 p = map.CellCenter(x, row);
                        var col = trees.AddComponent<CircleCollider2D>();
                        col.offset = p;
                        col.radius = 0.42f;

                        var canopy = new GameObject("Canopy");
                        canopy.transform.SetParent(trees.transform, false);
                        canopy.transform.position = p;
                        canopy.transform.rotation = Quaternion.Euler(0, 0, (x * 37 + row * 53) % 360);
                        var csr = canopy.AddComponent<SpriteRenderer>();
                        csr.sprite = ProceduralArt.Canopy;
                        csr.sharedMaterial = ProceduralArt.SpriteMaterial;
                        csr.sortingOrder = SortOrder.Canopy;
                        x++;
                        continue;
                    }

                    if (MapLayout.IsDoor(c))
                    {
                        char left = map.At(x - 1, row), right = map.At(x + 1, row);
                        bool alongX = (left == '#' || MapLayout.IsDoor(left)) && (right == '#' || MapLayout.IsDoor(right));
                        bool exterior = row == map.Height - 1 || map.At(x, row + 1) == '.' || map.At(x, row - 1) == '.';
                        bool locked = c == 'L' || (!exterior && Random.value < extraLockChance);
                        Door.Create(root.transform, map.CellCenter(x, row), alongX, locked);
                        x++;
                        continue;
                    }

                    bool wallLike = c == '#' || c == 'v';
                    bool isCover = MapLayout.IsCover(c);
                    if (!wallLike && !isCover)
                    {
                        x++;
                        continue;
                    }

                    // Merge a horizontal run of the same collision type into one box.
                    int start = x;
                    while (x < map.Width)
                    {
                        char n = map.At(x, row);
                        bool same = wallLike ? (n == '#' || n == 'v') : MapLayout.IsCover(n);
                        if (!same) break;
                        x++;
                    }
                    int len = x - start;
                    Vector2 a = map.CellCenter(start, row);
                    var box = (wallLike ? walls : cover).AddComponent<BoxCollider2D>();
                    box.offset = new Vector2(a.x - 0.5f + len * 0.5f, a.y);
                    // Cover is slightly inset so soldiers can hug it closely.
                    box.size = wallLike ? new Vector2(len, 1f) : new Vector2(len - 0.1f, 0.9f);
                }
            }

            return root;
        }

        static void AddStaticBody(GameObject go)
        {
            var rb = go.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
        }
    }
}
