
using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Shared authored proportions: the placement mask is the same shape the player sees.
    // Cardinal through-routes and the width of each doorway remain stone and unobstructed.
    internal static class MandrakeHabitat
    {
        internal static void Plot(Bounds room, int n, out Vector3 center, out Vector2 radius)
        {
            float cx=room.extents.x*.54f, cz=room.extents.z*.54f;
            center=new Vector3(room.center.x+((n&1)==0?-cx:cx),room.center.y,
                               room.center.z+((n&2)==0?-cz:cz));
            radius=new Vector2(Mathf.Min(2.12f,cx-1.40f,room.extents.x-cx-.40f),
                               Mathf.Min(1.94f,cz-1.03f,room.extents.z-cz-.35f));
        }
        internal static bool Contains(Bounds room, Vector3 point)
        {
            for(int n=0;n<4;n++){
                Plot(room,n,out var at,out var r);
                if(r.x<.25f||r.y<.25f)continue;
                var a=(point.x-at.x)/r.x;var b=(point.z-at.z)/r.y;
                if(a*a+b*b<.68f) return true;
            }
            return false;
        }
        internal static void AddCandidates(Bounds room, float ground, List<Vector3> choices)
        {
            for(int n=0;n<4;n++){
                Plot(room,n,out var at,out var r);
                if(r.x<.25f||r.y<.25f)continue;
                at.y=ground;choices.Add(at);
                for(int row=-2;row<=2;row++)
                for(int col=-2;col<=2;col++){
                    if(row==0&&col==0)continue;
                    float x=col*.31f,z=row*.31f;
                    if(x*x+z*z>=.65f)continue;
                    choices.Add(at+new Vector3(r.x*x,0,r.y*z));
                }
            }
        }
    }

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            internal void DressMandrakeHabitat()
            {
                if(Rooms.Length!=8 || _atlas==null)return;
                var shade=new Color(.18f,.235f,.10f,RuinGarden);
                var leaf=new Color(.38f,.48f,.19f,RuinGarden);
                var dry=new Color(.53f,.47f,.20f,RuinGarden);
                var earth=new Color(.19f,.185f,.088f,AtlasPaving);
                for(int i=1;i<8;i++){
                    for(int n=0;n<4;n++){
                        MandrakeHabitat.Plot(Rooms[i],n,out var at,out var r);
                        if(r.x<.25f || r.y<.25f)continue;
                        var rng=new System.Random(86009+i*872+n*149);
                        float Rand()=>(float)rng.NextDouble();
                        float Edge(float a)=>1+.075f*Mathf.Sin(5*a+i+n)+.074f*Mathf.Cos(9*a+n);
                        Vector3 Base(float a,float t,float phase=0){
                            float edge=Edge(a)*t;
                            return at+new Vector3(Mathf.Cos(a)*r.x*edge,.027f+phase,Mathf.Sin(a)*r.y*edge);
                        }
                        // The irregular soil edge sits only slightly above the old stone.
                        for(int k=0;k<26;k++){
                            float a=k*Mathf.PI*2/26,b=(k+1)*Mathf.PI*2/26;
                            var center=at+Vector3.up*.027f;
                            var ink=earth*(.86f+.24f*Rand());ink.a=AtlasPaving;
                            var fade=new Color(.74f,.69f,.56f,AtlasPaving);
                            float u=.70f+.065f*Mathf.Sin(7*a+i),v=.70f+.065f*Mathf.Sin(7*b+i);
                            Vector3 ia=Base(a,u),ib=Base(b,v);
                            CaveTriangle(center,ib,ia,Vector3.up,Vector3.up,Vector3.up,earth,ink,ink);
                            CaveTriangle(ia,ib,Base(b,1),Vector3.up,Vector3.up,Vector3.up,ink,ink,fade);
                            CaveTriangle(ia,Base(b,1),Base(a,1),Vector3.up,Vector3.up,Vector3.up,ink,fade,fade);
                        }
                        int clumps=Mathf.Clamp(Mathf.CeilToInt(37*r.x*r.y),24,145);
                        for(int k=0;k<clumps;k++){
                            float a=Rand()*Mathf.PI*2, radial=Mathf.Sqrt(Rand())*.99f;
                            var p=Base(a,radial,.012f);
                            // Narrow curved grasses mixed with broader dock leaves.
                            // Mandrakes use neither this blade animation nor these colours.
                            bool dock=k%7==0;
                            int blades=dock?5:4;
                            for(int b=0;b<blades;b++){
                                float angle=a+b*2.398f+Rand()*.4f;
                                var dir=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle));
                                var side=Vector3.Cross(Vector3.up,dir);
                                float height=(dock?.16f:.11f)+Rand()*(dock?.14f:.21f);
                                float len=(dock?.21f:.115f)+Rand()*.14f;
                                float w=(dock?.039f:.008f)+Rand()*(dock?.018f:.014f);
                                var p0=p+(dir*.021f)*b;
                                var shoulder=p0+dir*(len*.54f)+Vector3.up*(height*.81f);
                                var tip=p0+dir*len+Vector3.up*height;
                                var hue=Color.Lerp(leaf,dry,Rand()*(b%3==0?.63f:.18f));
                                hue.a=RuinGarden;
                                CaveTriangle(p0-side*w*.31f,p0+side*w*.31f,shoulder+side*w,Vector3.up,Vector3.up,Vector3.up,shade,shade,hue);
                                CaveTriangle(p0-side*w*.31f,shoulder+side*w,shoulder-side*w,Vector3.up,Vector3.up,Vector3.up,shade,hue,hue);
                                CaveTriangle(shoulder-side*w,shoulder+side*w,tip,Vector3.up,Vector3.up,Vector3.up,hue,hue,hue);
                            }
                        }
                    }
                }
            }
        }
    }
}
