using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        // Decorative masonry follows each solid run supplied by the collider pass.
        // Coordinates are local to the floor. Do not bridge two runs across a doorway.
        static void UrbanEdge(Backdrop b, int floor, Vector3 a, Vector3 z, Vector3 outward, Color tone, int seed)
        {
            var span=z-a;
            float length=span.magnitude;
            if(length<.005f)return;
            bool city=floor==4;
            bool street=city && Mathf.Abs(a.z+18f)<.6f && Mathf.Abs(z.z+18f)<.6f &&
                        Mathf.Min(Mathf.Abs(a.x),Mathf.Abs(z.x))<9f;
            bool avenue=city && a.z>17.5f && z.z>17.5f &&
                        Mathf.Min(Mathf.Abs(a.x),Mathf.Abs(z.x))<4f;
            int motif=seed&0x7fffffff;
            var up=Vector3.up;
            var along=span/length;
            var cut=city?new Color(.365f,.236f,.194f):new Color(.335f,.372f,.419f);
            var ash=city?new Color(.166f,.106f,.099f):new Color(.147f,.178f,.228f);
            var coping=city?new Color(.528f,.343f,.23f):new Color(.557f,.49f,.366f);
            var stone=Color.Lerp(tone,cut,.71f);
            float reach=street?.365f:(city?.69f:.50f);
            float yaw=Mathf.Atan2(along.x,along.z)*Mathf.Rad2Deg;
            Vector3 P(float t,float d,float h)=>a+span*t+outward*d+up*h;

            // Each stone has a buried heel, a chipped slanting face and a lighter
            // bed exposed along its broken top. A narrow shadow joint separates courses.
            void Ashlar(float l,float r,float h0,float h1,int k,Color c)
            {
                float bite=(r-l)*(.028f+.019f*(k%5));
                float d=.027f+.009f*(k%7);
                float back=reach*(.86f+.04f*(k%4));
                float shoulder=city?.071f+.021f*(k%5):.033f+.014f*(k%3);
                var v0=P(l,d,-.22f);
                var v1=P(r,d+.007f,-.22f);
                var v2=P(r-bite*.47f,d+shoulder,h1);
                var v3=P(l+bite,d+shoulder*.68f,h0);
                var w0=P(l,back,-1.35f);
                var w1=P(r,back,-1.35f);
                var w2=P(r-bite,back-.015f,h1-(city?.12f:.027f));
                var w3=P(l+bite*.38f,back,h0+(k%3-1)*.066f);
                var side=Color.Lerp(ash,c,.42f);
                b.Quad(v0,v3,v2,v1,c);
                b.Quad(v3,w3,w2,v2,Color.Lerp(c,coping,.58f));
                b.Quad(v0,w0,w3,v3,side);
                b.Quad(v1,v2,w2,w1,side);
                b.Quad(w0,w1,w2,w3,Color.Lerp(c,ash,.27f));
                if(city || h0<.58f || h1<.58f)return;
                // Both ends meet the surface at the same fraction of their height.
                var u=Vector3.Lerp(v0,v3,.69f)-outward*.006f;
                var v=Vector3.Lerp(v1,v2,.69f)-outward*.006f;
                b.Quad(u,v,v+up*.018f,u+up*.018f,ash);
            }

            bool rail=!avenue && length>1.44f && motif%5==1;
            bool kit=!street && !avenue && !rail && length>1.18f && motif%9==2;
            int stones=Mathf.Clamp(Mathf.CeilToInt(length/(rail?1.52f:.86f)),1,4);
            float step=1f/stones;
            float at=0;
            for(int i=0;i<stones;i++)
            {
                int k=(motif%503+i*73)%193;
                float next=i==stones-1?1f:step*(i+1+.035f*(k%9-4));
                float h=city?.36f+.055f*(k%9):.61f+.055f*(k%5);
                if(!city && !kit && (k%5==0 || k%7==3))h+=.27f;
                if(avenue || kit || rail)h=.30f+.028f*(k%4);
                float tilt=(city?.048f:.012f)*(k%7-3);
                var face=Color.Lerp(stone,ash,.044f*(k%9));
                Ashlar(at,next,h-tilt,h+tilt,k,face);
                at=next;
            }

            if(kit)
            {
                // Kenney CC0: Castle Kit battlement, or Fantasy Town broken masonry
                // and roof high-gable. Sink the base in the rubble; no extra objects.
                bool roof=city && motif%2==0;
                string id=roof?"house":city || motif%2==1?"ruin":"wall";
                float height=roof?.89f:1.17f;
                b.Model(id,P(.5f,reach*.54f,-.085f),new Vector3(reach*.83f,height,.935f*length),yaw,roof?ash:stone);
            }
            else if(rail)
            {
                // Wrought bars over a low plinth, or a fire-darkened palisade
                // with a sagging rail. Both ends of every beam meet a real post.
                float d=street?.204f:.245f;
                float h=city?.88f:1.01f;
                float tip=city?.57f+.055f*(motif%5):1.01f;
                float radius=city?.082f:.042f;
                var wood=city?new Color(.134f,.081f,.064f):new Color(.087f,.107f,.136f);
                var left=P(.075f,d,h);
                var right=P(.925f,d,tip);
                b.Tube(P(.075f,d,-.07f),left+up*.09f,radius,radius*.8f,wood,4);
                b.Tube(P(.925f,d,-.07f),right+up*.09f,radius,radius*.69f,wood,4);
                b.Tube(left,right,radius*.79f,radius*.64f,wood,4);
                if(length>1.64f && motif%2==0)
                {
                    if(city)b.Tube(left-up*.16f,P(.89f,d,.09f),.058f,.046f,wood,4);
                    else b.Tube((left+right)*.5f,P(.5f,d,.15f),.025f,.033f,wood,4);
                }
                if(!city)
                {
                    var m=(left+right)*.5f-outward*.017f;
                    var wing=along*.083f;
                    b.Quad(m-wing,m+up*.115f,m+wing,m-up*.115f,new Color(.62f,.383f,.141f));
                }
            }
            else if(city && !avenue && !street && length>1.08f)
            {
                // Fallen terracotta tiles lean into the broken facade. Their high
                // edges are bedded in the stone; the eaves are buried in the apron.
                int tiles=motif%3+1;
                for(int i=0;i<tiles;i++)
                {
                    float t=.13f+.061f*(motif%6)+i*.151f;
                    float lift=.255f+.042f*((i+motif%7)%5);
                    var p=P(t,.068f,lift);
                    var q=P(t+.055f,.008f,-.045f);
                    var w=along*(length*.138f);
                    var terracotta=Color.Lerp(ash,new Color(.565f,.176f,.089f),.41f+.19f*i);
                    b.Quad(q,p,p+w,q+w,terracotta);
                    b.Quad(q+w,p+w,p+w+outward*.028f,q+w+outward*.028f,ash);
                }
            }
        }
    }
}

