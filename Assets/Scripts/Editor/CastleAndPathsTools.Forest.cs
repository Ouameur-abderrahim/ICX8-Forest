using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Forest-wide extension of the castle build: a secondary trail network covering all terrains
/// (junctions, loops and dead ends joined to the start and to the castle bridge) and trees planted
/// in the empty areas between trails.
/// </summary>
public static partial class CastleAndPathsTools
{
    const float WaterCell = 4f;
    const float GridSpacing = 72f;
    static HashSet<long> s_Water = new HashSet<long>();

    static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    // ------------------------------------------------------------------ stream mask

    static HashSet<long> BuildWaterMask(Scene scene)
    {
        var mask = new HashSet<long>();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith("Water") || filter.sharedMesh == null)
                    continue;
                var mesh = filter.sharedMesh;
                var vertices = mesh.vertices;
                var triangles = mesh.triangles;
                var matrix = filter.transform.localToWorldMatrix;
                for (int i = 0; i < vertices.Length; i++)
                    vertices[i] = matrix.MultiplyPoint3x4(vertices[i]);
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                    int x0 = Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)) / WaterCell);
                    int x1 = Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x)) / WaterCell);
                    int z0 = Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)) / WaterCell);
                    int z1 = Mathf.FloorToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z)) / WaterCell);
                    for (int x = x0; x <= x1; x++)
                        for (int z = z0; z <= z1; z++)
                            mask.Add(Key(x, z));
                }
            }
        return mask;
    }

    static bool NearWater(float x, float z)
    {
        if (s_Water == null || s_Water.Count == 0) return false;
        int cx = Mathf.FloorToInt(x / WaterCell), cz = Mathf.FloorToInt(z / WaterCell);
        for (int dx = -1; dx <= 1; dx++)
            for (int dz = -1; dz <= 1; dz++)
                if (s_Water.Contains(Key(cx + dx, cz + dz)))
                    return true;
        return false;
    }

    // ------------------------------------------------------------------ forest-wide trails

    sealed class UnionFind
    {
        readonly int[] m_Parent;
        public UnionFind(int n) { m_Parent = new int[n]; for (int i = 0; i < n; i++) m_Parent[i] = i; }
        public int Find(int i) { while (m_Parent[i] != i) i = m_Parent[i] = m_Parent[m_Parent[i]]; return i; }
        public void Union(int a, int b) { m_Parent[Find(a)] = Find(b); }
    }

    static void ExtendNetworkAcrossForest(Scene scene, List<Terrain> terrains, CastleInfo info, ForestPathNetwork network)
    {
        var random = new System.Random(4242);
        int startIndex = network.nodes.FindIndex(n => n.kind == ForestPathNetwork.NodeKind.Start);
        int goalIndex = network.nodes.FindIndex(n => n.kind == ForestPathNetwork.NodeKind.Goal);

        // All node positions (experiment nodes first) and trail polylines already laid out.
        var positions = new List<Vector3>();
        foreach (var n in network.nodes) positions.Add(Flat(n.position));
        int baseCount = positions.Count;
        var placed = new List<Vector3[]>();
        var placedEnds = new List<(int, int)>();
        foreach (var e in network.edges) { placed.Add(e.points); placedEnds.Add((e.a, e.b)); }

        // 1. Candidate junctions on a jittered grid over every terrain.
        foreach (var terrain in terrains)
        {
            Vector3 pos = terrain.transform.position, size = terrain.terrainData.size;
            for (float gx = pos.x + GridSpacing * 0.5f; gx < pos.x + size.x; gx += GridSpacing)
                for (float gz = pos.z + GridSpacing * 0.5f; gz < pos.z + size.z; gz += GridSpacing)
                {
                    var p = new Vector3(gx + Jitter(random, 18f), 0f, gz + Jitter(random, 18f));
                    if (!ValidNode(terrains, info, p, positions, placed)) continue;
                    positions.Add(p);
                }
        }

        // 2. Candidate trails between neighbouring junctions, plus connectors to the start, the castle and a few
        //    mid-route junctions of the experiment network (so forest loops exist, not only out-and-back trips).
        var connectors = new Dictionary<int, int> { { startIndex, 1 }, { goalIndex, 2 } };
        foreach (var name in new[] { "J3", "J5", "K2" })
        {
            int index = network.nodes.FindIndex(n => n.name == name);
            if (index >= 0) connectors[index] = 1;
        }
        var candidates = new List<(float, int, int)>();
        for (int i = baseCount; i < positions.Count; i++)
        {
            for (int j = i + 1; j < positions.Count; j++)
            {
                float d = (positions[i] - positions[j]).magnitude;
                if (d < GridSpacing * 1.6f) candidates.Add((d, i, j));
            }
            foreach (int special in connectors.Keys)
            {
                float d = (positions[i] - positions[special]).magnitude;
                if (d < 150f) candidates.Add((d, special, i));
            }
        }
        candidates.Sort((x, y) => x.Item1.CompareTo(y.Item1));

        var union = new UnionFind(positions.Count);
        union.Union(startIndex, goalIndex); // already joined by the experiment network
        foreach (var (a, b) in placedEnds) union.Union(a, b);
        var accepted = new List<(int, int, Vector3[])>();
        var degree = new int[positions.Count];
        var links = new Dictionary<int, int>();

        bool TryAdd(int a, int b, bool requireNewComponent)
        {
            if (requireNewComponent && union.Find(a) == union.Find(b)) return false;
            bool goal = a == goalIndex || b == goalIndex;
            foreach (int end in new[] { a, b })
                if (connectors.TryGetValue(end, out int limit) && links.TryGetValue(end, out int used) && used >= limit)
                    return false;
            if (degree[a] >= 4 || degree[b] >= 4) return false;
            var poly = TrailPolyline(positions[a], positions[b], 500 + a * 131 + b);
            if (!TrailAcceptable(terrains, info, poly, a, b, positions, placed, placedEnds, goal ? positions[goalIndex] : (Vector3?)null))
                return false;
            accepted.Add((a, b, poly));
            placed.Add(poly);
            placedEnds.Add((a, b));
            degree[a]++; degree[b]++;
            foreach (int end in new[] { a, b })
                if (connectors.ContainsKey(end)) links[end] = links.TryGetValue(end, out int used) ? used + 1 : 1;
            union.Union(a, b);
            return true;
        }

        // Spanning tree first (every junction reachable), then extra loops for alternative routes.
        foreach (var (_, a, b) in candidates) TryAdd(a, b, true);
        // Guaranteed loop connectors: closest acceptable trail from each mid-route / goal connector.
        foreach (int special in connectors.Keys)
        {
            if (special == startIndex) continue;
            foreach (var (_, a, b) in candidates)
                if ((a == special || b == special) && TryAdd(a, b, false)) break;
        }
        foreach (var (_, a, b) in candidates)
            if (random.NextDouble() < 0.4) TryAdd(a, b, false);

        // 3. Register nodes that got at least one trail.
        var remap = new Dictionary<int, int>();
        int junctionNumber = 1, deadEndNumber = 1;
        for (int i = baseCount; i < positions.Count; i++)
        {
            if (degree[i] == 0) continue;
            bool deadEnd = degree[i] == 1;
            remap[i] = network.nodes.Count;
            network.nodes.Add(new ForestPathNetwork.Node
            {
                name = deadEnd ? $"Impasse {deadEndNumber++:00}" : $"C{junctionNumber++:00}",
                kind = deadEnd ? ForestPathNetwork.NodeKind.DeadEnd : ForestPathNetwork.NodeKind.Junction,
                position = positions[i],
            });
        }

        // 4. Carve and register trails.
        var roadLayer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(RoadLayerPath);
        for (int k = 0; k < accepted.Count; k++)
        {
            EditorUtility.DisplayProgressBar("Castle & paths", $"Forest trail {k + 1}/{accepted.Count}",
                0.7f + 0.13f * k / accepted.Count);
            var (a, b, poly) = accepted[k];
            CarveTrail(terrains, poly, roadLayer);
            int na = a < baseCount ? a : remap[a];
            int nb = b < baseCount ? b : remap[b];
            float length = 0f;
            for (int i = 0; i < poly.Length; i++)
            {
                poly[i].y = GroundHeight(terrains, poly[i], 0f);
                if (i > 0) length += Vector3.Distance(poly[i - 1], poly[i]);
            }
            network.edges.Add(new ForestPathNetwork.Edge { a = na, b = nb, points = poly, length = length });
        }
        for (int i = baseCount; i < network.nodes.Count; i++)
        {
            CarveClearing(terrains, network.nodes[i].position, 4.5f, roadLayer);
            var n = network.nodes[i];
            n.position.y = GroundHeight(terrains, n.position, 0f);
        }
        Debug.Log($"Forest trails: {network.nodes.Count - baseCount} new junctions/dead ends, {accepted.Count} new trails.");
    }

    static float Jitter(System.Random random, float amount) => (float)(random.NextDouble() * 2 - 1) * amount;

    static bool ValidNode(List<Terrain> terrains, CastleInfo info, Vector3 p, List<Vector3> nodes, List<Vector3[]> trails)
    {
        foreach (var offset in new[] { Vector3.zero, Vector3.right * 20f, Vector3.left * 20f, Vector3.forward * 20f, Vector3.back * 20f })
            if (float.IsNaN(GroundHeight(terrains, p + offset, float.NaN))) return false;
        if (LakeRadius(info, p) < 1.25f || NearWater(p.x, p.z)) return false;
        if (Steepness(terrains, p) > 28f) return false;
        foreach (var n in nodes) if ((n - p).magnitude < 30f) return false;
        foreach (var t in trails) if (FlatDistance(t, p) < 25f) return false;
        return true;
    }

    static bool TrailAcceptable(List<Terrain> terrains, CastleInfo info, Vector3[] poly, int a, int b,
        List<Vector3> nodes, List<Vector3[]> placed, List<(int, int)> placedEnds, Vector3? goal)
    {
        Vector3 pa = poly[0], pb = poly[poly.Length - 1];
        int water = 0;
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        foreach (var p in poly)
        {
            if (float.IsNaN(GroundHeight(terrains, p, float.NaN))) return false;
            bool nearGoal = goal.HasValue && (p - goal.Value).magnitude < 15f;
            if (!nearGoal && LakeRadius(info, p) < 1.12f) return false;
            if (NearWater(p.x, p.z) && ++water > 10) return false; // fords are fine, running along the stream is not
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.z); maxZ = Mathf.Max(maxZ, p.z);
        }

        // Stay clear of other junctions (no unlogged crossings through a node zone).
        for (int i = 0; i < nodes.Count; i++)
            if (i != a && i != b && FlatDistance(poly, nodes[i]) < 12f) return false;

        // No crossing / running alongside existing trails (except near the shared end nodes).
        for (int e = 0; e < placed.Count; e++)
        {
            var other = placed[e];
            var ends = placedEnds[e];
            if (!BoundsOverlap(other, minX - 12f, maxX + 12f, minZ - 12f, maxZ + 12f)) continue;
            bool shared = ends.Item1 == a || ends.Item2 == a || ends.Item1 == b || ends.Item2 == b;
            foreach (var p in poly)
            {
                if (shared && (Flat(p - pa).magnitude < 14f || Flat(p - pb).magnitude < 14f)) continue;
                if (FlatDistance(other, p) < 10f) return false;
            }
            // Distinct directions where two trails leave the same node.
            if (shared)
                foreach (int node in new[] { a, b })
                {
                    if (ends.Item1 != node && ends.Item2 != node) continue;
                    Vector3 mine = Direction(poly, node == a);
                    Vector3 theirs = Direction(other, ends.Item1 == node);
                    if (Vector3.Angle(mine, theirs) < 35f) return false;
                }
        }
        return true;
    }

    static Vector3 Direction(Vector3[] poly, bool fromStart)
    {
        int i0 = fromStart ? 0 : poly.Length - 1;
        int i1 = fromStart ? Mathf.Min(5, poly.Length - 1) : Mathf.Max(0, poly.Length - 6);
        return Flat(poly[i1] - poly[i0]).normalized;
    }

    static bool BoundsOverlap(Vector3[] poly, float minX, float maxX, float minZ, float maxZ)
    {
        foreach (var p in poly)
            if (p.x >= minX && p.x <= maxX && p.z >= minZ && p.z <= maxZ) return true;
        return false;
    }

    static float FlatDistance(Vector3[] poly, Vector3 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < poly.Length - 1; i++)
            best = Mathf.Min(best, DistanceToSegment(Flat(p), Flat(poly[i]), Flat(poly[i + 1])));
        return best;
    }

    static float Steepness(List<Terrain> terrains, Vector3 p)
    {
        foreach (var terrain in terrains)
        {
            Vector3 pos = terrain.transform.position, size = terrain.terrainData.size;
            if (p.x >= pos.x && p.x <= pos.x + size.x && p.z >= pos.z && p.z <= pos.z + size.z)
                return terrain.terrainData.GetSteepness((p.x - pos.x) / size.x, (p.z - pos.z) / size.z);
        }
        return 90f;
    }

    // ------------------------------------------------------------------ trees

    static int ScatterTrees(Scene scene, List<Terrain> terrains, CastleInfo info, ForestPathNetwork network)
    {
        const float trailCell = 1.5f, treeCell = 5f, spacing = 7f, minTreeGap = 4.5f, trailGap = 4.5f;

        // Trail occupancy (cells within trailGap of any trail point).
        var trail = new HashSet<long>();
        int reach = Mathf.CeilToInt(trailGap / trailCell);
        foreach (var edge in network.edges)
            for (int i = 0; i < edge.points.Length - 1; i++)
            {
                Vector3 a = edge.points[i], b = edge.points[i + 1];
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b)));
                for (int s = 0; s <= steps; s++)
                {
                    Vector3 p = Vector3.Lerp(a, b, s / (float)steps);
                    int cx = Mathf.FloorToInt(p.x / trailCell), cz = Mathf.FloorToInt(p.z / trailCell);
                    for (int dx = -reach; dx <= reach; dx++)
                        for (int dz = -reach; dz <= reach; dz++)
                            trail.Add(Key(cx + dx, cz + dz));
                }
            }
        foreach (var node in network.nodes)
        {
            int cx = Mathf.FloorToInt(node.position.x / trailCell), cz = Mathf.FloorToInt(node.position.z / trailCell);
            int r = Mathf.CeilToInt(7f / trailCell);
            for (int dx = -r; dx <= r; dx++)
                for (int dz = -r; dz <= r; dz++)
                    trail.Add(Key(cx + dx, cz + dz));
        }

        // Keep the start / hyena den open.
        var open = new List<Vector3>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Player Start") open.Add(root.transform.position);
            if (root.name.StartsWith("Hyenas")) foreach (Transform t in root.transform) open.Add(t.position);
        }

        // Reference prototypes for terrains that have none.
        Terrain reference = null;
        foreach (var t in terrains)
            if (reference == null || t.terrainData.treePrototypes.Length > reference.terrainData.treePrototypes.Length)
                reference = t;
        if (reference == null || reference.terrainData.treePrototypes.Length == 0)
        {
            Debug.LogWarning("No tree prototypes on any terrain; no trees planted.");
            return 0;
        }

        // Existing trees across all terrains (spacing check works across terrain borders).
        var existing = new Dictionary<long, List<Vector2>>();
        void AddTree(Vector2 p)
        {
            long k = Key(Mathf.FloorToInt(p.x / treeCell), Mathf.FloorToInt(p.y / treeCell));
            if (!existing.TryGetValue(k, out var list)) existing[k] = list = new List<Vector2>();
            list.Add(p);
        }
        bool TreeNear(Vector2 p)
        {
            int cx = Mathf.FloorToInt(p.x / treeCell), cz = Mathf.FloorToInt(p.y / treeCell);
            for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                    if (existing.TryGetValue(Key(cx + dx, cz + dz), out var list))
                        foreach (var q in list)
                            if ((q - p).sqrMagnitude < minTreeGap * minTreeGap) return true;
            return false;
        }
        foreach (var t in terrains)
        {
            Vector3 pos = t.transform.position, size = t.terrainData.size;
            foreach (var tree in t.terrainData.treeInstances)
                AddTree(new Vector2(pos.x + tree.position.x * size.x, pos.z + tree.position.z * size.z));
        }

        var random = new System.Random(777);
        int planted = 0;
        foreach (var terrain in terrains)
        {
            var data = terrain.terrainData;
            if (data.treePrototypes.Length == 0)
            {
                var copies = new List<TreePrototype>();
                foreach (var proto in reference.terrainData.treePrototypes)
                    copies.Add(new TreePrototype { prefab = proto.prefab, bendFactor = proto.bendFactor, navMeshLod = proto.navMeshLod });
                data.treePrototypes = copies.ToArray();
                data.RefreshPrototypes();
            }

            // Mix of species / sizes copied from the trees already present (falls back to the reference terrain).
            var samples = new List<TreeInstance>(data.treeInstances);
            if (samples.Count == 0)
                foreach (var tree in reference.terrainData.treeInstances)
                    if (tree.prototypeIndex < data.treePrototypes.Length) samples.Add(tree);
            if (samples.Count == 0)
                for (int i = 0; i < data.treePrototypes.Length; i++)
                    samples.Add(new TreeInstance { prototypeIndex = i, widthScale = 1f, heightScale = 1f });

            Vector3 pos = terrain.transform.position, size = data.size;
            var trees = new List<TreeInstance>(data.treeInstances);
            for (float x = pos.x + spacing * 0.5f; x < pos.x + size.x; x += spacing)
                for (float z = pos.z + spacing * 0.5f; z < pos.z + size.z; z += spacing)
                {
                    if (random.NextDouble() < 0.2) continue; // natural gaps
                    var p = new Vector3(x + Jitter(random, 2.8f), 0f, z + Jitter(random, 2.8f));
                    if (p.x <= pos.x + 1f || p.x >= pos.x + size.x - 1f || p.z <= pos.z + 1f || p.z >= pos.z + size.z - 1f) continue;
                    if (trail.Contains(Key(Mathf.FloorToInt(p.x / trailCell), Mathf.FloorToInt(p.z / trailCell)))) continue;
                    if (LakeRadius(info, p) < 1.12f || NearWater(p.x, p.z)) continue;
                    bool blocked = false;
                    foreach (var o in open) blocked |= Flat(o - p).magnitude < 15f;
                    if (blocked) continue;
                    var flat = new Vector2(p.x, p.z);
                    if (TreeNear(flat)) continue;
                    float nx = (p.x - pos.x) / size.x, nz = (p.z - pos.z) / size.z;
                    if (data.GetSteepness(nx, nz) > 33f) continue;

                    var model = samples[random.Next(samples.Count)];
                    float scale = Mathf.Lerp(0.88f, 1.12f, (float)random.NextDouble());
                    trees.Add(new TreeInstance
                    {
                        prototypeIndex = model.prototypeIndex,
                        position = new Vector3(nx, data.GetInterpolatedHeight(nx, nz) / size.y, nz),
                        widthScale = Mathf.Max(0.3f, model.widthScale) * scale,
                        heightScale = Mathf.Max(0.3f, model.heightScale) * scale,
                        rotation = (float)(random.NextDouble() * Mathf.PI * 2f),
                        color = Color.white,
                        lightmapColor = Color.white,
                    });
                    AddTree(flat);
                    planted++;
                }
            data.SetTreeInstances(trees.ToArray(), true);
        }
        return planted;
    }
}
