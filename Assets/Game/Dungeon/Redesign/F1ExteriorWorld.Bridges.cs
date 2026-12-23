using UnityEngine;

namespace Podz
{
    internal sealed partial class F1ExteriorWorld
    {
        readonly Color bridgeLimestone=new Color(.275f,.25f,.19f,.2f);
        readonly Color bridgeWetStone=new Color(.21f,.275f,.25f,.2f);
        readonly Color bridgeDeepStone=new Color(.17f,.22f,.22f,.2f);

        void BuildBridges()
        {
            // Fixed, coordinated world-space endpoints. Never attach these routes
            // to a playable room; the ruins are distant and inaccessible.
            // North royal causeway: tall round vaults, split-level remains
            // and broken parapets. Its endpoints are the two city terraces.
            BridgeArcade(new Vector3(-55,-7,65),new Vector3(45,6,66),8,6.6f,9.0f,bridgeLimestone,4,0);
            BridgeRockFoot(new Vector3(-38,-15,-5),8.5f,7,2);
            BridgeRockFoot(new Vector3(-54,-15,42),8.5f,7,3);
            BridgeArcade(new Vector3(-38,-15,-5),new Vector3(-54,-15,42),5,4.35f,6.2f,bridgeWetStone,-1,1);
            BridgeStair(new Vector3(-54,-15,42),new Vector3(-55,-7,57),3.65f,bridgeLimestone,2);
            // Western half-submerged pilgrims' route, joined to civic terrace.
            var lowerEnd=new Vector3(-69,-15,-34);
            BridgeRockFoot(lowerEnd,8.5f,7,3);
            BridgeArcade(new Vector3(-44,-15,-21),lowerEnd,3,3.8f,5.2f,bridgeDeepStone,1,3);
            // Southern low ruined causeway near the waterline.
            var southA=new Vector3(-32,-18.5f,-44);
            var southB=new Vector3(-9,-17f,-51);
            BridgeRockFoot(southA,9,7,4);BridgeRockFoot(southB,9,8,5);
            BridgeArcade(southA,southB,3,3.35f,4.2f,bridgeDeepStone,-1,4);
            // Water specialist supplies canal surface @ y=16, width 2.4m.
            // Deck @ y=15.65; neither end is capped over canal.
            BridgeRockFoot(new Vector3(97,15.65f,10),10,10,7);
            BridgeArcade(new Vector3(97,15.65f,10),new Vector3(65,15.65f,10),3,5.4f,7.3f,bridgeWetStone,-1,8,true);
            // Distant kingdom has routes on two very different levels.
            // Exact edges are inside the respective octagonal city foundations.
            BridgeArcade(new Vector3(97,-11,-64),new Vector3(107,-6,-93),3,5.1f,6.2f,bridgeWetStone,-1,12);
            BridgeArcade(new Vector3(-113,-8,84),new Vector3(-123,0,-45),10,5.6f,8.2f,bridgeDeepStone,4,13);
            BridgeArcade(new Vector3(108,-7,44),new Vector3(75,6,76),4,4.9f,7.3f,bridgeLimestone,2,14);
            BridgeArcade(new Vector3(7,-11,99),new Vector3(17,0,120),3,4.4f,5.8f,bridgeWetStone,-1,15);
            // Outer staircase in the descent composition: two flights and an
            // actual masonry intermediate landing, wholly outside play bounds.
            BridgeRockFoot(new Vector3(-31,-14,-53),9f,8f,481);
            BridgeRockFoot(new Vector3(-33,-9,-63),5.6f,5.1f,482);
            BridgeStair(new Vector3(-31,-14,-53),new Vector3(-33,-9,-63),2.8f,bridgeWetStone,483);
            BridgeStair(new Vector3(-33,-9,-63),new Vector3(-39,-5,-65),2.8f,bridgeLimestone,484);
            CityLanternPost(new Vector3(-32,-9,-64),485);
        }

        void BridgeBlock(Vector3 center,Vector3 forward,float length,float width,float height,Color stone)
        {
            if(length<.025f||width<.025f||height<.025f)return;
            var side=Vector3.Cross(Vector3.up,forward).normalized;
            var u=forward*(length*.5f);var v=side*(width*.5f);var h=Vector3.up*(height*.5f);
            var a=center-u-v-h;var b=center+u-v-h;var c=center+u+v-h;var d=center-u+v-h;
            var at=a+2*h;var bt=b+2*h;var ct=c+2*h;var dt=d+2*h;
            Quad(at,bt,ct,dt,Tint(stone,1.08f),Vector3.up);
            Quad(d,c,b,a,Tint(stone,.62f),Vector3.down);
            Quad(a,b,bt,at,Tint(stone,.85f),-side);
            Quad(c,d,dt,ct,Tint(stone,.92f),side);
            Quad(b,c,ct,bt,Tint(stone,.79f),forward);
            Quad(d,a,at,dt,Tint(stone,.79f),-forward);
        }

