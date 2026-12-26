using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Survey the flat plaza and its four side streets once, before the players spawn.
    /// Keep a shoulder's clearance from scenery, including between neighbouring samples.
    /// The grid includes a closed border so the search never needs to wrap at the edges.
    /// </summary>
    sealed class PlazaPaths
    {
        const float Cell = .4f;
        const int Width = 301, Depth = 227, Size = Width * Depth;
        const int Mask = Physics.DefaultRaycastLayers;
        const QueryTriggerInteraction Ignore = QueryTriggerInteraction.Ignore;
        static readonly int[] Steps = { -1, 1, -Width, Width, -Width - 1, -Width + 1, Width - 1, Width + 1 };
        readonly bool[] open = new bool[Size];
        readonly byte[] entry = new byte[Size];
        readonly int[] parent = new int[Size], cost = new int[Size], visited = new int[Size];
        readonly int[] heap = new int[Size], priority = new int[Size], index = new int[Size];
        readonly List<int> chain = new(256);
        int search, count;

        static Vector3 Point(int i) => new((i % Width - Width / 2) * Cell, 0, (i / Width - Depth / 2) * Cell);
        static int At(Vector3 p) => (Mathf.RoundToInt(p.z / Cell) + Depth / 2) * Width
            + Mathf.RoundToInt(p.x / Cell) + Width / 2;

        public PlazaPaths(MarketLayout layout, ErrandLine[] lines)
        {
            for (int z = 1; z < Depth - 1; ++z)
            for (int x = 1; x < Width - 1; ++x)
            {
                int i = z * Width + x;
                var p = Point(i);
                open[i] = Physics.Raycast(p + Vector3.up * .16f, Vector3.down, .31f, Mask, Ignore)
                    && !Physics.CheckCapsule(p + Vector3.up * .70f, p + Vector3.up * 1.24f, .58f, Mask, Ignore);
            }

            // Keep only ground reachable by a pair passing shoulder to shoulder.
            // A 5x5 opening closes single-file gaps without pushing routes away from walls.
            for (int i = 2 * Width + 2; i < Size - 2 * Width - 2; ++i)
            {
                if (!open[i])
                    continue;
                bool wide = true;
                for (int j = -2; j <= 2 && wide; ++j)
                    for (int k = -2; k <= 2; ++k)
                        wide &= open[i + j * Width + k];
                if (wide)
                    for (int j = -2; j <= 2; ++j)
                        for (int k = -2; k <= 2; ++k)
                            cost[i + j * Width + k] = 1;
            }
            for (int i = 0; i < Size; ++i)
                open[i] = cost[i] != 0;

            // Only a customer in line can use the lane. Through traffic leaves both ends clear.
            foreach (var line in lines)
            {
                for (float d = -.6f; d <= line.Length - 1.46f; d += .2f)
                    Reserve(line.Front - line.Face * d, 1.12f);
                int centre = At(line.Entrance);
                for (int j = -5; j <= 5; ++j)
                    for (int k = -5; k <= 5; ++k)
                        if (j * j + k * k <= 25)
                            entry[centre + j * Width + k] = (byte)(1 << (int)line.Kind);
            }
            for (int i = 0; i < layout.HumanStarts.Count; ++i)
                Reserve(layout.HumanStarts[i].position, .94f);

            // Eliminate islands (in particular the closed spaces behind building facades).
            int first = At(lines[0].Entrance);
            if (!open[first])
                return;
            int tail = 0;
            heap[tail++] = first;
            visited[first] = 1;
            for (int head = 0; head < tail; ++head)
            {
                for (int dir = 0; dir < 4; ++dir)
                {
                    int next = heap[head] + Steps[dir];
                    if (!open[next] || visited[next] != 0)
                        continue;
                    heap[tail++] = next;
                    visited[next] = 1;
                }
            }
            for (int i = 0; i < Size; ++i)
                open[i] = visited[i] == 1;
            search = 1;
        }

        void Reserve(Vector3 p, float radius)
        {
            int centre = At(p);
            for (int x = -3; x <= 3; ++x)
            for (int z = -3; z <= 3; ++z)
            {
                int i = centre + z * Width + x;
                if ((Point(i) - p).sqrMagnitude <= radius * radius)
                    open[i] = false;
            }
        }

        public bool Clear(Vector3 p) => Mathf.Abs(p.x) < 60 && Mathf.Abs(p.z) < 45 && open[At(p)];

        public static float Height(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * .16f, Vector3.down, out var hit, .31f, Mask, Ignore)
                ? hit.point.y : 0;

        public bool AwayFromLine(Vector3 p) => Clear(p) && entry[At(p)] == 0;

        public bool Straight(Vector3 a, Vector3 b, int allowed = 15)
        {
            int steps = Mathf.CeilToInt((b - a).magnitude / (Cell * .4f));
            for (int i = 1; i < steps; ++i)
            {
                int cell = At(Vector3.LerpUnclamped(a, b, (float)i / steps));
                if (!open[cell] || (entry[cell] & ~allowed) != 0)
                    return false;
            }
            return true;
        }

        // A* with an indexed min heap. Reuse the grid, heap and backtrace for every walker.
        // When someone gets stuck, price in the nearby pedestrians for this search only.
        public bool Route(Vector3 start, Vector3 end, List<Vector3> corners, List<Walker> traffic = null)
        {
            corners.Clear();
            if (!Clear(start) || !Clear(end))
                return false;
            // Leave room for a customer turning in from either side at the back of a queue.
            int allowed = entry[At(start)] | entry[At(end)];
            if (traffic == null && Straight(start, end, allowed))
            {
                corners.Add(end);
                return true;
            }

            ++search;
            count = 0;
            int source = At(start), destination = At(end);
            Push(source, 0, 0, -1);
            while (count > 0)
            {
                int current = Pop();
                if (current == destination)
                {
                    Smooth(start, end, source, destination, corners, traffic != null, allowed);
                    return true;
                }
                for (int k = 0; k < Steps.Length; ++k)
                {
                    int next = current + Steps[k];
                    if (!open[next] || visited[next] == -search)
                        continue;
                    if (k >= 4 && (!open[current + Steps[k % 2]] || !open[current + Steps[k / 2]]))
                        continue;
                    int distance = cost[current] + (k < 4 ? 10 : 14);
                    // The window in La rotonda has a side exit behind a cafe set.
                    // Give entries a cost, so a trapped shopper can still find the way out.
                    if ((entry[next] & ~allowed) != 0)
                        distance += 36;
                    if (visited[next] == search && cost[next] <= distance)
                        continue;
                    if (traffic != null && (Point(next) - start).sqrMagnitude < 16)
                    {
                        foreach (var walker in traffic)
                            if (walker.Position != start && (walker.Position - Point(next)).sqrMagnitude < 1)
                                distance += 36;
                        if (visited[next] == search && cost[next] <= distance)
                            continue;
                    }
                    int x = Mathf.Abs(next % Width - destination % Width);
                    int z = Mathf.Abs(next / Width - destination / Width);
                    Push(next, distance, distance + 10 * Mathf.Max(x, z) + 4 * Mathf.Min(x, z), current);
                }
            }
            return false;
        }

        void Smooth(Vector3 from, Vector3 end, int source, int destination, List<Vector3> corners, bool detour, int allowed)
        {
            chain.Clear();
            for (int i = destination; i != source; i = parent[i])
                chain.Add(i);
            // Keep the first few metres of an explicit detour, then take long straight segments.
            int keep = detour ? chain.Count - 9 : chain.Count;
            for (int k = chain.Count - 1; k > 0; --k)
            {
                var next = k == 1 ? end : Point(chain[k - 1]);
                if (k <= keep && Straight(from, next, allowed | entry[At(from)]))
                    continue;
                from = Point(chain[k]);
                corners.Add(from);
            }
            corners.Add(end);
        }

        void Place(int slot, int id)
        {
            heap[slot] = id;
            index[id] = slot;
        }

        void Push(int id, int distance, int estimate, int prev)
        {
            int slot = visited[id] == search ? index[id] : count++;
            visited[id] = search;
            cost[id] = distance;
            priority[id] = estimate;
            parent[id] = prev;
            while (slot > 0 && estimate < priority[heap[(slot - 1) / 2]])
            {
                int up = (slot - 1) / 2;
                Place(slot, heap[up]);
                slot = up;
            }
            Place(slot, id);
        }

        int Pop()
        {
            int first = heap[0], last = heap[--count];
            visited[first] = -search;
            int slot = 0;
            while (2 * slot + 1 < count)
            {
                int child = 2 * slot + 1;
                if (child + 1 < count && priority[heap[child + 1]] < priority[heap[child]])
                    ++child;
                if (priority[heap[child]] >= priority[last])
                    break;
                Place(slot, heap[child]);
                slot = child;
            }
            Place(slot, last);
            return first;
        }
    }
}
