using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        // The actual wall collider stays where it was. Each cross-section runs from
        // the buried foot to the visible shoulder and down the far face of the bank.
        struct NatureRib
        {
            internal Vector3 foot, ledge, lip, crown, back, drop;
        }

        static void NatureEdge(Backdrop b, int floor, Vector3 a, Vector3 z, Vector3 outward, Color tone, int seed)
        {
            var span=z-a;
            float length=span.magnitude;
            if(length<.005f)return;
            bool ruins=floor==2;
            var along=span/length;
            var up=Vector3.up;
            int motif=seed&0x7fffffff;
            int count=Mathf.Clamp(Mathf.CeilToInt(length/.82f),2,5);
            var stone=Color.Lerp(tone,ruins?new Color(.303f,.281f,.213f):new Color(.107f,.146f,.135f),.79f);
            var soil=ruins?new Color(.166f,.176f,.093f):new Color(.080f,.109f,.104f);
            var growth=ruins?new Color(.215f,.309f,.084f):new Color(.164f,.276f,.126f);
            var tips=ruins?new Color(.424f,.490f,.172f):new Color(.266f,.413f,.174f);
            var wood=ruins?new Color(.205f,.138f,.072f):new Color(.183f,.119f,.064f);

            // Sample the same coordinates on both sides of a joint. Never use
            // per-run random numbers for the profile: the two rims must meet.
            NatureRib Rib(Vector3 p)
            {
                float n=Mathf.Clamp01(Mathf.PerlinNoise(83.7f+p.x*.69f,23.9f+p.z*.77f));
                float f=Mathf.Clamp01(Mathf.PerlinNoise(51.3f+p.x*1.39f,64.2f+p.z*1.65f));
                float h=ruins?.70f+n*.38f+f*.14f:.44f+n*.75f+f*.18f;
                float face=.17f+.123f*f+(ruins?0:.15f*n);
                float shoulder=ruins?face+.026f:face+.06f+.12f*n;
                float top=shoulder+(ruins?.043f:.10f+.27f*f);
                return new NatureRib {
                    foot=p+outward*.073f-up*.12f,
                    ledge=p+outward*face+up*(ruins?.235f+.14f*n:.115f+.23f*f),
                    lip=p+outward*shoulder+up*(h-(ruins?.07f+.09f*f:.095f+.23f*n)),
                    crown=p+outward*top+up*h,
                    back=p+outward*(top+.255f+.14f*n)+up*(h-(ruins?.06f*f:.22f*f)),
                    drop=p+outward*(1.02f+.22f*n)-up*2.8f
                };
            }

            void End(NatureRib r)
            {
                b.Quad(r.foot,r.ledge,r.lip,r.crown,stone);
                b.Quad(r.foot,r.crown,r.back,r.drop,soil);
            }

            var last=Rib(a);
            var anchor=last;
            End(last);
            for(int i=1;i<=count;++i)
            {
                var here=Rib(i==count?z:Vector3.Lerp(a,z,i/(float)count));
                float damp=Mathf.PerlinNoise(14.9f+here.crown.x*.51f,67.5f+here.crown.z*.57f);
                var face=Color.Lerp(stone,soil,.14f+.27f*((motif%17+i*7)%11)/10f);
                var cap=Color.Lerp(stone,growth,Mathf.Clamp01((damp-.27f)*2.8f));
                if(ruins) b.Quad(last.foot,here.foot,here.ledge,last.ledge,Color.Lerp(soil,face,.4f));
                else b.StrataQuad(last.foot,here.foot,here.ledge,last.ledge,Color.Lerp(soil,face,.24f));
                if(ruins) b.StrataQuad(last.ledge,here.ledge,here.lip,last.lip,face*.88f);
                else
                {
                    float x=2.5f+here.lip.x*.8f, depth=17.4f+here.lip.z*.75f;
                    var shoulderEnd=Vector3.Lerp(here.ledge,here.lip,.46f+.24f*Mathf.PerlinNoise(x,depth))+outward*.048f;
                    x=2.5f+last.lip.x*.8f; depth=17.4f+last.lip.z*.75f;
                    var shoulderStart=Vector3.Lerp(last.ledge,last.lip,.46f+.24f*Mathf.PerlinNoise(x,depth))+outward*.048f;
                    b.StrataQuad(last.ledge,here.ledge,shoulderEnd,shoulderStart,face*.79f);
                    b.StrataQuad(shoulderStart,shoulderEnd,here.lip,last.lip,face*.96f);
                }
                b.Quad(last.lip,here.lip,here.crown,last.crown,Color.Lerp(face,cap,.64f));
                if(ruins) b.Quad(last.crown,here.crown,here.back,last.back,cap);
                else b.StrataQuad(last.crown,here.crown,here.back,last.back,Color.Lerp(cap,soil,.22f));
                b.Quad(last.back,here.back,here.drop,last.drop,Color.Lerp(soil,face,.26f));
                if(i==count/2)anchor=here;
                last=here;
            }
            End(last);
            if(length<.68f)return;

            // Stems grow from a mesh vertex, rather than a sampled height above it.
            // Two-sided tapered leaves cost one triangle apiece (Tri rejects empty halves).
            if(ruins?motif%13==0:motif%3!=0)
            {
                var tuft=anchor.crown-up*.045f;
                int blades=ruins?8:5;
                for(int j=0;j<blades;j++)
                {
                    float bend=(j/(float)(blades-1)-.5f);
                    float h=(ruins?.23f:.115f)+((motif%17+j*5)%9)*(ruins?.041f:.022f);
                    var tip=tuft+along*(bend*.48f)+up*h+outward*((j%3-1)*.094f);
                    var width=along*(.017f+.008f*(j%3))+outward*((j%2==0?1:-1)*.018f);
                    b.Quad(tuft-width,tuft+width,tip,tip,j%3==0?tips:growth);
                }
            }

            // A forked root in the caves, hanging ivy over weathered stone in the cloister.
            if(ruins?motif%11==2:motif%4==1)
            {
                var strand=ruins?growth:wood;
                var width=along*(ruins?.057f:.038f);
                var start=anchor.crown+outward*.04f-up*.03f;
                var knee=anchor.lip-outward*.045f+along*.036f;
                var toe=anchor.ledge-outward*.064f-along*.09f;
                var end=anchor.foot+outward*.038f+along*.016f;
                b.Quad(start-width,start+width,knee+width,knee-width,strand);
                b.Quad(knee-width,knee+width,toe+width*.52f,toe-width*.52f,strand);
                b.Quad(toe-width*.52f,toe+width*.52f,end,end,strand);
                var fork=anchor.ledge+along*.17f;
                b.Quad(knee-width*.56f,knee+width*.56f,fork,fork,strand);
                if(ruins)for(int j=0;j<5;++j)
                {
                    var stem=Vector3.Lerp(knee,toe,.13f+.17f*j);
                    var tip=stem+along*(j%2==0?.148f:-.13f)-up*.112f;
                    b.Quad(stem+up*.04f,stem-up*.061f,tip,tip,j%2==0?tips:growth);
                }
            }

            if(length<1.38f)return;
            // Short broken stretches, never a repeating fence. Both ends of the
            // surviving rail meet a sunk post. Keep every post and rail in the run.
            if(ruins&&motif%27==3)
            {
                var l=Vector3.Lerp(a,z,.20f)+outward*.39f;
                var r=Vector3.Lerp(a,z,.76f)+outward*.43f;
                var head=l+up*1.29f+along*.058f;
                var stub=r+up*1.11f-along*.069f;
                b.Tube(l-up*.07f,head,.068f,.046f,wood,4);
                b.Tube(r-up*.07f,stub,.061f,.045f,wood,4);
                b.Tube(head-up*.113f,stub-up*.085f,.051f,.038f,wood,4);
            }

            // Reuse the imported Kenney meshes. The placement also fits their
            // rotated bounding radius, even on the shortest decorated spans.
            var nest=anchor.crown+outward*.097f-up*.108f;
            if(!ruins && motif%9==0)
                b.Model("mushroom",nest,new Vector3(.265f,.404f,.253f),motif%133,new Color(.71f,.43f,.19f));
            else if(!ruins && motif%7==2)
                b.Model("rock",nest-up*.093f,new Vector3(.54f,.43f,.47f),motif%81,stone);
            else if(ruins && motif%11==6 && length>1.65f)
                b.Model("ruin",(a+z)*.5f+outward*.59f-up*.11f,new Vector3(.91f,1.44f,.32f),
                    Mathf.Atan2(-along.z,along.x)*Mathf.Rad2Deg,stone);
        }
    }
}
