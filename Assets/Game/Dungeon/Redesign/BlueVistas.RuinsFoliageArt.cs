using System;
using UnityEngine;

namespace Podz
{
    internal static partial class BlueVistas
    {
        // Anchor must lie on confirmed new/blue terrain or masonry. For a hanging
        // curtain, put it over the outer edge, no farther than .15*scale from stone.
        // toward is the outward horizontal direction; all numbers are local metres.
        static bool DrawRuinsFoliageArt(Batch batch,Vector3 anchor,Vector3 toward,bool hanging,
                                       float scale,Func<Rect,bool> safe,ref int remainingTriangles)
        {
            if(batch==null||safe==null||scale<.35f||scale>3f)return false;
            float radius=scale*(hanging?2.45f:2.9f);
            var box=new Rect(anchor.x-radius,anchor.z-radius,2*radius,2*radius);
            if(!safe(box))return false;
            toward.y=0;
            if(toward.sqrMagnitude<.01f)toward=Vector3.forward;else toward=toward.normalized;
            int upper=hanging?451:228;
            if(remainingTriangles<upper)return false;
            int before=batch.Vertices.Count/3;
            batch.PaintRuinsFoliage(anchor,toward,hanging,scale);
            remainingTriangles-=batch.Vertices.Count/3-before;
            return true;
        }

        sealed partial class Batch
        {
            void RuinArtBlade(Vector3 start,Vector3 look,Vector3 tangent,
                              float length,float width,Color shade)
            {
                var joint=start+look*(length*.47f);
                var tip=start+look*length+Vector3.up*(length*.14f);
                var crest=joint+Vector3.up*(width*.24f);
                var left=joint+tangent*width;
                var right=joint-tangent*width;
                // Two opaque folded faces, manually double-sided for upward/downward views.
                T(start,left,crest,shade);T(crest,left,start,shade);
                T(left,tip,crest,shade);T(crest,tip,left,shade);
                var lit=Shade(shade,1.12f,1.27f);
                T(start,crest,right,lit);T(right,crest,start,lit);
                T(crest,tip,right,lit);T(right,tip,crest,lit);
            }

            internal void PaintRuinsFoliage(Vector3 at,Vector3 outward,bool hanging,float s)
            {
                var side=Vector3.Cross(Vector3.up,outward).normalized;
                var stem=new Color(.27f,.24f,.105f,0).linear;
                var deep=new Color(.20f,.30f,.13f,.44f).linear;
                var frond=new Color(.40f,.48f,.22f,.44f).linear;
                // Broad joined growth pads, emerging from the substrate, not detached balls.
                int pads=hanging?3:4;
                for(int i=0;i<pads;i++){
                    var p=at+side*(i-(pads-1)*.5f)*s*.45f+outward*s*F(-.23f,.23f);
                    var olive=Color.Lerp(deep,frond,F(.15f,.67f));
                    Stratum(p.x,p.z,s*F(.43f,.58f),s*F(.34f,.45f),
                            p.y-s*.14f,s*F(.21f,.31f),5,olive,.07f);
                    for(int j=0;j<4;j++){
                        float a=i*.83f+j*1.57f+F(-.34f,.34f);
                        var dir=(side*Mathf.Sin(a)+outward*Mathf.Cos(a)+Vector3.up*F(.12f,.75f)).normalized;
                        var cross=Vector3.Cross(Vector3.up,dir).normalized;
                        RuinArtBlade(p+Vector3.up*s*.035f,dir,cross,s*F(.31f,.68f),
                                     s*F(.072f,.128f),Shade(olive,.75f,1.29f));
                    }
                }
                if(!hanging)return;
                // Stagger the lengths and branch directions. Start inside the growth pad;
                // the strand first falls over the lip and then curves back toward the face.
                for(int i=0;i<5;i++){
                    float root=(i-2)*.35f*s;
                    float drop=F(1.05f,2.52f)*s;
                    float sway=F(-.31f,.31f)*s;
                    var prior=at+side*root+Vector3.up*(.08f*s)-outward*(.10f*s);
                    for(int j=1;j<=4;j++){
                        float progress=j*.25f;
                        var node=at+side*(root+sway*progress+.095f*s*Mathf.Sin(i*.63f+j*1.76f))+
                                 outward*(s*(.13f+.32f*Mathf.Sin(progress*2.18f)))-
                                 Vector3.up*(drop*progress*progress);
                        Beam(prior,node,s*(.022f-.0033f*j),s*(.019f-.0033f*j),stem,3);
                        var leafBase=Vector3.Lerp(prior,node,.59f);
                        var handed=((i+j)&1)==0?-1f:1f;
                        var leafRay=(side*(handed*.83f)+outward*.36f-Vector3.up*.63f).normalized;
                        RuinArtBlade(leafBase,leafRay,
                                     Vector3.Cross(outward,leafRay).normalized,
                                     s*F(.24f,.44f)*(1.08f-progress*.26f),
                                     s*F(.062f,.105f),Color.Lerp(deep,frond,F(.12f,.75f)));
                        prior=node;
                    }
                }
            }
        }
    }
}
