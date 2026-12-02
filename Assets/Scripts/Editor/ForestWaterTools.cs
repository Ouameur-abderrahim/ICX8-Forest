using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>Bakes the painted trail into a shallow stream, only in Main's own terrain copy.</summary>
public static class ForestWaterTools
{
    const string ScenePath = "Assets/Silver_Cats/Hand_Painted_Nature_Kit_LITE/ICX8 forest/Scene MAIN.unity";
    const string Folder = "Assets/ForestWater";
    const string Work = "Library/ForestWaterWork/";
    const float Shore = 0.08f;
    [MenuItem("Tools/Forest/Replace Trail With Water")]
    public static void Convert()
    {
        var scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
            throw new InvalidOperationException("Open Scene MAIN in edit mode first.");
        foreach (var root in scene.GetRootGameObjects())
            if (root.name == "Forest Stream - former trail")
                throw new InvalidOperationException("The stream is already baked in Main.");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(Folder + "/ForestStream.shader");
        if (shader == null || ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Water shader is missing or has compile errors.");
        Directory.CreateDirectory(Work);
        File.Copy(ScenePath, Work + "Main-before-water.unity", true);
        File.WriteAllText(Work + "result.txt", "RUNNING: tracing painted road layers");
        var waterRoot = new GameObject("Forest Stream - former trail");
        Undo.RegisterCreatedObjectUndo(waterRoot, "Replace trail with stream");
        var material = new Material(shader) { name = "Forest Stream - teal water" };
        AssetDatabase.CreateAsset(material, Folder + "/ForestStream.mat");
        int count = 0, triangles = 0;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var terrain in root.GetComponentsInChildren<Terrain>())
        {
            var original = terrain.terrainData;
            var roads = new List<int>();
            int ground = -1;
            for (int l = 0; l < original.terrainLayers.Length; l++)
            {
                string name = original.terrainLayers[l].name;
                if (name.IndexOf("Road", StringComparison.OrdinalIgnoreCase) >= 0) roads.Add(l);
                if (name.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0) ground = l;
            }
            if (roads.Count == 0) continue;
            if (ground < 0) throw new InvalidOperationException("No ground layer for the stream bed.");
            int w = original.alphamapWidth, h = original.alphamapHeight;
            var alpha = original.GetAlphamaps(0, 0, w, h);
            var mask = new float[h,w];
            int minX = w, maxX = 0, minZ = h, maxZ = 0;
            for (int z = 0; z < h; z++) for (int x = 0; x < w; x++)
            {
                foreach (int l in roads) mask[z,x] += alpha[z,x,l];
                if (mask[z,x] <= Shore) continue;
                minX = Mathf.Min(minX,x); maxX = Mathf.Max(maxX,x);
                minZ = Mathf.Min(minZ,z); maxZ = Mathf.Max(maxZ,z);
            }
            if (minX > maxX) continue;
            // Bake the surface from the original elevations before carving the shallow bed.
            var mesh = BuildSurface(original, mask, minX, maxX, minZ, maxZ);
            if (mesh.vertexCount == 0) throw new InvalidOperationException("Empty stream mesh.");
            AssetDatabase.CreateAsset(mesh, Folder + "/" + terrain.name + "_StreamMesh.asset");
            var water = new GameObject("Water - " + terrain.name, typeof(MeshFilter), typeof(MeshRenderer));
            water.layer = 4; // Water: no solid collider, and no obstruction of the follow camera.
            water.transform.SetParent(waterRoot.transform, false);
            water.transform.position = terrain.transform.position;
            water.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = water.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            triangles += mesh.triangles.Length / 3;

            string path = Folder + "/" + terrain.name + "_StreamTerrain.asset";
            if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), path))
                throw new IOException("Could not copy terrain for Main: " + path);
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            for (int z = 0; z < h; z++) for (int x = 0; x < w; x++)
                foreach (int l in roads) { alpha[z,x,ground] += alpha[z,x,l]; alpha[z,x,l] = 0; }
            data.SetAlphamaps(0,0,alpha);
            int hr = data.heightmapResolution;
            var heights = data.GetHeights(0,0,hr,hr);
            for (int z = 0; z < hr; z++) for (int x = 0; x < hr; x++)
            {
                float strength = Sample(mask, x/(float)(hr-1), z/(float)(hr-1));
                float depth = Mathf.SmoothStep(0, 0.45f, Mathf.InverseLerp(Shore, 0.7f, strength));
                heights[z,x] -= depth/data.size.y;
            }
            data.SetHeights(0,0,heights);
            // Remove grass tufts and trees only where the former trail becomes water.
            int dr = data.detailResolution;
            for (int l = 0; l < data.detailPrototypes.Length; l++)
            {
                var detail = data.GetDetailLayer(0,0,dr,dr,l);
                for(int z=0;z<dr;z++) for(int x=0;x<dr;x++)
                    if(Sample(mask,(x+0.5f)/dr,(z+0.5f)/dr)>Shore) detail[z,x]=0;
                data.SetDetailLayer(0,0,l,detail);
            }
            var trees = new List<TreeInstance>();
            foreach (var tree in data.treeInstances)
                if(Sample(mask,tree.position.x,tree.position.z)<=Shore) trees.Add(tree);
            data.treeInstances = trees.ToArray();
            Undo.RecordObject(terrain, "Assign Main stream terrain");
            terrain.terrainData = data;
            var collider = terrain.GetComponent<TerrainCollider>();
            if(collider != null) { Undo.RecordObject(collider,"Update stream ground collider"); collider.terrainData = data; }
            terrain.Flush();
            EditorUtility.SetDirty(data);
            count++;
        }
        if(count == 0) throw new InvalidOperationException("No painted trail was found in Main.");
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Work + "result.txt", "SUCCESS\nTerrains converted: " + count + "\nWater triangles: " + triangles +
            "\nRoad paint removed; shallow bed carved; grass cleared; terrain/collider references saved.\nOriginal terrain assets preserved.\nShader errors: " + ShaderUtil.ShaderHasError(shader));
        RenderPreview(scene);
    }

    static float Sample(float[,] a, float u, float v)
    {
        float x = Mathf.Clamp01(u)*(a.GetLength(1)-1), z = Mathf.Clamp01(v)*(a.GetLength(0)-1);
        int ix = (int)x, iz = (int)z;
        int nx = Mathf.Min(ix+1,a.GetLength(1)-1), nz = Mathf.Min(iz+1,a.GetLength(0)-1);
        return Mathf.Lerp(Mathf.Lerp(a[iz,ix],a[iz,nx],x-ix),Mathf.Lerp(a[nz,ix],a[nz,nx],x-ix),z-iz);
    }

    struct Point { public Vector2 uv; public float weight; public Point(Vector2 p,float w) { uv=p; weight=w; } }
    static Mesh BuildSurface(TerrainData data, float[,] mask, int minX,int maxX,int minZ,int maxZ)
    {
        int w=mask.GetLength(1), h=mask.GetLength(0);
        var vertices=new List<Vector3>(); var colors=new List<Color>(); var indices=new List<int>();
        // Clip every boundary triangle against the painted mask, preserving organic banks.
        Action<Point,Point,Point> triangle=(a,b,c)=>
        {
            var input=new[]{a,b,c}; var polygon=new List<Point>(4);
            for(int i=0;i<3;i++)
            {
                Point p=input[i], q=input[(i+1)%3];
                bool pin=p.weight>Shore, qin=q.weight>Shore;
                if(pin) polygon.Add(p);
                if(pin!=qin) polygon.Add(new Point(Vector2.Lerp(p.uv,q.uv,(Shore-p.weight)/(q.weight-p.weight)),Shore));
            }
            if(polygon.Count<3) return;
            int start=vertices.Count;
            foreach(var p in polygon)
            {
                float y=data.GetInterpolatedHeight(p.uv.x,p.uv.y)+0.035f;
                vertices.Add(new Vector3(p.uv.x*data.size.x,y,p.uv.y*data.size.z));
                float depth=Mathf.InverseLerp(Shore,0.8f,p.weight);
                colors.Add(new Color(depth,0,0,Mathf.Clamp01((p.weight-Shore)/0.17f)));
            }
            for(int i=1;i<polygon.Count-1;i++) { indices.Add(start); indices.Add(start+i); indices.Add(start+i+1); }
        };
        for(int z=Mathf.Max(0,minZ-1);z<Mathf.Min(h-1,maxZ+1);z++)
        for(int x=Mathf.Max(0,minX-1);x<Mathf.Min(w-1,maxX+1);x++)
        {
            var a=new Point(new Vector2(x/(float)(w-1),z/(float)(h-1)),mask[z,x]);
            var b=new Point(new Vector2(x/(float)(w-1),(z+1)/(float)(h-1)),mask[z+1,x]);
            var c=new Point(new Vector2((x+1)/(float)(w-1),(z+1)/(float)(h-1)),mask[z+1,x+1]);
            var d=new Point(new Vector2((x+1)/(float)(w-1),z/(float)(h-1)),mask[z,x+1]);
            triangle(a,b,c); triangle(a,c,d);
        }
        var mesh=new Mesh { name="Forest stream surface", indexFormat=IndexFormat.UInt32 };
        mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals(); mesh.RecalculateBounds();
        return mesh;
    }

    static void RenderPreview(Scene scene)
    {
        Camera source=null;
        foreach(var root in scene.GetRootGameObjects()) foreach(var c in root.GetComponentsInChildren<Camera>(true))
            if(c.name.StartsWith("Screenshot_FOREST")) source=c;
        if(source==null) return;
        var go=new GameObject("Temporary stream preview");
        var camera=go.AddComponent<Camera>(); camera.CopyFrom(source);
        camera.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
        camera.enabled=false;
        var rt=new RenderTexture(1280,720,24);
        var previous=RenderTexture.active;
        try
        {
            camera.targetTexture=rt; camera.Render(); RenderTexture.active=rt;
            var image=new Texture2D(1280,720,TextureFormat.RGB24,false);
            image.ReadPixels(new Rect(0,0,1280,720),0,0); image.Apply();
            File.WriteAllBytes(Work+"stream-preview.png",image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
        }
        finally { RenderTexture.active=previous; camera.targetTexture=null; rt.Release(); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go); }
    }
}
