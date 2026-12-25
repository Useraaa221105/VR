using System;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using Object = UnityEngine.Object;
#endif

namespace Podz
{
    // A prepared mesh of the eight original light shafts. The original shader
    // still animates dust with _Time and computes scattering per eye/position.
    public sealed class PreparedF1Shafts : ScriptableObject
    {
        const string Resource = "Locations/PreparedF1Shafts/Catalog";
        const string VisualName = "F1 interior - warm volumetric shafts";
        const string MaterialName = "Atlas - shaft scattering";
        const int ExpectedVertices = 728, ExpectedTriangles = 1152;
        [SerializeField] Bounds[] layout;
        [SerializeField] GameObject visual;
        [SerializeField] Mesh mesh;
        [SerializeField] Material material;

        bool Matches(Bounds[] rooms, Shader shader)
        {
            if (rooms == null || rooms.Length != 8 || layout == null || layout.Length != 8 ||
                shader == null || mesh == null || material == null || material.shader != shader || visual == null ||
                !visual.activeSelf || visual.transform.childCount != 0 ||
                !visual.transform.localPosition.Equals(Vector3.zero) ||
                !visual.transform.localRotation.Equals(Quaternion.identity) ||
                !visual.transform.localScale.Equals(Vector3.one) ||
                mesh.name != VisualName || mesh.vertexCount != ExpectedVertices || mesh.subMeshCount != 1 ||
                mesh.GetTopology(0) != MeshTopology.Triangles || mesh.GetIndexCount(0) != ExpectedTriangles * 3 ||
                !visual.TryGetComponent<MeshFilter>(out var f) || f.sharedMesh != mesh ||
                !visual.TryGetComponent<MeshRenderer>(out var r) || r.sharedMaterial != material ||
                !r.enabled || r.forceRenderingOff || r.shadowCastingMode != ShadowCastingMode.Off || r.receiveShadows ||
                visual.GetComponents<Component>().Length != 3) return false;
            for (int i = 0; i < rooms.Length; i++) if (!layout[i].Equals(rooms[i])) return false;
            return true;
        }

        internal static void Mount(Transform host, Bounds[] rooms, Shader shader)
        {
            var data = Resources.Load<PreparedF1Shafts>(Resource);
            if (host == null || data == null || !data.Matches(rooms, shader))
                throw new InvalidOperationException("Missing or stale prepared F1 light shafts. Re-bake in Edit Mode.");
            Instantiate(data.visual, host, false).name = VisualName;
            Debug.Log("[Prepared F1 shafts] MOUNT_PASS vertices=728 triangles=1152; persistent mesh/material");
        }

#if UNITY_EDITOR
        const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/PreparedF1Shafts";
        const string CatalogPath = Folder + "/Catalog.asset";
        const string PrefabPath = Folder + "/Shafts.prefab";
        const string ShaderPath = "DungeonRedesign/AtlasLightShafts";

        static void Require(bool ok, string what)
        {
            if (!ok) throw new InvalidOperationException("[Prepared F1 shafts] " + what);
        }

        static Bounds[] SourceRooms()
        {
            var plan = DungeonSourcePlan.Read(1, 0);
            Require(plan.Rooms.Count == 8, "source plan room count");
            var rooms = new Bounds[8];
            for (int i = 0; i < rooms.Length; i++)
            {
                var q = plan.Rooms[i];
                rooms[i] = new Bounds(new Vector3(q.center.x, 0, q.center.z), new Vector3(q.size.x, 0, q.size.z));
            }
            return rooms;
        }

        // Exact editor-only recipe from the previous F1 branch of BuildAtlasShafts.
        static Mesh SourceMesh(Bounds[] rooms)
        {
            var points = new List<Vector3>(); var normals = new List<Vector3>();
            var uv = new List<Vector2>(); var colors = new List<Color>(); var triangles = new List<int>();
            void Shaft(Vector3 top,Vector3 foot,float small,float wide,Color color)
            {
                const int sides=12, steps=6;
                var tangent=(foot-top).normalized;
                var x=Vector3.Cross(tangent,Vector3.forward).normalized;
                var z=Vector3.Cross(tangent,x).normalized;
                int first=points.Count;
                for(int i=0;i<=steps;i++)for(int j=0;j<=sides;j++){
                    float t=i/(float)steps,a=j*Mathf.PI*2/sides;
                    var n=Mathf.Cos(a)*x+Mathf.Sin(a)*z;
                    points.Add(Vector3.Lerp(top,foot,t)+n*Mathf.Lerp(small,wide,t));
                    normals.Add(n);
                    uv.Add(new Vector2(t,j/(float)sides));colors.Add(color);
                }
                for(int i=0;i<steps;i++)for(int j=0;j<sides;j++){
                    var a=first+i*(sides+1)+j;var b=a+sides+1;
                    triangles.Add(a);triangles.Add(a+1);triangles.Add(b+1);
                    triangles.Add(a);triangles.Add(b+1);triangles.Add(b);
                }
            }
            for(int i=0;i<rooms.Length;i++){
                if(i==4 || i==5 || i==6) continue;
                var roomBounds=rooms[i];
                var foot=roomBounds.center+new Vector3(-.18f*roomBounds.extents.x,.04f,.24f*roomBounds.extents.z);
                var top=foot+new Vector3(-2.50f,4.80f,1.50f);
                float energy=i==0 || i==7 ? .060f : .042f;
                Shaft(top,foot,.16f,.92f,new Color(1f,.83f,.52f,energy));
                if(i==0 || i==2 || i==7)
                    Shaft(top+new Vector3(.30f,0,.24f),foot+new Vector3(.88f,0,.54f),.085f,.37f,
                        new Color(1f,.90f,.64f,energy*.68f));
            }
            var m = new Mesh { name = VisualName };
            m.SetVertices(points); m.SetNormals(normals); m.SetUVs(0,uv); m.SetColors(colors); m.SetTriangles(triangles,0);
            return m;
        }

