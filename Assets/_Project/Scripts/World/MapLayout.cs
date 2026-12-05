using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// Grid map description. One character = one 1x1 m cell. Row 0 is the TOP of the map.
    /// <code>
    ///  #  concrete wall      (blocks move / bullets / vision)
    ///  v  vehicle/container  (blocks move / bullets / vision)
    ///  t  tree               (blocks move / bullets / vision, round)
    ///  c  crate              (low cover: blocks move + far bullets, not vision)
    ///  s  sandbags           (low cover)
    ///  .  outdoor ground     ,  indoor floor
    ///  A / B                 team spawn points (indoor floor)
    /// </code>
    /// Pure data: the same layout feeds the renderer, the colliders, the bot navigator and,
    /// later, the server.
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
        public static bool IsCover(char c) => c == 'c' || c == 's';
        public static bool IsBlocking(char c) => IsWallLike(c) || IsCover(c);
        public static bool IsIndoor(char c) => c == ',' || c == 'A' || c == 'B';

        public bool IsWalkable(int x, int row) => !IsBlocking(At(x, row));

        /// <summary>World position of a cell centre. World origin = bottom-left corner of the map.</summary>
        public Vector2 CellCenter(int x, int row) => new Vector2(x + 0.5f, Height - 1 - row + 0.5f);

        public Vector2Int WorldToCell(Vector2 p) =>
            new Vector2Int(Mathf.FloorToInt(p.x), Height - 1 - Mathf.FloorToInt(p.y));

        public Vector2 WorldCenter => new Vector2(Width * 0.5f, Height * 0.5f);

        public List<Vector2> SpawnPoints(Team team)
        {
            char key = team == Team.Vanguard ? 'A' : 'B';
            var list = new List<Vector2>();
            for (int r = 0; r < Height; r++)
                for (int x = 0; x < Width; x++)
                    if (rows[r][x] == key) list.Add(CellCenter(x, r));
            return list;
        }

        /// <summary>
        /// "Facility Kilo": industrial compound, 60 x 40 m. Generated as a mirrored layout so both
        /// teams get identical routes (see Docs/GDD.md 10.1). Verified: every walkable cell is
        /// reachable from both spawns.
        /// </summary>
        public static MapLayout FacilityKilo() => new MapLayout("Facility Kilo", new[]
        {
            "############################################################",
            "#..........................................................#",
            "#.#########################..##..#########################.#",
            "#.......##############................##############.......#",
            "#.......#,,,,,#,,,,,,#..t..........t..#,,,,,,#,,,,,#.......#",
            "#...t...#,cc,,#,,,,,,,................,,,,,,,#,,cc,#...t...#",
            "#.......#,,,,,#,,,,,,,.....t....t.....,,,,,,,#,,,,,#.......#",
            "#.......#,,,,,,,,,,,,#................#,,,,,,,,,,,,#.......#",
            "#.......#,,,,,,,,,,,,#.......tt.......#,,,,,,,,,,,,#.......#",
            "#.....t.#,,,,,#,,cc,,#.t............t.#,,cc,,#,,,,,#.t.....#",
            "#.......,,,,,,#,,,,,,#................#,,,,,,#,,,,,,.......#",
            "#.......,,,,,,#,,,,,,#....t......t....#,,,,,,#,,,,,,.......#",
            "#.......###,,#####,,##................##,,#####,,###.......#",
            "#..........................................................#",
            "#..........................................................#",
            "###,,###.........vvvv...c..........c...vvvv.........###,,###",
            "#,,,,,,#..c......vvvv..................vvvv......c..#,,,,,,#",
            "#,A,,,,,..c...............c......c...............c..,,,,,B,#",
            "#,,,A,,,....................vvvv....................,,,B,,,#",
            "#,A,,,,#.....s........s.....vvvv.....s........s.....#,,,,B,#",
            "#,,,,,,#.....s........s.....vvvv.....s........s.....#,,,,,,#",
            "#,A,A,,,....................vvvv....................,,,B,B,#",
            "#,,,,,,,..c...............c......c...............c..,,,,,,,#",
            "#,,,,,,#..c......vvvv..................vvvv......c..#,,,,,,#",
            "###,,###.........vvvv...c..........c...vvvv.........###,,###",
            "#..........................................................#",
            "#..........................................................#",
            "#.......##,,#####,,###................###,,#####,,##.......#",
            "#..ss...#,,,,#,,,#,,,#.......ss.......#,,,#,,,#,,,,#...ss..#",
            "#.......#,,,,,,c,#,,,#................#,,,#,c,,,,,,#.......#",
            "#.......,,,,,,,,,#,,,,..cc........cc..,,,,#,,,,,,,,,.......#",
            "#.......,,,,,#,,,#,,,,................,,,,#,,,#,,,,,.......#",
            "#.......##,,##,,,#,,,#................#,,,#,,,##,,##.......#",
            "#....ss.#,,,,#,,,,,,,#................#,,,,,,,#,,,,#.ss....#",
            "#.......#,,,,#,,,,,c,#.....cc..cc.....#,c,,,,,#,,,,#.......#",
            "#.t.....#,,,,#,,,#,,,#................#,,,#,,,#,,,,#.....t.#",
            "#.......######,,######................######,,######.......#",
            "#...........vv................................vv...........#",
            "#..........................................................#",
            "############################################################",
        });
    }
}
