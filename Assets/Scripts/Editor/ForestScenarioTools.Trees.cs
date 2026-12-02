using System.Collections.Generic;
using System.IO;
using System.Linq;
using ICX8.Forest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Fills the empty parts of the forest with terrain trees (pine / larch / cedar) so the whole map reads as a forest.
/// Keeps clear: water, castle island / museum, trails, the guide route corridor, the arrival, crossroads and exit.
/// The dense core around the end of the route gets a tighter spacing. Existing trees are never removed.
/// </summary>
public static partial class ForestScenarioTools
{
    const string DensifyRequest = "Logs/ForestScenarioDensify.request";
    static readonly string[] BigTreeNames = { "Pine_Tree", "Larch_Tree", "Cedar_Tree_03" };
    static readonly float[] BigTreeWeights = { .62f, .23f, .15f };

    [MenuItem("Tools/Forest Scenario/Densify Forest (fill empty areas with trees)")]
    public static void DensifyForestMenu() => DensifyForest();

    public static int DensifyForest()
    {
        var manager = Object.FindAnyObjectByType<ForestExperienceManager>();
        var network = Object.FindAnyObjectByType<ForestPathNetwork>(FindObjectsInactive.Include);
        var terrains = Terrain.activeTerrains.ToList();
        if (manager == null || terrains.Count == 0) { Debug.LogError("[ForestSetup] Open Scene MAIN first."); return 0; }

        // ---- spatial masks (XZ) -------------------------------------------------------------
        const float cell = 2f;
        var blocked = new HashSet<long>();
        long K(int x, int z) => ((long)x << 32) ^ (uint)z;
        void Disc(Vector3 p, float r)
        {
            int cx = Mathf.FloorToInt(p.x/cell), cz = Mathf.FloorToInt(p.z/cell), n = Mathf.CeilToInt(r/cell);
            for (int dx=-n;dx<=n;dx++) for (int dz=-n;dz<=n;dz++)
                if ((dx*dx+dz*dz)*cell*cell <= (r+cell)*(r+cell)) blocked.Add(K(cx+dx,cz+dz));
        }
        void Line(Vector3 a, Vector3 b, float r)
        {
            int steps = Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(a,b)/cell));
            for (int s=0;s<=steps;s++) Disc(Vector3.Lerp(a,b,s/(float)steps),r);
        }
        bool Blocked(Vector3 p) => blocked.Contains(K(Mathf.FloorToInt(p.x/cell),Mathf.FloorToInt(p.z/cell)));

        // Water (lake, stream): every triangle footprint plus a shore margin.
        foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            string n = f.name.ToLowerInvariant();
            if (f.sharedMesh == null || !(n.Contains("water") || n.Contains("lake") || n.Contains("stream"))) continue;
            var v = f.sharedMesh.vertices; var t = f.sharedMesh.triangles; var m = f.transform.localToWorldMatrix;
            for (int i=0;i<v.Length;i++) v[i] = m.MultiplyPoint3x4(v[i]);
            for (int i=0;i<t.Length;i+=3)
            {
                Vector3 a=v[t[i]], b=v[t[i+1]], c=v[t[i+2]];
                float x0=Mathf.Min(a.x,Mathf.Min(b.x,c.x)), x1=Mathf.Max(a.x,Mathf.Max(b.x,c.x));
                float z0=Mathf.Min(a.z,Mathf.Min(b.z,c.z)), z1=Mathf.Max(a.z,Mathf.Max(b.z,c.z));
                for (float x=x0;x<=x1+cell;x+=cell) for (float z=z0;z<=z1+cell;z+=cell)
                    if (InTriangle(new Vector2(x,z),a,b,c,cell)) Disc(new Vector3(x,0,z),4f);
            }
        }
        // Trails and their junctions.
        if (network != null)
        {
            foreach (var e in network.edges) for (int i=0;i+1<e.points.Length;i++) Line(e.points[i],e.points[i+1],4f);
            foreach (var node in network.nodes) Disc(node.position,7f);
        }
        // Guide route corridor (robot + user walk side by side), crossroads, exit and arrival.
        var wps = manager.path.waypoints.Where(w => w != null).Select(w => w.transform.position).ToList();
        for (int i=0;i+1<wps.Count;i++) Line(wps[i],wps[i+1],5f);
        foreach (var c in Object.FindObjectsByType<CrossroadTrigger>(FindObjectsSortMode.None)) Disc(c.transform.position,8f);
        foreach (var x in Object.FindObjectsByType<ExitTrigger>(FindObjectsSortMode.None)) Disc(x.transform.position,6f);
        if (manager.forestArrival != null) Disc(manager.forestArrival.position,26f); // orbit + robot spawn (18 m)
        if (manager.player != null && manager.player.origin != null) Disc(manager.player.origin.position,8f);
        // Castle island / museum and the bridge: museum zone box + margin.
        if (manager.museumZone != null)
        {
            var box = manager.museumZone.GetComponent<BoxCollider>();
            var b = box != null ? box.bounds : new Bounds(manager.museumZone.transform.position,Vector3.one*80);
            b.Expand(new Vector3(12,0,12));
            for (float x=b.min.x;x<=b.max.x;x+=cell) for (float z=b.min.z;z<=b.max.z;z+=cell) Disc(new Vector3(x,0,z),0);
        }

        // ---- dense core (end of the route) ----------------------------------------------------
        var denseCenters = new List<Vector3>();
        if (network != null) foreach (var node in network.nodes) if (node.name=="C09"||node.name=="C10"||node.name=="C14") denseCenters.Add(node.position);
        foreach (var x in Object.FindObjectsByType<ExitTrigger>(FindObjectsSortMode.None)) denseCenters.Add(x.transform.position);
        bool Dense(Vector3 p) => denseCenters.Any(c => Flat(c-p).magnitude < 75f);

        // ---- existing big trees (spacing check across terrain borders) -------------------------
        const float treeCell = 5f;
        var existing = new Dictionary<long, List<Vector2>>();
        void AddTree(Vector2 p)
        {
            long k = K(Mathf.FloorToInt(p.x/treeCell),Mathf.FloorToInt(p.y/treeCell));
            if (!existing.TryGetValue(k,out var l)) existing[k] = l = new List<Vector2>();
            l.Add(p);
        }
        bool TreeNear(Vector2 p, float gap)
        {
            int cx = Mathf.FloorToInt(p.x/treeCell), cz = Mathf.FloorToInt(p.y/treeCell);
            for (int dx=-1;dx<=1;dx++) for (int dz=-1;dz<=1;dz++)
                if (existing.TryGetValue(K(cx+dx,cz+dz),out var l)) foreach (var q in l) if ((q-p).sqrMagnitude < gap*gap) return true;
            return false;
        }
        GameObject[] protoPrefabs = BigTreeNames.Select(n => FindTreePrefab(terrains,n)).ToArray();
        if (protoPrefabs.All(p => p == null)) { Debug.LogError("[ForestSetup] No pine / larch / cedar tree prototype found."); return 0; }
        foreach (var t in terrains)
        {
            var d = t.terrainData; Vector3 o = t.transform.position;
            foreach (var tree in d.treeInstances)
            {
                var pf = tree.prototypeIndex < d.treePrototypes.Length ? d.treePrototypes[tree.prototypeIndex].prefab : null;
                if (pf != null && BigTreeNames.Contains(pf.name)) AddTree(new Vector2(o.x+tree.position.x*d.size.x,o.z+tree.position.z*d.size.z));
            }
        }

        // ---- planting -----------------------------------------------------------------------
        var random = new System.Random(20261119);
        int planted = 0, planedDense = 0;
        foreach (var terrain in terrains)
        {
            var data = terrain.terrainData;
            Undo.RegisterCompleteObjectUndo(data,"Densify forest");
            int[] protoIndex = protoPrefabs.Select(pf => EnsurePrototype(data,pf)).ToArray();
            Vector3 o = terrain.transform.position, size = data.size;
            var trees = new List<TreeInstance>(data.treeInstances);
            for (int pass=0;pass<2;pass++) // pass 0: regular spacing everywhere, pass 1: in-fill of the dense core
            {
                float spacing = pass==0 ? 6f : 3.6f;
                for (float x=o.x+spacing*.5f;x<o.x+size.x;x+=spacing)
                for (float z=o.z+spacing*.5f;z<o.z+size.z;z+=spacing)
                {
                    var p = new Vector3(x+Jit(random,spacing*.42f),0,z+Jit(random,spacing*.42f));
                    bool dense = Dense(p);
                    if (pass==1 && !dense) continue;
                    if (random.NextDouble() < (dense ? .08 : .18)) continue; // natural clearings
                    if (p.x<=o.x+1||p.x>=o.x+size.x-1||p.z<=o.z+1||p.z>=o.z+size.z-1) continue;
                    if (Blocked(p)) continue;
                    var flat = new Vector2(p.x,p.z);
                    if (TreeNear(flat,dense ? 2.9f : 4.3f)) continue;
                    float nx=(p.x-o.x)/size.x, nz=(p.z-o.z)/size.z;
                    if (data.GetSteepness(nx,nz) > 34f) continue;
                    float h = data.GetInterpolatedHeight(nx,nz);
                    // Something else stands here (rocks, castle, buildings)? The first hit from above must be the terrain.
                    if (Physics.Raycast(new Vector3(p.x,o.y+h+60,p.z),Vector3.down,out var hit,70f,~0,QueryTriggerInteraction.Ignore) &&
                        !(hit.collider is TerrainCollider) && hit.point.y > o.y+h+.3f) continue;
                    int species = Pick(random); if (protoIndex[species] < 0) species = System.Array.FindIndex(protoIndex,i => i >= 0);
                    float scale = Mathf.Lerp(.82f,1.22f,(float)random.NextDouble());
                    trees.Add(new TreeInstance
                    {
                        prototypeIndex = protoIndex[species],
                        position = new Vector3(nx,h/size.y,nz),
                        widthScale = scale, heightScale = scale*Mathf.Lerp(.92f,1.1f,(float)random.NextDouble()),
                        rotation = (float)(random.NextDouble()*Mathf.PI*2),
                        color = Color.Lerp(Color.white,new Color(.85f,.9f,.82f),(float)random.NextDouble()*.5f),
                        lightmapColor = Color.white,
                    });
                    AddTree(flat); planted++; if (dense) planedDense++;
                }
            }
            data.SetTreeInstances(trees.ToArray(),true);
            terrain.Flush();
            EditorUtility.SetDirty(data);
        }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        EditorSceneManager.SaveScene(manager.gameObject.scene);
        string msg = "[ForestSetup] Densify forest: "+planted+" trees planted ("+planedDense+" in the dense core). Rebake the NavMesh next.";
        Debug.Log(msg);
        File.WriteAllText("Logs/ForestScenarioDensify.txt",msg+"\n");
        return planted;
    }

    /// <summary>Removes the big trees (pine / larch / cedar) within radius of p on every terrain. Returns the count.</summary>
    static int ClearTreesAround(Vector3 p, float radius)
    {
        int removed = 0;
        foreach (var t in Terrain.activeTerrains)
        {
            var d = t.terrainData; Vector3 o = t.transform.position;
            var kept = new List<TreeInstance>(d.treeInstances.Length);
            foreach (var tree in d.treeInstances)
            {
                var pf = tree.prototypeIndex < d.treePrototypes.Length ? d.treePrototypes[tree.prototypeIndex].prefab : null;
                var w = new Vector3(o.x+tree.position.x*d.size.x,0,o.z+tree.position.z*d.size.z);
                if (pf != null && BigTreeNames.Contains(pf.name) && Flat(w-p).magnitude < radius) { removed++; continue; }
                kept.Add(tree);
            }
            if (kept.Count == d.treeInstances.Length) continue;
            Undo.RegisterCompleteObjectUndo(d,"Clear trees");
            d.SetTreeInstances(kept.ToArray(),true); t.Flush(); EditorUtility.SetDirty(d);
        }
        if (removed > 0) AssetDatabase.SaveAssets();
        return removed;
    }

    static float Jit(System.Random r, float a) => ((float)r.NextDouble()*2-1)*a;
    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
    static int Pick(System.Random r)
    {
        double u = r.NextDouble(), acc = 0;
        for (int i=0;i<BigTreeWeights.Length;i++) { acc += BigTreeWeights[i]; if (u < acc) return i; }
        return 0;
    }
    static bool InTriangle(Vector2 p, Vector3 a, Vector3 b, Vector3 c, float tolerance)
    {
        Vector2 A=new Vector2(a.x,a.z), B=new Vector2(b.x,b.z), C=new Vector2(c.x,c.z);
        float d1 = (p.x-B.x)*(A.y-B.y)-(A.x-B.x)*(p.y-B.y);
        float d2 = (p.x-C.x)*(B.y-C.y)-(B.x-C.x)*(p.y-C.y);
        float d3 = (p.x-A.x)*(C.y-A.y)-(C.x-A.x)*(p.y-A.y);
        bool neg = d1<0||d2<0||d3<0, pos = d1>0||d2>0||d3>0;
        if (!(neg && pos)) return true;
        // near an edge counts too (thin stream strips)
        return SegDist(p,A,B)<tolerance || SegDist(p,B,C)<tolerance || SegDist(p,C,A)<tolerance;
    }
    static float SegDist(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab=b-a; float t = ab.sqrMagnitude<1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p-a,ab)/ab.sqrMagnitude);
        return Vector2.Distance(p,a+ab*t);
    }
    static GameObject FindTreePrefab(List<Terrain> terrains, string name)
    {
        foreach (var t in terrains) foreach (var p in t.terrainData.treePrototypes) if (p.prefab != null && p.prefab.name == name) return p.prefab;
        return null;
    }
    static int EnsurePrototype(TerrainData data, GameObject prefab)
    {
        if (prefab == null) return -1;
        var protos = data.treePrototypes;
        for (int i=0;i<protos.Length;i++) if (protos[i].prefab == prefab) return i;
        var list = protos.ToList(); list.Add(new TreePrototype { prefab = prefab, bendFactor = 0 });
        data.treePrototypes = list.ToArray(); data.RefreshPrototypes();
        return list.Count-1;
    }
}