        void BridgeRockFoot(Vector3 landing,float xSize,float zSize,int seed)
        {
            float baseY=Mathf.Min(landing.y-3,SurfaceY(landing.x,landing.z)-.8f);
            using var modelScope = BeginObject("Bridge-Landing-"+seed,landing);
            var rock=new Color(.30f,.39f,.39f,.1f);
            Rock(new Vector3(landing.x,(baseY+landing.y-1)*.5f,landing.z),
                new Vector3(xSize*.84f,landing.y-baseY+1,zSize*.84f),rock,100+seed);
            Rock(landing+Vector3.down*1.1f,new Vector3(xSize,2.1f,zSize),Tint(rock,1.12f),141+seed);
            BridgeBlock(landing-Vector3.up*.48f,Vector3.forward,zSize*.65f,xSize*.66f,.96f,Tint(bridgeWetStone,.84f));
        }

        void BridgePier(Vector3 deckPoint,Vector3 axis,float width,float halfDepth,float archDrop,Color stone,int index)
        {
            float bed=Mathf.Min(deckPoint.y-3,SurfaceY(deckPoint.x,deckPoint.z)-.9f);
            float pierHead=deckPoint.y-archDrop+.42f;
            if(pierHead-bed<1)return;
            using var modelScope = BeginObject("Bridge-Pier-"+index,new Vector3(deckPoint.x,bed,deckPoint.z));
            float pierLen=halfDepth*2.15f;
            float topBase=Mathf.Min(pierHead-1.6f,Mathf.Max(bed+2.6f,LakeY+1.4f));
            float baseH=Mathf.Max(.45f,topBase-bed);
            // Deep supports are wide, battered stone bases sunk into bedrock;
            // the exposed upper buttress and intermediate rings read as a
            // load-bearing architectural column rather than an extrusion.
            BridgeBlock(new Vector3(deckPoint.x,bed+baseH*.5f,deckPoint.z),axis,
                pierLen*1.38f,width*1.28f,baseH,Tint(bridgeDeepStone,.78f));
            BridgeBlock(new Vector3(deckPoint.x,topBase-.30f,deckPoint.z),axis,pierLen*1.49f,width*1.31f,
                .60f,Tint(stone,.83f));
            if(LakeY>bed+.25f&&LakeY<pierHead-.25f)
                BridgeBlock(new Vector3(deckPoint.x,LakeY-.11f,deckPoint.z),axis,pierLen*1.40f,width*1.31f,
                    .62f,new Color(.12f,.205f,.205f,.20f));
            float shaftBottom=topBase,shaftTop=pierHead-.6f;
            if(shaftTop>shaftBottom)
            {
                BridgeBlock(new Vector3(deckPoint.x,(shaftBottom+shaftTop)*.5f,deckPoint.z),axis,
                    pierLen*.87f,width*.83f,shaftTop-shaftBottom,Tint(stone,.77f));
                int lifts=Mathf.Clamp(Mathf.CeilToInt((shaftTop-shaftBottom)/3.2f),1,12);
                float lift=(shaftTop-shaftBottom)/lifts;
                for(int i=0;i<lifts;i++)
                {
                    float y=shaftBottom+(i+.5f)*lift;
                    float vary=.81f+.08f*Mathf.Sin(index*2.1f+i*1.7f);
                    BridgeBlock(new Vector3(deckPoint.x,y,deckPoint.z),axis,pierLen*.93f,width*.92f,
                        Mathf.Max(.12f,lift-.075f),Tint(stone,vary));
                }
                // Diamond-shaped cutwater on each exposed side, terminated
                // inside the masonry at the shaft cap and never suspended.
                Vector3 side=Vector3.Cross(Vector3.up,axis);
                foreach(float sign in new[]{-1f,1f})
                {
                    Vector3 p=new Vector3(deckPoint.x,shaftBottom,deckPoint.z)+side*sign*(width*.41f);
                    Vector3 a=p-axis*pierLen*.43f,b=p+axis*pierLen*.43f,c=p+side*sign*width*.35f;
                    Vector3 top=p+Vector3.up*Mathf.Min(shaftTop-shaftBottom,4.3f);
                    Tri(a,c,top,Tint(stone,.79f),side*sign-axis);
                    Tri(c,b,top,Tint(stone,.90f),side*sign+axis);
                    Tri(a,b,c,Tint(stone,.74f),Vector3.down);
                }
            }
            BridgeBlock(new Vector3(deckPoint.x,pierHead-.55f,deckPoint.z),axis,pierLen*1.13f,width*1.06f,1.2f,Tint(stone,.88f));
            if(deckPoint.y>pierHead)
                BridgeBlock(new Vector3(deckPoint.x,(pierHead+deckPoint.y)*.5f,deckPoint.z),axis,pierLen,width,deckPoint.y-pierHead,Tint(stone,.91f));
        }

