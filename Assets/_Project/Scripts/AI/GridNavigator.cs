using System.Collections.Generic;
using UnityEngine;

namespace BlackZone
{
    /// <summary>
    /// A* over the map grid (8-way, no corner cutting). Buffers are reused between queries, so
    /// pathfinding allocates nothing except the result points it appends.
    /// </summary>
    public sealed class GridNavigator
    {
        const float Diagonal = 1.41421356f;

        readonly MapLayout map;
        readonly int w, h;
        readonly bool[] walkable;
        readonly float[] g;
        readonly int[] parent;
        readonly int[] visitStamp;
        readonly int[] closedStamp;
        int stamp;

        // binary min-heap (lazy deletion)
        int[] heapNode;
        float[] heapF;
        int heapCount;

        static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
        static readonly int[] Dy = { 0, 0, 1, -1, 1, -1, 1, -1 };

        public MapLayout Map => map;

        public GridNavigator(MapLayout map)
        {
            this.map = map;
            w = map.Width;
            h = map.Height;
            int n = w * h;
            walkable = new bool[n];
            for (int r = 0; r < h; r++)
                for (int x = 0; x < w; x++)
                    walkable[r * w + x] = map.IsWalkable(x, r);
            g = new float[n];
            parent = new int[n];
            visitStamp = new int[n];
            closedStamp = new int[n];
            heapNode = new int[n * 4];
            heapF = new float[n * 4];
        }

        public bool IsWalkable(int x, int r) => x >= 0 && r >= 0 && x < w && r < h && walkable[r * w + x];

        /// <summary>Closest walkable cell to a world point (breadth-limited ring search).</summary>
        public bool TryNearestWalkable(Vector2 world, out Vector2Int cell)
        {
            Vector2Int c = map.WorldToCell(world);
            for (int radius = 0; radius < 6; radius++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                    for (int dx = -radius; dx <= radius; dx++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != radius) continue;
                        if (IsWalkable(c.x + dx, c.y + dy))
                        {
                            cell = new Vector2Int(c.x + dx, c.y + dy);
                            return true;
                        }
                    }
            }
            cell = c;
            return false;
        }

        /// <summary>Random walkable cell centre, optionally restricted to a column range.</summary>
        public Vector2 RandomWalkablePoint(int minX = 0, int maxX = -1)
        {
            if (maxX < 0) maxX = w - 1;
            for (int tries = 0; tries < 200; tries++)
            {
                int x = Random.Range(minX, maxX + 1);
                int r = Random.Range(0, h);
                if (IsWalkable(x, r)) return map.CellCenter(x, r);
            }
            return map.WorldCenter;
        }

        /// <summary>Finds a path and appends world-space cell centres (excluding the start) to <paramref name="result"/>.</summary>
        public bool FindPath(Vector2 fromWorld, Vector2 toWorld, List<Vector2> result)
        {
            result.Clear();
            if (!TryNearestWalkable(fromWorld, out Vector2Int s)) return false;
            if (!TryNearestWalkable(toWorld, out Vector2Int t)) return false;

            int start = s.y * w + s.x, goal = t.y * w + t.x;
            if (start == goal)
            {
                result.Add(map.CellCenter(t.x, t.y));
                return true;
            }

            stamp++;
            heapCount = 0;
            g[start] = 0f;
            parent[start] = -1;
            visitStamp[start] = stamp;
            Push(start, Heuristic(s.x, s.y, t.x, t.y));

            while (heapCount > 0)
            {
                int cur = Pop();
                if (closedStamp[cur] == stamp) continue;
                closedStamp[cur] = stamp;
                if (cur == goal) break;

                int cx = cur % w, cy = cur / w;
                for (int d = 0; d < 8; d++)
                {
                    int nx = cx + Dx[d], ny = cy + Dy[d];
                    if (!IsWalkable(nx, ny)) continue;
                    bool diag = d >= 4;
                    if (diag && (!IsWalkable(cx + Dx[d], cy) || !IsWalkable(cx, cy + Dy[d]))) continue; // no corner cutting

                    int ni = ny * w + nx;
                    if (closedStamp[ni] == stamp) continue;
                    float ng = g[cur] + (diag ? Diagonal : 1f);
                    if (visitStamp[ni] == stamp && ng >= g[ni]) continue;

                    visitStamp[ni] = stamp;
                    g[ni] = ng;
                    parent[ni] = cur;
                    Push(ni, ng + Heuristic(nx, ny, t.x, t.y));
                }
            }

            if (closedStamp[goal] != stamp) return false;

            for (int n = goal; n != start && n >= 0; n = parent[n])
                result.Add(map.CellCenter(n % w, n / w));
            result.Reverse();
            return true;
        }

        static float Heuristic(int ax, int ay, int bx, int by)
        {
            int dx = Mathf.Abs(ax - bx), dy = Mathf.Abs(ay - by);
            return (dx + dy) + (Diagonal - 2f) * Mathf.Min(dx, dy);
        }

        void Push(int node, float f)
        {
            if (heapCount == heapNode.Length)
            {
                System.Array.Resize(ref heapNode, heapNode.Length * 2);
                System.Array.Resize(ref heapF, heapF.Length * 2);
            }
            int i = heapCount++;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (heapF[p] <= f) break;
                heapNode[i] = heapNode[p];
                heapF[i] = heapF[p];
                i = p;
            }
            heapNode[i] = node;
            heapF[i] = f;
        }

        int Pop()
        {
            int result = heapNode[0];
            heapCount--;
            if (heapCount > 0)
            {
                int node = heapNode[heapCount];
                float f = heapF[heapCount];
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1;
                    if (l >= heapCount) break;
                    int r = l + 1;
                    int c = r < heapCount && heapF[r] < heapF[l] ? r : l;
                    if (heapF[c] >= f) break;
                    heapNode[i] = heapNode[c];
                    heapF[i] = heapF[c];
                    i = c;
                }
                heapNode[i] = node;
                heapF[i] = f;
            }
            return result;
        }
    }
}
