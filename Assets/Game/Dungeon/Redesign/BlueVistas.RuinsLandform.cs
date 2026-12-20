
using UnityEngine;

namespace Podz
{
    internal static partial class BlueVistas
    {
        // Artistic contour for the surveyed fixed F2 blue cells only. All terrain,
        // planting and water anchors reuse the same field of vertex positions.
        // Never call this outside the existing surveyed layout/mask guard.
        static float RuinsLandformHeight(float x,float z,float prior,float channelDistance,float clearance)
        {
            // No touch at the old protected halo or the waterway; no gap at a batch edge.
            float safe=RuinLandSmooth(.75f,4.35f,clearance);
            float dry=RuinLandSmooth(2.90f,7.15f,channelDistance);
            if(safe*dry<.0001f) return prior;

            // Interlocking north-west ridge, counter-slopes behind the east-vault
            // silhouette, and southern flanks. Not individual pillars/islands:
            // the common terrace envelope and low underlying apron overlap.
            float northwest=RuinLandOval(x,z,-17f,52f,29f,20.5f,.92f,-.3919f);
            float west=RuinLandOval(x,z,-27f,28.5f,18.5f,40f,.999f,.04471f);
            float north=RuinLandOval(x,z,24.5f,68f,42.5f,18.5f,.98f,.199f);
            float east=RuinLandOval(x,z,58f,40f,22f,39f,.98f,-.199f);
            float south=RuinLandOval(x,z,13f,-12f,34f,15f,.966f,-.2586f);
            float buttress=Mathf.Max(Mathf.Max(northwest,west*.86f),Mathf.Max(Mathf.Max(north*.85f,east*.94f),south*.66f));
            float overlap=1f-(1f-northwest*.55f)*(1f-west*.53f)*(1f-north*.52f)*(1f-east*.55f)*(1f-south*.49f);
            float envelope=Mathf.Clamp01(buttress*.72f+overlap*.62f);
            // Slanted beds and broken ledge depth, large enough to survive a 2m grid.
            float beds=Mathf.Clamp01(envelope + .095f*Mathf.Sin(x*.116f-z*.202f)
                + .108f*(Mathf.PerlinNoise(x*.123f+17.1f,z*.095f+31.8f)-.5f));
            float terrace=.70f*RuinLandSmooth(.15f,.26f,beds)
                        +1.02f*RuinLandSmooth(.40f,.53f,beds)
                        +1.68f*RuinLandSmooth(.68f,.84f,beds);
            // A broad lower apron makes the geology continuous in the blue zone
            // without concealing or raising the original floor/architecture.
            float apron=.44f+.57f*overlap;
            float shift=(apron+terrace)*safe*dry;
            return prior+Mathf.Min(shift,Mathf.Max(0f,-1.30f-prior));
        }

        static float RuinLandSmooth(float lo,float hi,float value)
        {
            float s=Mathf.Clamp01((value-lo)/(hi-lo));
            return s*s*(3f-2f*s);
        }

        static float RuinLandOval(float x,float z,float cx,float cz,float wx,float wz,float c,float s)
        {
            float dx=x-cx,dz=z-cz;
            float a=(dx*c+dz*s)/wx,b=(dz*c-dx*s)/wz;
            return 1f-RuinLandSmooth(.06f,.99f,a*a+b*b);
        }
    }
}
