using System;
using UnityEngine;

namespace Podz
{
    internal static partial class BlueVistas
    {
        // This extra layer is part of the surveyed F2 vista only. Each piece
        // is independently accepted by the same runtime and artwork masks as the ravine.
        static void EmitRuinsHydrologyArt(Func<Rect,bool> safe,Func<float,float,float> rock,
            Func<float,float,float> basin,Action<Batch,string> emit)
        {
            var sites=new (string title,float x,float z,float w,float d,Vector2 flow,float gain)[]{
                ("South-west / cascade plunge and braided runoff",-25.5f,-11.2f,9.2f,8.2f,new(.59f,.81f),.34f),
                ("West / shaded turquoise reach",-31.8f,16.9f,8.1f,13.8f,new(.2f,.98f),.18f),
                ("North-west / broken aqueduct pool",-24.8f,53.0f,9.4f,11.1f,new(.29f,.95f),.22f),
                ("South / inundated civitas",-5.8f,-12.1f,9.8f,7.7f,new(.94f,.33f),.20f),
                ("East / below the cleft cascades",64.5f,24.2f,9.0f,11.2f,new(-.18f,.98f),.28f),
                ("East / turquoise window below the stairs",63.3f,57.4f,9.2f,13.1f,new(.24f,.97f),.21f),
            };
            for(int i=0;i<sites.Length;i++)
            {
                var place=sites[i];
                var envelope=new Rect(place.x-place.w*.5f,place.z-place.d*.5f,place.w,place.d);
                var center=envelope.center;
                var rings=new Vector3[2,16];
                float top=Mathf.Max(rock(center.x,center.y),basin(center.x,center.y))+place.gain;
                if(top>=-2.85f)continue;
                var batch=new Batch(new System.Random(86713+i*2711),2,envelope);
                // The lower bed is not a flat water plane. Break the shoreline
                // into two scalloped rings; accept only slices with clear water
                // depth and continuous geology height, never across scene boundaries.
                for(int j=0;j<16;j++)
                {
                    float a=j*Mathf.PI/8f;
                    float angle=a+.09f*Mathf.Sin(j*1.41f+i*2.7f);
                    float rnd=.76f+.17f*Mathf.PerlinNoise(j*.63f+3.1f,2.4f+i);
                    Vector2 edge=center+new Vector2(Mathf.Sin(angle)*place.w*.49f,
                        Mathf.Cos(angle)*place.d*.49f)*rnd;
                    for(int ring=0;ring<2;ring++)
                    {
                        Vector2 p=Vector2.Lerp(center,edge,ring==0?.47f:1f);
                        rings[ring,j]=new Vector3(p.x,top,p.y);
                    }
                }
                var pivot=new Vector3(center.x,top+.018f,center.y);
                // Root condition per triangle, not per landmark bounding box:
                // allows a crescent to end against the bank without filling a forbidden slice.
                bool VisibleWater(Vector3 p)
                {
                    float y=Mathf.Max(rock(p.x,p.z),basin(p.x,p.z));
                    return y<=p.y-.024f && y>=p.y-2.25f;
                }
                bool Wet(Vector3 u,Vector3 v,Vector3 w)
                {
                    var lo=Vector3.Min(u,Vector3.Min(v,w));var hi=Vector3.Max(u,Vector3.Max(v,w));
                    if(!safe(Rect.MinMaxRect(lo.x-.035f,lo.z-.035f,hi.x+.035f,hi.z+.035f)))return false;
                    return VisibleWater(u)&&VisibleWater(v)&&VisibleWater(w)&&VisibleWater((u+v+w)/3f);
                }
                for(int j=0;j<16;j++)
                {
                    int k=(j+1)%16;
                    var a=rings[0,j];var b=rings[0,k];var c=rings[1,j];var d=rings[1,k];
                    if(Wet(pivot,a,b))batch.RuinWaterTriangle(pivot,b,a,.889f,.870f,.872f);
                    if(Wet(a,c,b))batch.RuinWaterTriangle(a,b,c,.870f,.872f,.819f);
                    if(Wet(c,d,b))batch.RuinWaterTriangle(c,b,d,.821f,.872f,.826f);
                }

                // Separate narrow connected runoff strips follow safe thalwegs
                // from the shelf rather than forming a rectangular pool stamp.
                // Blend the edges via existing .82/.865 water-role contrast.
                Vector2 along=place.flow.normalized;
                Vector2 across=new(-along.y,along.x);
                for(int branch=0;branch<2;branch++)
                for(int j=0;j<11;j++)
                {
                    float len=place.d*.49f;
                    float width=branch==0?.88f:.43f;
                    float lateral=branch==0?-.44f:1.04f;
                    Vector3 Run(int q,float s)
                    {
                        float t=q/11f;
                        var p=center+along*((t*2f-1f)*len)+across*
                            (lateral+Mathf.Sin(t*5.2f+i*.41f)*(.38f+branch*.17f)+s*width);
                        float ground=Mathf.Max(rock(p.x,p.y),basin(p.x,p.y));
                        return new Vector3(p.x,ground+.036f,p.y);
                    }
                    var a=Run(j,-1);var b=Run(j,0);var c=Run(j,1);
                    var d=Run(j+1,-1);var e=Run(j+1,0);var f=Run(j+1,1);
                    var lo=Vector3.Min(a,Vector3.Min(c,Vector3.Min(d,f)));
                    var hi=Vector3.Max(a,Vector3.Max(c,Vector3.Max(d,f)));
                    if(!safe(Rect.MinMaxRect(lo.x-.03f,lo.z-.03f,hi.x+.03f,hi.z+.03f))||
                        lo.x<envelope.xMin+.02f||hi.x>envelope.xMax-.02f||
                        lo.z<envelope.yMin+.02f||hi.z>envelope.yMax-.02f ||
                        hi.y>-2.85f || hi.y-lo.y>.62f)continue;
                    batch.RuinWaterTriangle(a,d,e,.815f,.818f,.884f);
                    batch.RuinWaterTriangle(a,e,b,.815f,.884f,.885f);
                    batch.RuinWaterTriangle(b,e,f,.885f,.884f,.818f);
                    batch.RuinWaterTriangle(b,f,c,.885f,.818f,.815f);
                }
                if(batch.Vertices.Count>0)emit(batch,"Hydrology / "+place.title);
            }
        }

        sealed partial class Batch
        {
            void RuinWaterVert(Vector3 p,Vector3 n,float role)
            {
                Vertices.Add(p);_normals.Add(n);
                _uv.Add(new Vector2(p.x,p.z)*.58f);
                _colors.Add(new Color(.16f,.56f,.54f,role).linear);
            }

            internal void RuinWaterTriangle(Vector3 a,Vector3 b,Vector3 c,float ra,float rb,float rc)
            {
                var n=Vector3.Cross(b-a,c-a);
                if(n.sqrMagnitude<.000003f)return;
                if(n.y<0f){(b,c)=(c,b);(rb,rc)=(rc,rb);n=-n;}
                n.Normalize();
                RuinWaterVert(a,n,ra);RuinWaterVert(b,n,rb);RuinWaterVert(c,n,rc);
            }
        }
    }
}
