using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    // Explicit editor bake; no runtime mesh or material generation.
    public static class PortalRingAuthor
    {
        const string Folder = "Assets/Game/Dungeon/Locations/Resources/Locations/PortalRings";
        static readonly string[] Names = {"Tavern","UpperCaves","Ruins","Fortress","Lair","Results"};
        static readonly string[] Labels = {"ТАВЕРНА","ВЕРХНИЕ ПЕЩЕРЫ","ДРЕВНИЕ РУИНЫ","ЗАБРОШЕННАЯ КРЕПОСТЬ","ЛОГОВО КРАСНОГО ДРАКОНА","ДАЛЬШЕ"};
        // Original vector inscription, not a texture or an imported font. Each glyph
        // is a single code point; semicolon separates independent pen strokes.
        static readonly Dictionary<char,string> Glyphs = new Dictionary<char,string> {
            {'А',"00 25 40;13 33"},{'Б',"45 05 00 30 41 43 33 03"},{'В',"00 05 35 44 43 33 03;33 42 41 30 00"},
            {'Г',"00 05 45"},{'Д',"00 01 11 15 35 31 41 40;01 41"},{'Е',"45 05 00 40;03 33"},
            {'З',"05 35 44 43 23;23 42 41 30 00"},{'И',"05 00 45 40"},{'Й',"05 00 45 40;16 25 36"},
            {'К',"00 05;45 03 40"},{'Л',"00 15 35 40"},{'М',"00 05 23 45 40"},{'Н',"00 05;03 43;45 40"},
            {'О',"10 01 04 15 35 44 41 30 10"},{'П',"00 05 45 40"},{'Р',"00 05 35 44 43 32 02"},
            {'С',"45 15 04 01 10 40"},{'Т',"05 45;25 20"},{'У',"05 23 45;23 10 00"},
            {'Х',"05 40;45 00"},{'Ч',"05 03 12 42;45 40"},{'Ш',"05 00 40 45;20 25"},
            {'Щ',"05 00 40 45;20 25;40 4-1"},{'Ы',"05 00 20 31 32 22 02;45 40"},
            {'Ь',"05 00 30 41 42 33 03"},{'Я',"40 45 15 04 03 12 42;22 00"}
        };
        sealed class Builder
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int>[] tri;
            public Builder(int sub) { tri=new List<int>[sub]; for(int i=0;i<sub;i++) tri[i]=new List<int>(); }
            // only top-facing triangles; no inaccessible reverse polygons
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int mat)
            {
                if(Vector3.Cross(b-a,c-a).y<0){var q=b;b=d;d=q;}
                int n=v.Count;
                foreach(var p in new[]{a,b,c,d}){v.Add(p);uv.Add(new Vector2(p.x,p.z));}
                tri[mat].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            public void Stroke(Vector3 a,Vector3 b,float width,int mat)
            {
                Vector3 side=Vector3.Cross(Vector3.up,b-a).normalized*width*.5f;
                if(side.sqrMagnitude<1e-10f)return;
                // extend caps to eliminate gaps between joined segments
                Vector3 cap=(b-a).normalized*width*.24f;
                Quad(a-side-cap,a+side-cap,b+side+cap,b-side+cap,mat);
            }
            public Mesh Finish(string name)
            {
                var m=new Mesh{name=name};m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=tri.Length;
                for(int i=0;i<tri.Length;i++)m.SetTriangles(tri[i],i);
                m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
                return m;
            }
        }
        static Vector3 Polar(float r,float angle,float y)=>new Vector3(Mathf.Sin(angle)*r,y,-Mathf.Cos(angle)*r);
        static void Band(Builder b,float inner,float outer,float start,float end,float y,int mat,int segments)
        {
            for(int i=0;i<segments;i++){
                float a=Mathf.Lerp(start,end,(float)i/segments),c=Mathf.Lerp(start,end,(float)(i+1)/segments);
                b.Quad(Polar(inner,a,y),Polar(outer,a,y),Polar(outer,c,y),Polar(inner,c,y),mat);
            }
        }
        static Mesh Ring()
        {
            var b=new Builder(3);
            // 1.80m diameter, 19cm stone band, original floor visible in centre.
            // Broad bevels make it read as stonework rather than a black decal.
            const float top=.028f;
            for(int i=0;i<24;i++){
                float a=i*Mathf.PI/12f+.0045f,c=(i+1)*Mathf.PI/12f-.0045f;
                Band(b,.725f,.885f,a,c,top,0,4);
                for(int j=0;j<4;j++){
                    float a0=Mathf.Lerp(a,c,j/4f),a1=Mathf.Lerp(a,c,(j+1)/4f);
                    b.Quad(Polar(.71f,a0,.010f),Polar(.725f,a0,top),Polar(.725f,a1,top),Polar(.71f,a1,.010f),0);
                    b.Quad(Polar(.885f,a0,top),Polar(.90f,a0,.010f),Polar(.90f,a1,.010f),Polar(.885f,a1,top),0);
                }
            }
            // No coplanar dark/light overlays. All markings are continuous
            // opaque inlays above the stone, not subpixel emission over black.
            Band(b,.728f,.737f,0,Mathf.PI*2,.035f,1,96);
            Band(b,.874f,.883f,0,Mathf.PI*2,.035f,1,96);
            // Outer engraving: dark chevrons in the unused half of the label band.
            for(int i=6;i<=18;i++){
                float a=i*Mathf.PI/12f;var p=Polar(.826f,a-.055f,.036f);var q=Polar(.864f,a,.036f);var r=Polar(.826f,a+.055f,.036f);
                b.Stroke(p,q,.012f,1);b.Stroke(q,r,.012f,1);
            }
            // Single-level central engravings. The depth margin above irregular
            // floor stone and wider strokes eliminate the previous dotted pattern.
            Band(b,.504f,.529f,0,Mathf.PI*2,.030f,2,72);
            Band(b,.565f,.578f,0,Mathf.PI*2,.031f,1,72);
            for(int i=0;i<8;i++){
                float a=i*Mathf.PI/4f;
                var tip=Polar(.47f,a,.030f);var side1=Polar(.23f,a-.30f,.030f);var side2=Polar(.23f,a+.30f,.030f);var inner=Polar(.10f,a,.030f);
                foreach(var edge in new[]{(tip,side1),(side1,inner),(inner,side2),(side2,tip)})
                    b.Stroke(edge.Item1,edge.Item2,.023f,2);
            }
            return b.Finish("Portal_Annulus");
        }
        static Vector3 GlyphPoint(string p,float centre,float step,float height,float y)
        {
            float x=p[0]-'0',z=int.Parse(p.Substring(1));
            return Polar(.856f-z/5f*height,centre+(x-2)*step/5.5f,y);
        }
        static Mesh Text(string label)
        {
            var b=new Builder(1);
            // Entire inscription is along the near arc, read left-to-right from local -Z.
            float step=Mathf.Min(.178f,2.70f/label.Length);
            for(int i=0;i<label.Length;i++){
                if(label[i]==' ')continue;
                if(!Glyphs.TryGetValue(label[i],out string glyph))throw new InvalidOperationException("Неописанная буква: "+label[i]);
                float a=(i-(label.Length-1)*.5f)*step;
                foreach(var stroke in glyph.Split(';')){
                    var points=stroke.Split(' ');
                    for(int j=1;j<points.Length;j++){
                        var p=GlyphPoint(points[j-1],a,step,.116f,.043f);
                        var q=GlyphPoint(points[j],a,step,.116f,.043f);
                        b.Stroke(p,q,.018f,0);
                    }
                }
            }
            return b.Finish("Portal_Inscription");
        }
        static T Save<T>(T value,string name) where T:Object
        {
            string path=Folder+"/"+name;
            var old=AssetDatabase.LoadAssetAtPath<T>(path);
            if(old!=null){EditorUtility.CopySerialized(value,old);Object.DestroyImmediate(value);EditorUtility.SetDirty(old);return old;}
            AssetDatabase.CreateAsset(value,path);return value;
        }
        static Material Mat(Color color,Color glow)
        {
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)throw new InvalidOperationException("URP Lit не найден");
            var m=new Material(shader);
            m.SetColor("_BaseColor",color);m.SetFloat("_Cull",2);m.SetFloat("_Metallic",0);m.SetFloat("_Smoothness",.19f);
            if(glow.maxColorComponent>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",glow);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;}
            return m;
        }
        static void AddPart(GameObject root,string name,Mesh mesh,params Material[] materials)
        {
            var go=new GameObject(name);go.transform.SetParent(root.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=materials;
            // Flat inlays do not cast new floating shadows; they still receive floor lighting.
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;
        }
        [MenuItem("Podz/Подземелье/Сохранить каменные порталы")]
        public static void Bake()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Только Edit Mode");
            string path="Assets";
            foreach(var segment in Folder.Substring(7).Split('/')){string next=path+"/"+segment;if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(path,segment);path=next;}
            var stoneBase=Save(Ring(),"Ring.asset");
            var textMeshes=new Mesh[Labels.Length];for(int i=0;i<Labels.Length;i++)textMeshes[i]=Save(Text(Labels[i]),"Text_"+Names[i]+".asset");
            var groove=Save(Mat(new Color(.18f,.18f,.145f),new Color(.035f,.038f,.025f)),"Groove.mat");
            Color[] stone={new Color(.73f,.78f,.62f),new Color(.77f,.72f,.55f),new Color(.72f,.70f,.63f),new Color(.73f,.60f,.53f)};
            Color[] magic={new Color(.40f,.72f,.58f),new Color(.78f,.68f,.36f),new Color(.56f,.67f,.79f),new Color(.80f,.45f,.28f)};
            // Four stone styles, shared by every destination. Existing masonry texture
            // from each baked stair style when available, never a new texture copy.
            const string artRoot="Assets/Game/Dungeon/Redesign/Resources/DungeonRedesign/ReferenceGrotto/";
            var rockTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(artRoot+"wall_albedo.jpg");
            if(rockTexture==null)throw new InvalidOperationException("Не найдена существующая текстура камня.");
            var stair=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Dungeon/Locations/Resources/Locations/StairVisuals/StairVisuals.prefab");
            var styles=stair!=null?stair.GetComponent<DungeonStairVisuals>():null;
            var preview=EditorSceneManager.NewPreviewScene();
            try{
                for(int f=1;f<=4;f++){
                    // Keep the existing art texture; modest self-light prevents
                    // the URP black annulus in unlit cave shadows. Emission is
                    // textured stone, not a featureless luminous disk.
                    var sm=Mat(stone[f-1],stone[f-1]*.32f);
                    sm.SetTexture("_BaseMap",rockTexture);
                    sm.SetTexture("_EmissionMap",rockTexture);
                    sm.SetTextureScale("_BaseMap",new Vector2(1.7f,1.7f));
                    sm.SetTextureScale("_EmissionMap",new Vector2(1.7f,1.7f));
                    var rock=Save(sm,"Stone_"+f+".mat");
                    var glow=Save(Mat(magic[f-1]*.68f,magic[f-1]*.90f),"Glow_"+f+".mat");
                    // Only shared meshes and 9 persistent materials, six destinations,
                    // four editable floor-style combinations.
                    for(int n=0;n<Names.Length;n++){
                        var root=new GameObject("PortalRing_"+f+"_"+Names[n]);SceneManager.MoveGameObjectToScene(root,preview);
                        try{
                            AddPart(root,"Ring_And_Ornament",stoneBase,rock,groove,glow);
                            AddPart(root,"Russian_Arc_Inscription",textMeshes[n],glow);
                            if(PrefabUtility.SaveAsPrefabAsset(root,Folder+"/"+f+"_"+Names[n]+".prefab")==null)throw new InvalidOperationException(root.name);
                        }finally{Object.DestroyImmediate(root);}
                    }
                }
            }finally{EditorSceneManager.ClosePreviewScene(preview);}
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
            Debug.Log("[PortalRingAuthor] Saved 7 meshes, 9 materials, 24 lightweight prefab combinations.");
        }
    }
}




