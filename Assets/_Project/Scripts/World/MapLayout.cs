using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Grid map description. One character = one 1x1 m cell. Row 0 is the TOP of the map.
    /// <code>
    ///  #  wall                 v  tall furniture / vehicle (blocks move, bullets, vision)
    ///  t  tree                 c  table / desk / counter (low cover: blocks move + far bullets, not vision)
    ///  b  bed / sofa (cover)   s  sandbags (cover)
    ///  D  door                 L  locked door (police must breach)
    ///  .  outdoor ground       ,  indoor floor
    ///  O  officer start        S  possible suspect position
    ///  H  possible hostage     C  possible civilian
    /// </code>
    /// Pure data: the same layout feeds the renderer, the colliders, the navigator and the mission.
    /// </summary>
    public sealed class MapLayout
    {
        public string Name { get; }
        public int Width { get; }
        public int Height { get; }
        readonly string[] rows;

        public MapLayout(string name, string[] rows)
        {
            if (rows == null || rows.Length == 0) throw new ArgumentException("Empty map");
            Name = name;
            this.rows = rows;
            Height = rows.Length;
            Width = rows[0].Length;
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].Length != Width) throw new ArgumentException($"Map row {i} has length {rows[i].Length}, expected {Width}");
        }

        public char At(int x, int row) =>
            x < 0 || row < 0 || x >= Width || row >= Height ? '#' : rows[row][x];

        public static bool IsWallLike(char c) => c == '#' || c == 'v' || c == 't';
        public static bool IsCover(char c) => c == 'c' || c == 's' || c == 'b';
        public static bool IsBlocking(char c) => IsWallLike(c) || IsCover(c);
        public static bool IsDoor(char c) => c == 'D' || c == 'L';
        public static bool IsIndoor(char c) => c == ',' || c == 'S' || c == 'H' || c == 'C' || IsDoor(c);

        public bool IsWalkable(int x, int row) => !IsBlocking(At(x, row));

        /// <summary>World position of a cell centre. World origin = bottom-left corner of the map.</summary>
        public Vector2 CellCenter(int x, int row) => new Vector2(x + 0.5f, Height - 1 - row + 0.5f);

        public Vector2Int WorldToCell(Vector2 p) =>
            new Vector2Int(Mathf.FloorToInt(p.x), Height - 1 - Mathf.FloorToInt(p.y));

        public Vector2 WorldCenter => new Vector2(Width * 0.5f, Height * 0.5f);

        /// <summary>World positions of every cell holding <paramref name="marker"/>.</summary>
        public List<Vector2> Markers(char marker)
        {
            var list = new List<Vector2>();
            for (int r = 0; r < Height; r++)
                for (int x = 0; x < Width; x++)
                    if (rows[r][x] == marker) list.Add(CellCenter(x, r));
            return list;
        }

        /// <summary>
        /// "Edifício Kestrel": residential and office block, 46 x 34 m. Officers start in the street;
        /// suspects, hostages and civilians are drawn at random from the S / H / C markers each
        /// mission. Verified by script: every walkable cell is reachable from the street.
        /// </summary>
        public static MapLayout Kestrel() => new MapLayout("Edifício Kestrel", new[]
        {
            "##############################################",
            "#,,,,,,,,,,#vvvvv,,,,#,,#,,,,,,vvv,#,,,,,,,,,#",
            "#,H,,,,,cc,#,,,,,,,,H#,,#,,,,,,,,,,#,,bb,,,,,#",
            "#,,S,,,,,,,#,,,S,,,,,#,,#,,,,,,,S,,#,,bb,,,S,#",
            "#,,,ccc,,,,D,,,,,,,,,L,,D,,ccc,,,,,D,,,,S,,,,#",
            "#,,,,,,,,,,#,,,,,,cc,#,,#,,,,,,,,,,#,,,,,,,,,#",
            "#,,,,,,,,S,#,,,,,,,,,#,,#,,,S,,,,,H#,,,,,,ccc#",
            "#,,,,,,,,,,#,,,,,,,S,#,,#,,,,,,,,,,#,,,,,,,,H#",
            "#####D################,,################L#####",
            "#,,,,,,,,,,#,C,,,,,,,#,,#,,,,,,,,,,,,,,,,,,,,#",
            "#,,,,,,,,S,#,S,,,,,,C#,,#,,,v,,,,v,,,,,,,,S,,#",
            "#,cc,,,,,,,#,,,cccc,,#,,#,,,v,S,,v,,,,cc,,,,,#",
            "#,,S,,,,,,,D,,,cccc,,D,,D,,,v,,,,v,,,,cc,,,,,#",
            "#,,,,,,ccc,#,,,,,,,S,#,,#,,,v,,,,v,,,,,,,,,,,#",
            "#H,,,,,,,C,#,,,,,,,,,#,,#,,,,,,,,,,,S,,,,,,H,#",
            "#####D##########D#####,,######D#########D#####",
            "#,,,,,,,,,cc,,,,,,S,,,,,,,,,,,,,,,,,,,,,,,,,,#",
            "#,,,,,,,,,,,,,,,,,,,,,,,,,,,,,C,,,,cc,,,,,,,,#",
            "####D#######D#########,,#######D#########D####",
            "#,bb,,,,#,,,,,,,#,,,,,,,,,,,#,,,,#,,,#,,,,,,H#",
            "#,bb,S,,#,,,,,cc#,,,,,,,,,SC#,,,,#,bb#,,,,,cc#",
            "#,,,,,,,#bb,,,,,#,,ccc,,,,,,#,cc,#,bb#,,,,,,,#",
            "###D#####bb,,,,,#,,,,,,,,,,,#,,,,#,,,#,,,,,,,#",
            "#,,,,,,,#,,,#D###,,,,,,,,bb,#,,,,D,,,#,bb,S,,#",
            "#,,,,,cc#,,,,,,,#,C,,,,,,bb,#,,S,#,S,#,bb,,,,#",
            "#,C,,,,,#,,,S,,H#,,,,,,,,,,,#,H,,#,,,#,,,,,,,#",
            "#####L################DD#################L####",
            "#............................................#",
            "#..............ss............ss..............#",
            "#.......vvvv.....................vvvv........#",
            "#.......vvvv........OOOOO........vvvv........#",
            "#.t........................................t.#",
            "#............................................#",
            "##############################################",
        });
    }
}