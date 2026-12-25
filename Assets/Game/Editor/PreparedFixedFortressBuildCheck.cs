#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Podz.EditorTools
{
    // Validate the actual deliverable, not the former random-layout authoring banks.
    // Read-only: no scene creation, SaveAssets, import, Play Mode or profile access.
    public sealed class PreparedFixedFortressBuildCheck : IPreprocessBuildWithReport
    {
        const string Root = "Assets/Game/Dungeon/Locations/Resources/Locations/";
        const string Folder = Root + "PreparedFixedFortress/";
        const string CatalogPath = Folder + "Catalog.asset";
        static readonly string[] OldBanks = {
            "PreparedFortressBeds", "PreparedFortressNear", "PreparedFortressBlueVistas",
            "PreparedFortressVista", "PreparedFortressPanorama",
            "PreparedFortressRooms", "PreparedFortressPassages"
        };
        public int callbackOrder => -79;
        public void OnPreprocessBuild(BuildReport report)
        {
            try { Validate(); }
            catch (Exception e) { throw new BuildFailedException("[Fixed fortress] " + e.Message); }
        }

        [MenuItem("Tools/Podz/Fortress/Validate permanent visual catalogue")]
        public static void Check() => Debug.Log(Validate());

        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        static SerializedProperty P(SerializedObject so, string name)
        {
            var p = so.FindProperty(name);
            Require(p != null, "Missing catalogue property: " + name);
            return p;
        }
        static SerializedProperty F(SerializedProperty row, string name)
        {
            var p = row.FindPropertyRelative(name);
            Require(p != null, "Missing row property: " + row.propertyPath + "/" + name);
            return p;
        }
        static bool Finite(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        static bool Finite(Vector4 v) => Finite(v.x) && Finite(v.y) && Finite(v.z) && Finite(v.w);
        static bool Persistent(UnityEngine.Object o) =>
            o != null && EditorUtility.IsPersistent(o) &&
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(o, out string guid, out long fileId) &&
            !string.IsNullOrEmpty(guid) && fileId != 0;
        static bool Old(string path) => OldBanks.Any(n => path.StartsWith(Root + n + "/", StringComparison.Ordinal));

        static Transform Resolve(Transform root, string path)
        {
            if (root == null || path == null) return null;
            if (path.Length == 0) return root;
            foreach (string part in path.Split('/'))
            {
                int colon = part.LastIndexOf(':');
                if (colon < 0 || !int.TryParse(part.Substring(colon + 1), out int ordinal) || ordinal < 0)
                    return null;
                string name = Uri.UnescapeDataString(part.Substring(0, colon));
                Transform next = null;
                foreach (Transform child in root)
                    if (child.name == name && ordinal-- == 0) { next = child; break; }
                if (next == null) return null;
                root = next;
            }
            return root;
        }

        static void CheckTarget(SerializedProperty t, Transform[] layers, Type type)
        {
            int layer = F(t, "layer").intValue, ordinal = F(t, "ordinal").intValue;
            string path = F(t, "path").stringValue;
            Require(layer >= -1 && layer < layers.Length && ordinal >= 0,
                "Invalid mask target " + t.propertyPath);
            Require(Finite(F(t,"localPosition").vector3Value) && Finite(F(t,"localScale").vector3Value),
                "Non-finite target transform " + t.propertyPath);
            var q = F(t, "localRotation").quaternionValue;
            Require(Finite(new Vector4(q.x,q.y,q.z,q.w)), "Non-finite target rotation " + t.propertyPath);
            if (layer == -1) {
                // World-shell targets are validated by Mount against instantiated physical
                // modules; their syntax is checked here without creating scene objects.
                Require(!string.IsNullOrEmpty(path) && path.Split('/').All(
                    x => x.LastIndexOf(':') >= 0 && int.TryParse(x.Substring(x.LastIndexOf(':') + 1), out int n) && n >= 0),
                    "Invalid world target path " + t.propertyPath);
                return;
            }
            var xform = Resolve(layers[layer], path);
            Require(xform != null, "Lost layer target " + t.propertyPath);
            Require(ordinal < xform.GetComponents(type).Length &&
                (xform.localPosition-F(t,"localPosition").vector3Value).sqrMagnitude <= 1e-7f &&
                (xform.localScale-F(t,"localScale").vector3Value).sqrMagnitude <= 1e-7f &&
                Quaternion.Angle(xform.localRotation,q) <= .02f, "Layer target mismatch " + t.propertyPath);
        }

        static void CheckBlock(SerializedProperty values)
        {
            Require(values.isArray, "Expected serialized shader block " + values.propertyPath);
            for (int j=0; j<values.arraySize; j++)
            {
                var v = values.GetArrayElementAtIndex(j);
                Require(!string.IsNullOrEmpty(F(v,"name").stringValue), "Empty shader binding name");
                int kind = F(v,"kind").intValue;
                Require(kind >= 0 && kind <= 3, "Unknown shader binding kind");
                if (kind == 0) Require(Finite(F(v,"scalar").floatValue), "Invalid shader float");
                if (kind == 1) Require(Finite(F(v,"vector").vector4Value), "Invalid shader vector");
                if (kind == 2) Require(Persistent(F(v,"texture").objectReferenceValue), "Missing shader texture");
                if (kind == 3) {
                    var arr = F(v,"vectors"); Require(arr.isArray && arr.arraySize > 0, "Empty vector array");
                    for (int k=0;k<arr.arraySize;k++)
                        Require(Finite(arr.GetArrayElementAtIndex(k).vector4Value),"Invalid shader vector array");
                }
            }
        }

        static void CheckLayout(string signature)
        {
            var plan = DungeonSourcePlan.Read(3, 0, 8);
            Require(plan.Rooms.Count == 8 && plan.RoomTypes.Count == 8 && plan.Edges.Count == 8,
                "Permanent plan must contain eight rooms and eight passages");
            var parts = signature.Split('/');
            // v1, start, exit, 8*(center,size,cell x,z,depth), 16 mouths*6, entrance, forward.
            Require(parts.Length == 177 && parts[0] == "FixedFortress-v1" && parts[1] == "0" && parts[2] == "7",
                "Invalid fixed layout signature format");
            float Number(string s) => BitConverter.Int32BitsToSingle(unchecked((int)uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture)));
            Vector3 ReadVector(int at) => new Vector3(Number(parts[at]),Number(parts[at+1]),Number(parts[at+2]));
            bool Same(Vector3 a, Vector3 b) => Finite(a) && Finite(b) && (a-b).sqrMagnitude <= 1e-6f;
            var depth = Enumerable.Repeat(-1,8).ToArray();
            var queue = new Queue<int>(); depth[0]=0; queue.Enqueue(0);
            while(queue.Count>0)
            {
                int i=queue.Dequeue();
                foreach(var edge in plan.Edges) {
                    int j=edge.x==i?edge.y:edge.y==i?edge.x:-1;
                    if(j>=0 && depth[j]<0) { depth[j]=depth[i]+1; queue.Enqueue(j); }
                }
            }
            Require(depth.All(d=>d>=0),"Disconnected fixed room graph");
            for(int i=0;i<8;i++) {
                int at=3+9*i;var room=plan.Rooms[i];
                Require(Same(ReadVector(at),room.center)&&Same(ReadVector(at+3),room.size)&&
                    int.Parse(parts[at+6],CultureInfo.InvariantCulture)==Mathf.RoundToInt(room.center.x/FloorGenerator.Cell)&&
                    int.Parse(parts[at+7],CultureInfo.InvariantCulture)==Mathf.RoundToInt(room.center.z/FloorGenerator.Cell)&&
                    int.Parse(parts[at+8],CultureInfo.InvariantCulture)==depth[i],
                    "Stale room signature: "+i);
            }
            var mouths = new List<(Vector3 point,Vector3 axis)>();
            foreach(var e in plan.Edges) {
                Vector3 axis=(plan.Rooms[e.y].center-plan.Rooms[e.x].center).normalized;
                void Add(int roomIndex,Vector3 outward) {
                    var b=plan.Rooms[roomIndex];float reach=Mathf.Abs(outward.x)>.5f?b.extents.x:b.extents.z;
                    var p=b.center+outward*reach;p.y=0;mouths.Add((p,outward));
                }
                Add(e.x,axis);Add(e.y,-axis);
            }
            for(int i=0;i<16;i++){
                int at=75+6*i;var p=ReadVector(at);var axis=ReadVector(at+3);
                int hit=mouths.FindIndex(m=>Same(m.point,p)&&Same(m.axis,axis));
                Require(hit>=0,"Stale passage mouth signature "+i);mouths.RemoveAt(hit);
            }
            var exits=plan.Exits(7);Require(exits.Count==1,"Descent room must retain one arriving passage");
            var forward=-exits[0];var last=plan.Rooms[7];
            float half=Mathf.Abs(forward.x)>.5f?last.extents.x:last.extents.z;
            var entry=last.center-forward*(half+FloorGenerator.Thick*.5f);entry.y=0;
            Require(Same(ReadVector(171),entry)&&Same(ReadVector(174),forward),"Stale descent entrance signature");
        }

        public static string Validate()
        {
            var data=AssetDatabase.LoadAssetAtPath<PreparedFixedFortress>(CatalogPath);
            Require(Persistent(data),"Missing permanent catalogue asset");
            var so=new SerializedObject(data);
            CheckLayout(P(so,"layoutSignature").stringValue);
            Require(P(so,"atmosphereRooms").intValue==8&&P(so,"atmospherePassages").intValue==8&&
                P(so,"atmosphereTriangles").intValue>0&&P(so,"atmosphereTriangles").intValue<=DungeonAtmosphereOverlay.TriangleLimit&&
                P(so,"rhTriangles").intValue>0,"Atmosphere/foreground totals invalid");
            var points=P(so,"edgePoints");var normals=P(so,"edgeNormals");
            Require(points.arraySize>0&&points.arraySize==normals.arraySize&&
                Finite(P(so,"edgeLength").floatValue)&&P(so,"edgeLength").floatValue>0,"Missing prepared edge samples");
            for(int i=0;i<points.arraySize;i++)Require(Finite(points.GetArrayElementAtIndex(i).vector3Value)&&
                Finite(normals.GetArrayElementAtIndex(i).vector3Value),"Invalid prepared edge sample");
            var layers=P(so,"layers");Require(layers.arraySize==4,"Expected exactly four static layers");
            var names=new[]{"Foreground","Atmosphere","Watch","Blue"};
            var roots=new Transform[4];int renderers=0,colliders=0,bindings=0;
            for(int i=0;i<4;i++) {
                var row=layers.GetArrayElementAtIndex(i);var prefab=F(row,"prefab").objectReferenceValue as GameObject;
                Require(Persistent(prefab)&&AssetDatabase.GetAssetPath(prefab)==Folder+names[i]+".prefab"&&
                    !string.IsNullOrEmpty(F(row,"name").stringValue),"Missing layer: "+names[i]);
                roots[i]=prefab.transform;
                Require(prefab.GetComponentsInChildren<Monster>(true).Length==0&&prefab.GetComponentsInChildren<Hazard>(true).Length==0&&
                    prefab.GetComponentsInChildren<Chest>(true).Length==0&&prefab.GetComponentsInChildren<Portal>(true).Length==0&&
                    prefab.GetComponentsInChildren<Rigidbody>(true).Length==0,"Gameplay actor in prepared art: "+names[i]);
                foreach(var t in prefab.GetComponentsInChildren<Transform>(true)) {
                    Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"Missing script in "+t.name);
                    foreach(var c in t.GetComponents<Component>())
                        Require(c!=null&&(c is Transform||c is MeshFilter||c is MeshRenderer||c is BoxCollider||c is Light||c is Flicker||
                            c.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalAdditionalLightData"),
                            "Unexpected static component in "+t.name);
                }
                foreach(var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                    Require(Persistent(mf.sharedMesh)&&mf.sharedMesh.vertexCount>0,"Missing persistent mesh: "+mf.name);
                foreach(var mr in prefab.GetComponentsInChildren<MeshRenderer>(true)) {
                    Require(mr.sharedMaterials.Length>0&&mr.sharedMaterials.All(Persistent),"Missing persistent material: "+mr.name);
                    renderers++;
                }
                colliders+=prefab.GetComponentsInChildren<Collider>(true).Length;
                var blocks=F(row,"blocks");
                Require(blocks.isArray,"Invalid layer blocks");
                for(int j=0;j<blocks.arraySize;j++){
                    var block=blocks.GetArrayElementAtIndex(j);
                    var target=Resolve(prefab.transform,F(block,"path").stringValue);
                    Require(target!=null&&target.GetComponent<MeshRenderer>()!=null,"Lost material block target");
                    CheckBlock(F(block,"values"));bindings++;
                }
            }
            var atmosphere=roots[1].Find("Three opaque same-scene detail layers");
            Require(atmosphere!=null&&atmosphere.childCount==3&&atmosphere.GetComponentsInChildren<MeshRenderer>(true).Length==3,
                "Permanent atmosphere layer must contain three renderers");
            Require(roots[2].Find("View only - lost watch and broken span")!=null&&
                Persistent(P(so,"watchOriginal").objectReferenceValue)&&Persistent(P(so,"watchFrame").objectReferenceValue)&&
                P(so,"watchRoom").intValue>=0&&P(so,"watchRoom").intValue<8&&P(so,"watchWidth").floatValue>0&&
                P(so,"watchExtraTriangles").intValue>0&&P(so,"watchFrameTriangles").intValue>0,
                "Missing prepared watch frame/scenery");
            CheckTarget(P(so,"watchParent"),roots,typeof(Transform));
            CheckTarget(P(so,"watchShell"),roots,typeof(MeshFilter));
            var masks=P(so,"hidden");var piers=P(so,"piers");
            Require(masks.arraySize>0&&piers.arraySize>0,"Missing hidden/collider targets");
            for(int i=0;i<masks.arraySize;i++)CheckTarget(masks.GetArrayElementAtIndex(i),roots,typeof(Renderer));
            for(int i=0;i<piers.arraySize;i++)CheckTarget(piers.GetArrayElementAtIndex(i),roots,typeof(BoxCollider));
            var rods=P(so,"suspensions");Require(rods.arraySize>0,"No prepared pendulum suspension");
            for(int i=0;i<rods.arraySize;i++) {
                var row=rods.GetArrayElementAtIndex(i);var mesh=F(row,"mesh").objectReferenceValue as Mesh;
                Require(Persistent(mesh)&&mesh.vertexCount==F(row,"vertexCount").intValue&&Finite(F(row,"scale").vector3Value),
                    "Invalid prepared suspension row");
                var mats=F(row,"materials");Require(mats.arraySize>0,"Missing suspension materials");
                for(int j=0;j<mats.arraySize;j++)Require(Persistent(mats.GetArrayElementAtIndex(j).objectReferenceValue),"Nonpersistent rod material");
                CheckBlock(F(row,"block"));
            }
            var deps=AssetDatabase.GetDependencies(CatalogPath,true);
            var old=deps.Where(Old).OrderBy(x=>x).ToArray();
            Require(old.Length==0,"Permanent catalogue still depends on retired bank: "+string.Join(", ",old));
            return "[Fixed fortress] BUILD_GATE_PASS: rooms=8, passages=8, layers=4, renderers="+renderers+
                ", colliders="+colliders+", blocks="+bindings+", masks="+masks.arraySize+", piers="+piers.arraySize+
                ", rods="+rods.arraySize+", dependencies="+deps.Length+", retired dependencies=0, missing scripts=0";
        }
    }
}
#endif