        void BridgeArcade(Vector3 start,Vector3 end,int spans,float width,float drop,Color stone,int brokenSpan,int seed,bool aqueduct=false)
        {
            var planar=end-start;planar.y=0;float length=planar.magnitude;
            if(length<3||spans<1)return;
            var axis=planar/length;var side=Vector3.Cross(Vector3.up,axis);
            float segment=length/spans,pierHalf=Mathf.Min(1.05f,segment*.13f);
            Vector3 Point(float t,float transverse=0,float offset=0)
            {
                return start+axis*t+side*transverse+
                    Vector3.up*(Mathf.Lerp(0,end.y-start.y,t/length)+offset);
            }
            for(int i=0;i<=spans*4;i++)
                if(Protected(Point(length*i/(spans*4f)),width*.58f+1.8f))return;
            for(int i=0;i<=spans;i++)
                BridgePier(Point(i*segment),axis,width,pierHalf,drop,stone,seed*17+i);
            for(int s=0;s<spans;s++)
            {
                float a=s*segment,b=(s+1)*segment,lo=a+pierHalf*.72f,hi=b-pierHalf*.72f;
                bool broken=s==brokenSpan;
                using var spanScope = BeginObject((aqueduct ? "Aqueduct-span-" : "Bridge-span-")+seed+"-"+s,Point(a));
                int pieces=seed>=12?8:12;
                float outerHalf=width*.5f,band=Mathf.Min(1.05f,segment*.085f);
                Vector3 Arch(float angle,float cross,float extra)
                {
                    float t=(lo+hi)*.5f-Mathf.Cos(angle)*(hi-lo)*.5f;
                    return Point(t,cross,-drop+Mathf.Sin(angle)*(drop-.83f)+extra);
                }
                for(int j=0;j<pieces;j++)
                {
                    if(broken&&j>2&&j<pieces-3)continue;
                    float u=j*Mathf.PI/pieces,v=(j+1)*Mathf.PI/pieces;
                    Color c=Tint(stone,.83f+.16f*Mathf.Sin(j*1.7f+s*2.8f+seed));
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float w=sign*outerHalf;
                        // Recessed mortar at wedge joints; separate outer
                        // faces create sculptural masonry without extra objects.
                        float gap=(v-u)*.038f;
                        if(seed<12) Quad(Arch(u,w-.012f*sign,0),Arch(v,w-.012f*sign,0),
                            Arch(v,w-.012f*sign,band),Arch(u,w-.012f*sign,band),Tint(stone,.46f),side*sign);
                        Quad(Arch(u+gap,w+.045f*sign,0),Arch(v-gap,w+.045f*sign,0),
                            Arch(v-gap,w+.045f*sign,band),Arch(u+gap,w+.045f*sign,band),c,side*sign);
                        if(!broken)
                        {
                            float t0=(lo+hi)*.5f-Mathf.Cos(u)*(hi-lo)*.5f;
                            float t1=(lo+hi)*.5f-Mathf.Cos(v)*(hi-lo)*.5f;
                            Quad(Arch(u,w,band),Arch(v,w,band),Point(t1,w,-.58f),Point(t0,w,-.58f),
                                Tint(stone,.84f+.04f*Mathf.Sin(j+s)),side*sign);
                        }
                    }
                    Quad(Arch(u,-outerHalf,0),Arch(u,outerHalf,0),Arch(v,outerHalf,0),Arch(v,-outerHalf,0),Tint(c,.65f),Vector3.down);
                    if(broken||j==0||j==pieces-1)
                        Quad(Arch(u,-outerHalf,band),Arch(v,-outerHalf,band),Arch(v,outerHalf,band),Arch(u,outerHalf,band),Tint(c,.88f),Vector3.up);
                    if(broken&&(j==2||j==pieces-3))
                    {
                        float cut=j==2?v:u;
                        Quad(Arch(cut,-outerHalf,0),Arch(cut,outerHalf,0),Arch(cut,outerHalf,band),Arch(cut,-outerHalf,band),
                            Tint(c,.58f),j==2?axis:-axis);
                    }
                }
                if(broken)
                {
                    float stump=Mathf.Min(2,segment*.18f);
                    BridgeDeck(a,a+stump,Point,axis,side,width,stone,s,seed,false,true);
                    BridgeDeck(b-stump,b,Point,axis,side,width,stone,s,seed,false,true);
                }
                else BridgeDeck(a,b,Point,axis,side,width,stone,s,seed,aqueduct,false);

                if(!aqueduct&&!broken&&(s+seed)%3==1)
                {
                    CityLanternPost(Point(a+.72f,-outerHalf+.77f,0),seed*31+s,1.02f);
                }
            }
        }

