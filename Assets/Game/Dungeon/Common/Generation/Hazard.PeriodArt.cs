using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // Decorative meshes only. The original component owns its timer, animation
    // pivot, area test, sounds, damage and status effects as before.
    public partial class Hazard
    {
        readonly List<Mesh> _periodMeshes = new List<Mesh>();
        readonly List<Renderer> _periodMarks = new List<Renderer>();
        bool _periodInstalled;
        static readonly Color Slate = new Color(.26f,.27f,.25f);
        static readonly Color DarkIron = new Color(.116f,.130f,.142f);
        static readonly Color BeatenIron = new Color(.31f,.34f,.37f);
        static readonly Color Tarnish = new Color(.49f,.31f,.115f);
        static readonly Color GoldEdge = new Color(.69f,.49f,.227f);
        static readonly Color Ember = new Color(1f,.42f,.095f);
        static readonly Color Moss = new Color(.28f,.37f,.18f);

        void OnDestroy()
        {
            foreach(var mesh in _periodMeshes) if(mesh!=null) Destroy(mesh);
        }

        static Transform Stage(Transform parent,Vector3 centre,string name)
        {
            var obj=new GameObject(name).transform;
            obj.position=centre;
            obj.SetParent(parent,true);
            return obj;
        }

        // Each surface group shares one material and one mesh. No primitive
        // GameObjects, collision shapes, particles or extra lights.
        sealed class Sculpture
        {
            readonly List<Vector3> _v=new List<Vector3>();
            readonly List<int> _ix=new List<int>();
            internal void T(Vector3 a,Vector3 b,Vector3 c)
            {
                _ix.Add(_v.Count);_v.Add(a);
                _ix.Add(_v.Count);_v.Add(b);
                _ix.Add(_v.Count);_v.Add(c);
            }
            internal void Top(Vector3 a,Vector3 b,Vector3 c)
            {
                if(Vector3.Cross(b-a,c-a).y<0f) T(a,c,b); else T(a,b,c);
            }
            internal void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            { T(a,b,c);T(a,c,d); }
            internal void Bevel(Vector3 p,float w,float l,float h,float clip,float angle=0f)
            {
                float x=w*.5f,z=l*.5f,t=Mathf.Min(clip,Mathf.Min(x,z)*.51f);
                var loop=new[]{new Vector3(-x+t,0,-z),new Vector3(-x,0,-z+t),new Vector3(-x,0,z-t),
                    new Vector3(-x+t,0,z),new Vector3(x-t,0,z),new Vector3(x,0,z-t),
                    new Vector3(x,0,-z+t),new Vector3(x-t,0,-z)};
                var turn=Quaternion.Euler(0,angle,0);
                Vector3 V(int i,float y,float inset)=>p+turn*(loop[(i+8)%8]*inset)+Vector3.up*y;
                for(int i=0;i<8;i++){
                    int j=i+1;
                    Top(p+Vector3.up*h,V(i,h,.88f),V(j,h,.88f));
                    Q(V(j,h,.88f),V(i,h,.88f),V(i,h*.64f,1f),V(j,h*.64f,1f));
                    Q(V(j,h*.64f,1f),V(i,h*.64f,1f),V(i,0,.96f),V(j,0,.96f));
                }
            }
            internal void Stud(Vector3 p,float radius,float height,int sides=8)
            {
                for(int i=0;i<sides;i++){
                    Vector3 V(int j)=>new Vector3(Mathf.Cos(j*Mathf.PI*2/sides),0,Mathf.Sin(j*Mathf.PI*2/sides))*radius;
                    var a=V(i);var b=V(i+1);var y=Vector3.up*height;
                    Top(p+y,p+a*.62f+y,p+b*.62f+y);
                    Q(p+a,p+a*.62f+y,p+b*.62f+y,p+b);
                }
            }
            internal void Branch(Vector3 a,Vector3 b,float ra,float rb)
            {
                var forward=(b-a).normalized;
                var side=Vector3.Cross(forward,Vector3.up).normalized;
                var normal=Vector3.Cross(side,forward);
                Vector3 V(int i){float angle=i*Mathf.PI/3;return side*Mathf.Cos(angle)+normal*Mathf.Sin(angle);}
                for(int i=0;i<6;i++) Q(a+V(i)*ra,a+V(i+1)*ra,b+V(i+1)*rb,b+V(i)*rb);
            }
            internal void GilledCap(Vector3 centre,float radius,float height,int seed)
            {
                Vector3 V(int i,float radial,float y){
                    float a=i*Mathf.PI/7;
                    float r=radius*radial*(.96f+.075f*Mathf.Sin(i*2.7f+seed));
                    return centre+new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r*.83f);
                }
                for(int i=0;i<14;i++){
                    Top(centre+Vector3.up*height,V(i,.62f,height*.73f),V(i+1,.62f,height*.73f));
                    Top(V(i,.62f,height*.73f),V(i,1,0),V(i+1,1,0));
                    Top(V(i,.62f,height*.73f),V(i+1,1,0),V(i+1,.62f,height*.73f));
                    T(centre-Vector3.up*.013f,V(i,1,0),V(i+1,1,0));
                }
            }

            internal void Shard(Vector3 centre,float size,int seed)
            {
                Vector3 V(int i,float radius,float y){
                    float a=i*Mathf.PI/3+seed*.68f;
                    return centre+new Vector3(Mathf.Cos(a)*radius,y,Mathf.Sin(a)*radius*.83f);
                }
                for(int i=0;i<6;i++){
                    Top(centre+Vector3.up*size*.48f,V(i,size*.72f,size*.36f),V(i+1,size*.72f,size*.36f));
                    Q(V(i+1,size*.72f,size*.36f),V(i,size*.72f,size*.36f),V(i,size*.89f,0),V(i+1,size*.89f,0));
                }
            }
            internal Renderer Finish(Hazard owner,Transform parent,string name,Color color,float smoothness)
            {
                if(_v.Count==0)return null;
                var m=new Mesh{name=name};
                m.SetVertices(_v);m.SetTriangles(_ix,0);m.RecalculateNormals();
                owner._periodMeshes.Add(m);
                var part=new GameObject(name);
                part.transform.SetParent(parent,false);
                part.AddComponent<MeshFilter>().sharedMesh=m;
                var r=part.AddComponent<MeshRenderer>();r.sharedMaterial=GameAssets.I.lit;
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                var block=new MaterialPropertyBlock();
                block.SetFloat("_Smoothness",smoothness);r.SetPropertyBlock(block);
                Prim.SetColor(r,color);
                return r;
            }
        }

        void InstallPeriodArt(int level)
        {
            _periodInstalled=true;
            var stage=Stage(transform,transform.position,"Period trap art");
            var stone=new Sculpture();var metal=new Sculpture();var trim=new Sculpture();var mark=new Sculpture();
            var natural=level==1 || _name.Contains("камнепад") || _name.Contains("лозы") || _name.Contains("спор");
            for(int i=0;i<4;i++){
                float angle=45+i*90f;
                var dir=Quaternion.Euler(0,angle,0)*Vector3.forward; var pt=dir*(_radius*.87f);
                if(natural){
                    stone.Shard(pt+Vector3.up*.016f,.12f,i+2);
                    var a=pt+Vector3.up*.11f;
                    mark.Top(a-dir*.052f,a+Vector3.Cross(Vector3.up,dir)*.033f,a+dir*.014f);
                } else {
                    metal.Bevel(pt+Vector3.up*.022f,.175f,.122f,.026f,.035f,angle);
                    trim.Stud(pt+Vector3.up*.048f,.031f,.016f);
                    var a=pt+Vector3.up*.052f+dir*.025f;
                    var side=Vector3.Cross(Vector3.up,dir);
                    mark.Top(a+side*.048f,a-side*.048f,a-dir*.086f);
                }
            }
            void HideExact(params string[] names)
            {
                foreach(var r in GetComponentsInChildren<MeshRenderer>(true))
                    if(!r.transform.IsChildOf(stage) && System.Array.IndexOf(names,r.name)>=0)r.enabled=false;
            }

            if(_name.Contains("спор")){
                HideExact("Stem","Cap");
                var caps=new Sculpture();var specks=new Sculpture();
                for(int i=0;i<6;i++){
                    float a=i*2.39996f,r=.07f+i*.052f;
                    var foot=new Vector3(Mathf.Cos(a)*r,.015f,Mathf.Sin(a)*r);
                    float height=.18f+(i%3)*.10f, width=.095f+(i%4)*.042f;
                    var cap=foot+new Vector3(Mathf.Cos(a)*.040f,height,Mathf.Sin(a)*.040f);
                    trim.Branch(foot,cap,.039f+(i%3)*.008f,.026f);
                    caps.GilledCap(cap,width,height*.40f,i);
                    for(int j=0;j<3;j++){
                        float phase=a+j*2.09f;
                        specks.Stud(cap+new Vector3(Mathf.Cos(phase)*width*.36f,height*.36f,Mathf.Sin(phase)*width*.28f),.019f,.009f,5);
                    }
                }
                caps.Finish(this,stage,"Weathered autumn spore caps",new Color(.56f,.385f,.10f),.26f);
                var light=specks.Finish(this,stage,"Spore flecks",new Color(.61f,.48f,.22f),.20f);
                if(light!=null)_periodMarks.Add(light);
            } else if(_name.Contains("дротики")){
                HideExact("Plate");
                float scale=Mathf.Min(1f,_radius/.88f);
                stone.Bevel(new Vector3(0,.022f,0),.78f*scale,.71f*scale,.056f,.083f,12);
                metal.Bevel(new Vector3(0,.075f,0),.64f*scale,.57f*scale,.039f,.070f,12);
                trim.Bevel(new Vector3(0,.113f,0),.46f*scale,.405f*scale,.018f,.062f,12);
                for(int i=0;i<4;i++){
                    float a=(i+.5f)*Mathf.PI*.5f;
                    trim.Stud(new Vector3(Mathf.Cos(a)*.35f*scale,.083f,Mathf.Sin(a)*.32f*scale),.041f,.029f);
                    var root=Quaternion.Euler(0,i*90+12,0);
                    var c=Vector3.up*.133f;
                    mark.Top(c+root*new Vector3(-.053f,0,.043f),c+root*new Vector3(.053f,0,.043f),c+root*new Vector3(0,0,.176f)*scale);
                }
            } else if(_name.Contains("решётка")){
                HideExact("Bar");
                stone.Bevel(new Vector3(0,.018f,0),1.27f,1.27f,.044f,.137f,0);
                metal.Bevel(new Vector3(0,.052f,0),1.06f,1.06f,.045f,.115f,0);
                for(int i=-3;i<=3;i++){
                    float x=i*.134f;
                    trim.Bevel(new Vector3(x,.097f,0),.053f,.90f,.038f,.018f,0);
                    if(i<3) mark.Bevel(new Vector3(x+.067f,.098f,0),.028f,.76f,.008f,.009f,0);
                }
                for(int si=-1;si<=1;si+=2){
                    trim.Bevel(new Vector3(0,.098f,si*.45f),1.02f,.075f,.038f,.025f);
                    for(int sj=-1;sj<=1;sj+=2) trim.Stud(new Vector3(sj*.456f,.135f,si*.45f),.049f,.026f);
                }
            } else if(_name.Contains("лозы")){
                HideExact("Vine","CurvedGroundThreatVine");
                for(int n=0;n<3;n++){
                    float yaw=22+n*68;
                    var q=Quaternion.Euler(0,yaw,0);
                    Vector3 B(float t)=>q*new Vector3(Mathf.Lerp(-.71f,.65f,t),.035f+.105f*Mathf.Sin(t*Mathf.PI),.26f*Mathf.Sin(t*5+n));
                    for(int j=0;j<9;j++){
                        float u=j/9f;var a=B(u);var b=B((j+1)/9f);
                        metal.Branch(a,b,Mathf.Lerp(.073f,.018f,u),Mathf.Lerp(.073f,.018f,(j+1)/9f));
                        var tip=a+q*new Vector3(.14f,.12f,(j%2==0?1:-1)*.142f);
                        var mid=Vector3.Lerp(a,tip,.45f)+Vector3.up*.044f;
                        trim.Top(a,mid+q*Vector3.right*.05f,tip);
                        trim.Top(a,tip,mid-q*Vector3.right*.033f);
                    }
                }
            } else if(_name.Contains("камнепад")){
                for(int n=0;n<7;n++){
                    float a=n*2.39996f;var p=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*(.32f+.075f*n);
                    stone.Shard(p+Vector3.up*.020f,.083f+(n%4)*.025f,n+3);
                }
            } else if(_name.Contains("маятник") && _vis!=null){
                // Keep the existing animated transform as parent; the crescent is not a collider.
                HideExact("Blade");
                var hinge=Stage(_vis,_vis.position,"Period moving crescent");
                hinge.rotation=_vis.rotation;
                var arc=new Sculpture();var edge=new Sculpture();var keep=new Sculpture();
                keep.Bevel(new Vector3(0,-2.82f,0),.24f,.21f,.52f,.042f);
                keep.Finish(this,hinge,"Riveted iron collar",DarkIron,.31f);
                Vector3 B(float t,float radius,float z){
                    float a=Mathf.Lerp(-1.04f,1.04f,t);
                    return new Vector3(Mathf.Sin(a)*radius,-2.36f-Mathf.Cos(a)*radius,z);
                }
                for(int n=0;n<18;n++){
                    float a=n/18f,b=(n+1)/18f;
                    float inner=.32f,outer=.68f;
                    arc.Q(B(a,inner,-.070f),B(b,inner,-.070f),B(b,outer,-.047f),B(a,outer,-.047f));
                    arc.Q(B(b,inner,.070f),B(a,inner,.070f),B(a,outer,.047f),B(b,outer,.047f));
                    edge.Q(B(a,outer,-.047f),B(b,outer,-.047f),B(b,outer+.049f,0),B(a,outer+.049f,0));
                    edge.Q(B(b,outer,.047f),B(a,outer,.047f),B(a,outer+.049f,0),B(b,outer+.049f,0));
                }
                arc.Finish(this,hinge,"Hand-worked crescent body",BeatenIron,.36f);
                edge.Finish(this,hinge,"Silvered edge band",new Color(.65f,.68f,.65f),.46f);
            }

            stone.Finish(this,stage,"Weathered stone seats",Slate,.24f);
            metal.Finish(this,stage,"Dark iron and wood",_name.Contains("лозы")?new Color(.205f,.154f,.080f):DarkIron,.31f);
            trim.Finish(this,stage,"Aged trim and studs",_name.Contains("лозы")?Moss:level==3?BeatenIron:Tarnish,.37f);
            var markers=mark.Finish(this,stage,"Period warning inlay",natural?Slate:GoldEdge,.39f);
            if(markers!=null) _periodMarks.Add(markers);
            // The accessibility hint ring remains user-toggleable. The old
            // flat preview disc is redundant with the new readable warning inlay.
            if(_periodMarks.Count!=0 && _r!=null) _r.enabled=false;
        }

        void UpdatePeriodArt(int level)
        {
            if(!_periodInstalled) InstallPeriodArt(level);
            bool natural=level==1 || _name.Contains("камнепад") || _name.Contains("лозы") || _name.Contains("спор");
            var baseColor=natural?new Color(.33f,.34f,.28f):Tarnish;
            if(_name.Contains("решётка")) baseColor=new Color(.33f,.14f,.063f);
            float strength=Warning ? .61f+.17f*Mathf.Sin((_t-(_period-1.2f))*10f) : 0f;
            foreach(var r in _periodMarks) Prim.SetColor(r,Color.Lerp(baseColor,Ember,strength),Ember*strength*.85f);
        }
    }
}
