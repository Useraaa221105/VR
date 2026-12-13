using UnityEngine;

namespace Podz
{
    /// <summary>Настенная шкала читает таймер самой топки, не ведёт параллельный отсчёт.</summary>
    internal sealed class StoveHeatGauge
    {
        internal const int SegmentCount = 12;
        static readonly Color32 Frame = new Color32(139, 93, 49, 255);
        static readonly Color32 Edge = new Color32(206, 148, 77, 255);
        static readonly Color32 Face = new Color32(26, 34, 39, 255);
        static readonly Color32 Etch = new Color32(195, 206, 200, 255);
        static readonly Color32 Paper = new Color32(255, 245, 219, 255);
        static readonly Color32 Ember = new Color32(255, 174, 55, 255);
        static readonly Color32 Warning = new Color32(255, 114, 71, 255);

        readonly Mesh _track, _fill;
        readonly Renderer _lit;
        readonly TextMesh _level, _clock;
        readonly Vector3[] _fillVertices = new Vector3[SegmentCount * 4];
        int _lastLevel = -1, _lastSecond = int.MinValue;
        float _lastFraction = -1;
        bool _lastWarning;

        internal StoveHeatGauge(Transform mount)
        {
            Prim.Cube("CastBrass", mount, new Vector3(0,0,.004f), new Vector3(.66f,.23f,.04f), Frame, false);
            Prim.Cube("EnamelFace", mount, new Vector3(0,0,.024f), new Vector3(.632f,.202f,.009f), Face, false);
            Prim.Cube("Divider", mount, new Vector3(.003f,0,.03f), new Vector3(.003f,.154f,.004f), Frame, false);
            foreach (float x in new[] { -.303f, .303f })
                foreach (float y in new[] { -.094f, .094f })
                    Prim.Shape(PrimitiveType.Sphere, "BrassRivet", mount, new Vector3(x,y,.031f),
                        new Vector3(.014f,.014f,.006f), Edge, false);

            Label(mount, "HeatTitle", "ЖАР", +.166f,.028f,.033f,Etch, FontStyle.Bold);
            _level = Label(mount, "HeatLevel", "", +.166f,-.024f,.077f,Paper,FontStyle.Bold);
            Label(mount, "BurnTitle", "ДО СПАДА", -.142f,.059f,.032f,Etch,FontStyle.Bold);
            _clock = Label(mount, "BurnClock", "", -.142f,.002f,.069f,Paper,FontStyle.Bold);
            Label(mount, "DraftLabel", "УБАВИТЬ ЖАР", -.142f,-.068f,.025f,Etch,FontStyle.Normal);

            _track = DialMesh(mount, "BurnTrack", false, out var trackRenderer);
            var trackVertices = new Vector3[SegmentCount * 4];
            WriteArc(trackVertices,1,.031f);
            _track.vertices = trackVertices;
            FinishMesh(_track);
            Prim.SetColor(trackRenderer,new Color32(92,99,91,255),new Color(.035f,.038f,.032f));

            _fill = DialMesh(mount, "BurnFill", true, out _lit);
            WriteArc(_fillVertices,0,.033f);
            _fill.vertices = _fillVertices;
            FinishMesh(_fill);
        }

        internal void Draw(int heat, float seconds)
        {
            float fill = heat > 0 ? Mathf.Clamp01(seconds / Hearth.BurnTime) : 0;
            bool warning = heat > 0 && seconds <= 30;
            int wholeSeconds = heat > 0 ? Mathf.CeilToInt(seconds) : -1;
            if (heat != _lastLevel)
            {
                _lastLevel = heat;
                _level.text = $"{heat}/{Hearth.Capacity}";
                _level.color = heat > 0 ? Paper : Etch;
            }
            if (wholeSeconds != _lastSecond)
            {
                _lastSecond = wholeSeconds;
                _clock.text = wholeSeconds < 0 ? "—:—" : $"{wholeSeconds / 60}:{wholeSeconds % 60:00}";
            }
            if (warning != _lastWarning || _lastFraction < 0)
            {
                _lastWarning = warning;
                Color glow = warning ? Warning : Ember;
                Prim.SetColor(_lit,glow,glow * 1.30f);
                _clock.color = warning ? Warning : Paper;
            }
            // Перестраиваем только вершины, и лишь когда движение видно на шкале.
            if (Mathf.Abs(fill - _lastFraction) < .00012f && fill > 0 && fill < 1) return;
            if (fill == _lastFraction) return;
            _lastFraction = fill;
            _lit.enabled = fill > 0;
            if (fill <= 0) return;
            WriteArc(_fillVertices,fill,.033f);
            _fill.vertices = _fillVertices;
        }

        static TextMesh Label(Transform parent, string name, string text, float x, float y, float size,
            Color color, FontStyle style)
        {
            var label = Prim.Text(parent, new Vector3(x,y,.036f), text,size,color);
            label.name = name;
            label.fontStyle = style;
            label.transform.localRotation = Quaternion.Euler(0,180,0); // текст смотрит в +Z щитка
            return label;
        }

        static Mesh DialMesh(Transform parent, string name, bool dynamic, out Renderer renderer)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent,false);
            var mesh = new Mesh { name = name };
            if (dynamic) mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = GameAssets.I.lit;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return mesh;
        }

        static void FinishMesh(Mesh mesh)
        {
            var tris = new int[SegmentCount * 6];
            var normals = new Vector3[SegmentCount * 4];
            for (int i=0;i<SegmentCount;i++)
            {
                int j=i*4,t=i*6;
                tris[t]=j;tris[t+1]=j+1;tris[t+2]=j+2;
                tris[t+3]=j;tris[t+4]=j+2;tris[t+5]=j+3;
                normals[j]=normals[j+1]=normals[j+2]=normals[j+3]=Vector3.forward;
            }
            mesh.triangles=tris;
            mesh.normals=normals;
            mesh.bounds=new Bounds(new Vector3(.166f,-.007f,.032f),new Vector3(.21f,.21f,.008f));
        }

        static void WriteArc(Vector3[] v,float fraction,float z)
        {
            const float sweep = 225f / SegmentCount;
            for (int i=0;i<SegmentCount;i++)
            {
                float start=112.5f-sweep*i-1.3f;
                float length=(sweep-2.6f)*Mathf.Clamp01(fraction*SegmentCount-i);
                float end=start-length;
                int k=i*4;
                v[k]=Pt(start,.082f,z);v[k+1]=Pt(start,.101f,z);
                v[k+2]=Pt(end,.101f,z);v[k+3]=Pt(end,.082f,z);
            }
        }

        static Vector3 Pt(float angle,float radius,float z)
        {
            float a=angle*Mathf.Deg2Rad;
            return new Vector3(.166f+Mathf.Sin(a)*radius,-.007f+Mathf.Cos(a)*radius,z);
        }

        internal void Dispose()
        {
            Object.Destroy(_track);
            Object.Destroy(_fill);
        }
    }
}