        delegate Vector3 BridgePoint(float t,float cross,float offset);

        void BridgeDeck(float a,float b,BridgePoint point,Vector3 axis,Vector3 side,float width,Color stone,int span,int seed,bool aqueduct,bool ruined)
        {
            if(b-a<.08f)return;
            float w=width*.5f,edge=aqueduct?.58f:.64f;
            Quad(point(a,-w,0),point(b,-w,0),point(b,w,0),point(a,w,0),Tint(stone,1.04f),Vector3.up);
            Quad(point(a,w,-edge),point(b,w,-edge),point(b,-w,-edge),point(a,-w,-edge),Tint(stone,.65f),Vector3.down);
            Quad(point(a,-w,-edge),point(b,-w,-edge),point(b,-w,0),point(a,-w,0),Tint(stone,.86f),-side);
            Quad(point(a,w,0),point(b,w,0),point(b,w,-edge),point(a,w,-edge),Tint(stone,.84f),side);
            if(ruined)
            {
                Quad(point(a,-w,-edge),point(a,-w,0),point(a,w,0),point(a,w,-edge),Tint(stone,.69f),-axis);
                Quad(point(b,w,-edge),point(b,w,0),point(b,-w,0),point(b,-w,-edge),Tint(stone,.69f),axis);
            }
            int blocks=Mathf.Max(1,Mathf.CeilToInt((b-a)/(seed>=12?2.45f:1.75f)));
            for(int k=0;k<blocks;k++)
            {
                float t0=Mathf.Lerp(a,b,k/(float)blocks),t1=Mathf.Lerp(a,b,(k+1)/(float)blocks),len=t1-t0;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    if(!aqueduct&&((k*13+span*7+seed+sign)%11==0||ruined&&k==blocks-1))continue;
                    float h=aqueduct?.82f:.72f+.29f*Mathf.Sin(k*.7f+span*2.7f),railWidth=aqueduct?1.05f:.46f;
                    BridgeBlock(point((t0+t1)*.5f,sign*(w-railWidth*.5f),h*.5f),axis,
                        len+.045f,railWidth,h,Tint(stone,.85f+.09f*Mathf.Sin(k*2f+span)));
                    if(seed<12) BridgeBlock(point((t0+t1)*.5f,sign*(w-railWidth*.5f),h+.095f),axis,len+.06f,railWidth+.15f,.19f,Tint(stone,1.03f));
                }
            }
            if(ruined)
                for(int i=0;i<3;i++)
                {
                    float sideSign=i%2==0?1:-1;float t=i%2==0?a+.27f:b-.27f;
                    BridgeBlock(point(t,sideSign*(w-.61f),.18f),axis,.47f+i*.12f,.62f,.35f+i*.08f,Tint(stone,.78f));
                }
        }

        void BridgeStair(Vector3 a,Vector3 b,float width,Color stone,int seed)
        {
            var f=b-a;f.y=0;float length=f.magnitude;
            if(length<.5f)return;
            f/=length;var side=Vector3.Cross(Vector3.up,f);
            using var modelScope = BeginObject("Bridge-Stair-"+seed,a);
            if(Protected(a,width)||Protected(b,width))return;
            int steps=Mathf.Clamp(Mathf.CeilToInt(Mathf.Abs(b.y-a.y)/.38f),4,40);
            float run=length/steps;
            float low=Mathf.Min(SurfaceY((a.x+b.x)*.5f,(a.z+b.z)*.5f)-1,a.y-2);
            for(int i=0;i<steps;i++)
            {
                float t=(i+.5f)/steps,y=Mathf.Lerp(a.y,b.y,i/(float)steps);
                var p=Vector3.Lerp(a,b,t);p.y=y;
                float bottom=Mathf.Min(y-.8f,Mathf.Max(low,SurfaceY(p.x,p.z)-.75f));
                BridgeBlock(new Vector3(p.x,(bottom+y)*.5f,p.z),f,run+.035f,width,y-bottom,Tint(stone,.84f+.11f*Mathf.Sin(i*2.1f+seed)));
                for(int s=-1;s<=1;s+=2)
                {
                    if((i+seed+s)%9==0 || (i+seed)%13==0)continue;
                    BridgeBlock(p+side*s*(width*.5f-.25f)+Vector3.up*.45f,f,run+.04f,.46f,.90f,Tint(stone,.88f));
                }
            }
        }
    }
}