        [MenuItem("Podz/F1/Bake prepared light shafts")]
        public static void Bake()
        {
            PreparedMeshExactStorage.EditOnly();
            var rooms = SourceRooms();
            var shader = Resources.Load<Shader>(ShaderPath);
            Require(shader != null && shader.isSupported, "source shader unavailable");
            var source = SourceMesh(rooms);
            var stock = new Material(shader) { name = MaterialName };
            GameObject go = null;
            try
            {
                Require(source.vertexCount == ExpectedVertices && source.GetIndexCount(0) == ExpectedTriangles * 3,
                    "unexpected source geometry");
                if (!AssetDatabase.IsValidFolder(Folder))
                    Require(!string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets/Game/Dungeon/Locations/Resources/Locations", "PreparedF1Shafts")), "cannot create folder");
                var data = AssetDatabase.LoadAssetAtPath<PreparedF1Shafts>(CatalogPath);
                if (data == null)
                {
                    Require(AssetDatabase.LoadMainAssetAtPath(CatalogPath) == null && AssetDatabase.LoadMainAssetAtPath(PrefabPath) == null,
                        "unexpected existing output");
                    data = CreateInstance<PreparedF1Shafts>(); data.name = "PreparedF1Shafts";
                    AssetDatabase.CreateAsset(data, CatalogPath);
                    AssetDatabase.AddObjectToAsset(source, data); data.mesh = source;
                    AssetDatabase.AddObjectToAsset(stock, data); data.material = stock;
                }
                else
                {
                    Require(data.mesh != null && data.material != null && AssetDatabase.GetAssetPath(data.mesh) == CatalogPath &&
                        AssetDatabase.GetAssetPath(data.material) == CatalogPath && data.visual != null &&
                        AssetDatabase.GetAssetPath(data.visual) == PrefabPath, "existing owned asset identity is invalid");
                    Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.mesh, out string meshGuid, out long meshId) && meshId != 0,
                        "mesh ID absent");
                    Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.material, out string materialGuid, out long materialId) && materialId != 0,
                        "material ID absent");
                    EditorUtility.CopySerialized(source, data.mesh);
                    EditorUtility.CopySerialized(stock, data.material);
                    EditorUtility.SetDirty(data.mesh); EditorUtility.SetDirty(data.material);
                    Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.mesh, out string mg, out long mi) && mg == meshGuid && mi == meshId &&
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data.material, out string tg, out long ti) && tg == materialGuid && ti == materialId,
                        "subasset ID changed");
                }
                data.layout = rooms;
                go = new GameObject(VisualName);
                go.AddComponent<MeshFilter>().sharedMesh = data.mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = data.material;
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                data.visual = PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
                Require(data.visual != null, "cannot save prefab");
                EditorUtility.SetDirty(data); AssetDatabase.SaveAssets();
            }
            finally
            {
                if (go != null) Object.DestroyImmediate(go);
                if (source != null && !EditorUtility.IsPersistent(source)) Object.DestroyImmediate(source);
                if (stock != null && !EditorUtility.IsPersistent(stock)) Object.DestroyImmediate(stock);
            }
            Verify();
        }

        [MenuItem("Podz/F1/Verify prepared light shafts")]
        public static void Verify()
        {
            PreparedMeshExactStorage.EditOnly();
            var rooms = SourceRooms(); var shader = Resources.Load<Shader>(ShaderPath);
            var data = AssetDatabase.LoadAssetAtPath<PreparedF1Shafts>(CatalogPath);
            Require(data != null && data.Matches(rooms, shader), "catalog/renderer/layout mismatch");
            Require(AssetDatabase.GetAssetPath(data.mesh) == CatalogPath && AssetDatabase.GetAssetPath(data.material) == CatalogPath &&
                AssetDatabase.GetAssetPath(data.visual) == PrefabPath, "reference outside owned assets");
            var expected = SourceMesh(rooms); var stock = new Material(shader);
            try
            {
                // Byte-identical positions, normals, UV, colors, indices and bounds.
                PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(expected), PreparedMeshExactStorage.Read(data.mesh));
                // The custom shader exposes no material properties. Its uniforms,
                // additive blend, culling, queue and animated scattering are unchanged.
                Require(shader.GetPropertyCount() == 0 && data.material.renderQueue == stock.renderQueue &&
                    data.material.enableInstancing == stock.enableInstancing && data.material.doubleSidedGI == stock.doubleSidedGI &&
                    data.material.globalIlluminationFlags == stock.globalIlluminationFlags &&
                    string.Join("|", data.material.shaderKeywords) == string.Join("|", stock.shaderKeywords), "material defaults changed");
            }
            finally { Object.DestroyImmediate(expected); Object.DestroyImmediate(stock); }
            Debug.Log("[Prepared F1 shafts] VERIFY_PASS vertices=728 triangles=1152; exact indexed buffers and material defaults");
        }
#endif
    }
}
