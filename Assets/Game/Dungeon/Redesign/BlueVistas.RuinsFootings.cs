using System;
using UnityEngine;

namespace Podz
{
    internal static partial class BlueVistas
    {
        // Exact positions from RHEnvironment.DungeonAtlas.AtlasDistrict(2).
        // They are skyline props emitted into "Cavern cell": not room walls.
        // Do not move or replace a single existing vertex, child, material, or collider.
        static void EmitAtlasRuinsFootings(Func<Rect,float,bool> clearBelow, Func<float,float,float> bed,
            Action<Batch,string> emit)
        {
            var props=new (string title,float x,float z,float y,float yaw,float w,float d)[]{
                ("broken wall",11f,52.3f,-2.015f,23f,3.54f,1.67f),
                ("cloister pier",9f,52.89f,-2.09f,-14f,1.44f,1.36f),
                ("cloister arch east",-12.8f,52.2f,-2.82f,41f,5.51f,1.68f),
                ("cloister arch centre",-17.2f,57.57f,-3.53f,41f,5.51f,1.68f),
                ("cloister arch west",-21.6f,62.94f,-4.24f,41f,5.51f,1.68f)
            };
            for(int i=0;i<props.Length;i++){
                var a=props[i];
                var envelope=new Rect(-a.w*.9f,-a.d*1.10f,a.w*1.8f,a.d*2.20f);
                var b=new Batch(new System.Random(4813+i*56),2,envelope);
                var rotation=Quaternion.Euler(0,a.yaw,0);
                var place=new Vector3(a.x,0,a.z);
                float Bed(float x,float z){
                    var pos=place+rotation*new Vector3(x,0,z);
                    return bed(pos.x,pos.z);
                }
                b.AtlasRuinFooting(a.w,a.d,a.y,Bed);
                if(b.Vertices.Count==0)continue;
                b.RuinRotateVista(place,a.yaw);
                var lo=b.Vertices[0];var hi=lo;
                foreach(var v in b.Vertices){lo=Vector3.Min(lo,v);hi=Vector3.Max(hi,v);}
                // Only build in previously empty exterior/deep space, never on a
                // route or inside an active collider's volume.
                if(!clearBelow(Rect.MinMaxRect(lo.x-.035f,lo.z-.035f,hi.x+.035f,hi.z+.035f),hi.y))continue;
                emit(b,"Support / atlas "+a.title);
            }
        }

        sealed partial class Batch
        {
            internal void AtlasRuinFooting(float w,float d,float top,Func<float,float,float> bed)
            {
                // Bevelled outline with several staggered bedding courses.
                // Bottom vertices are submerged in the actual ravine surface;
                // the continuous crown makes physical contact with the old toe.
                var perimeter=new[] {
                    new Vector2(-.5f,-.35f),new Vector2(-.38f,-.5f),new Vector2(-.10f,-.51f),
                    new Vector2(.17f,-.50f),new Vector2(.41f,-.48f),new Vector2(.52f,-.26f),
                    new Vector2(.49f,.31f),new Vector2(.30f,.50f),new Vector2(.01f,.52f),
                    new Vector2(-.25f,.48f),new Vector2(-.44f,.42f),new Vector2(-.53f,.12f)
                };
                int n=perimeter.Length;
                var rings=new Vector3[5,n];
                float lowest=Mathf.Min(top-1.10f,bed(0,0)-.5f);
                for(int k=0;k<n;k++){
                    var t=perimeter[k];
                    lowest=Mathf.Min(lowest,bed(t.x*w*1.45f,t.y*d*1.62f)-.56f);
                }
                for(int k=0;k<n;k++){
                    var t=perimeter[k];
                    float f=F(.94f,1.12f);
                    rings[0,k]=P(t.x*w*1.43f*f,lowest,t.y*d*1.62f*f);
                    rings[1,k]=P(t.x*w*1.33f*f,Mathf.Lerp(lowest,top,F(.30f,.49f)),t.y*d*1.54f*f);
                    rings[2,k]=P(t.x*w*1.19f*f,Mathf.Lerp(lowest,top,F(.63f,.73f)),t.y*d*1.30f*f);
                    rings[3,k]=P(t.x*w*1.05f,top-.24f-F(0,.12f),t.y*d*1.04f);
                    rings[4,k]=P(t.x*w,top,t.y*d);
                }
                var limestone=Color.Lerp(_stone,_accent,.19f);limestone.a=.115f;
                var rock=Color.Lerp(_stone,_lichen,.19f);rock.a=.19f;
                for(int k=0;k<n;k++){
                    int j=(k+1)%n;
                    for(int h=0;h<4;h++)Q(rings[h,k],rings[h+1,k],rings[h+1,j],rings[h,j],
                        Shade(h>=3?limestone:rock,.83f,1.14f));
                    T(P(0,top,0),rings[4,j],rings[4,k],limestone);
                    T(P(0,lowest,0),rings[0,k],rings[0,j],rock);
                }
            }
        }
    }
}

