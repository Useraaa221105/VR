using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            internal void DressReferenceCity()
            {
                if(_atlas==null || Eye.z > -18f) return; // Authored street only, not the legacy fallback box.
                var stone=new Color(.64f,.49f,.40f);
                var edge=new Color(.85f,.65f,.45f);
                var soot=new Color(.25f,.19f,.17f);
                var iron=new Color(.33f,.222f,.132f);
                var red=new Color(.50f,.12f,.058f);
                float z=-18.88f; const float span=4.52f, spring=2.57f, rise=2.28f;
                void Stone(string part,Vector3 at,Vector3 size,float yaw=0,float roll=0,float warmth=.35f)
                    =>GrottoModel(part,at,size,yaw,Color.Lerp(stone,edge,warmth),AtlasStone,roll);
                for(int s=-1;s<=1;s+=2)
                {
                    float x=s*span;
                    // Bases sit among the existing pair of street ruins. Keep
                    // the travel lane open, and never place geometry beside the cover pillars.
                    Stone("pillar",new Vector3(x,-.10f,z),new Vector3(1.02f,spring+.20f,1.08f));
                    Stone("floor_tile_small_broken_A",new Vector3(x,-.015f,z-.12f),new Vector3(1.42f,.31f,1.39f));
                    Stone("floor_tile_small_broken_A",new Vector3(x,spring-.18f,z),new Vector3(1.27f,.34f,1.23f));
                    var torch=new Vector3(s*4.49f,0,z-1.11f);
                    Stone("pillar",torch-new Vector3(0,.05f,0),new Vector3(.68f,.89f,.70f));
                    Tube(torch+Vector3.up*.63f,torch+Vector3.up*.87f,.18f,.32f,iron,12);
                    // Open iron brazier: fuel is below the hoop so the visible flame
                    // rises through the basket instead of out of a solid metal lid.
                    for(int j=0;j<12;j++){
                        float rimAngle=j*Mathf.PI/6, nextAngle=(j+1)*Mathf.PI/6;
                        var u=new Vector3(Mathf.Cos(rimAngle),0,Mathf.Sin(rimAngle));
                        var v=new Vector3(Mathf.Cos(nextAngle),0,Mathf.Sin(nextAngle));
                        Tube(torch+u*.36f+Vector3.up*1.03f,torch+v*.36f+Vector3.up*1.03f,.027f,.027f,soot,4);
                        if(j%2==0)Tube(torch+u*.28f+Vector3.up*.84f,torch+u*.36f+Vector3.up*1.03f,.022f,.023f,iron,4);
                    }
                    FarEmbers(torch+Vector3.up*.93f,Vector3.back,Vector3.right,.34f);
                    for(int i=0;i<5;i++){
                        float hz=z-1.4f-i*.61f;
                        var tread=new Vector3(s*(5.08f+i*.055f),-.09f,hz);
                        StrataBlock(tread+Vector3.up*.26f,new Vector3(.65f,.49f,.62f),stone,0f);
                    }
                    // Soot-streaked pennants tuck behind the stone on the street side.
                    var b=new Vector3(x+s*.38f,spring-.36f,z-.56f);
                    var a=b+Vector3.up*1.62f;
                    Quad(a-Vector3.right*.29f,a+Vector3.right*.29f,b+Vector3.right*.26f,b-Vector3.right*.27f,red);
                    Quad(b-Vector3.right*.27f,b+Vector3.right*.26f,b+Vector3.right*.11f-Vector3.up*.47f,
                         b-Vector3.right*.21f-Vector3.up*.34f,red*.61f);
                }
                // One continuous barrel carries the two dressed faces, giving the
                // stone thickness through the passage and bearing into the imposts.
                Vector3 ArchLine(float a,float depth,float width,float height)
                    => new Vector3(Mathf.Cos(a)*width,spring+Mathf.Sin(a)*height,z+depth);
                for(int i=0;i<36;i++){
                    float a=i*Mathf.PI/36,b=(i+1)*Mathf.PI/36;
                    var shade=Color.Lerp(stone,soot,.25f+.09f*Mathf.Sin(i*2.7f));
                    CaveWater(ArchLine(a,-.52f,span-.21f,rise-.22f),ArchLine(a,.52f,span-.21f,rise-.22f),
                        ArchLine(b,.52f,span-.21f,rise-.22f),ArchLine(b,-.52f,span-.21f,rise-.22f),shade,AtlasStone);
                }
                // Visible, rounded double masonry ring; spring on both true piers.
                for(int ring=0;ring<2;ring++)
                for(int i=0;i<19;i++)
                {
                    float a=(i+.50f)*Mathf.PI/19;
                    var at=new Vector3(Mathf.Cos(a)*(span+.13f*ring),
                        spring+Mathf.Sin(a)*(rise+.12f*ring)-.25f,z+(ring-.5f)*.51f);
                    Stone("floor_tile_small_broken_A",at,new Vector3(.76f,.58f+.09f*ring,.66f),
                        0,a*Mathf.Rad2Deg-90f,.24f+(i%5)*.11f);
                }

                // Both banks of the far city rise above the court. Two tiers of
                // arcades follow different heights, with fires only in a few bays.
                for(int s=-1;s<=1;s+=2)
                for(int tier=0;tier<2;tier++)
                {
                    float zFar=29.2f+tier*11.4f;
                    float halfX=24.6f+tier*7.2f;
                    float upper=2.75f+tier*7.15f;
                    const float pitch=3.73f;
                    for(int i=0;i<4;i++)
                    {
                        float x=s*(halfX+i*pitch);
                        float y=upper+i*.48f;
                        float zp=zFar+i*1.3f;
                        float h=tier==0?4.65f:4.20f;
                        float yaw=-s*17f;
                        StrataBlock(new Vector3(x,(y-7)*.5f,zp+.4f),new Vector3(3.88f,y+7,2.4f),soot,yaw);
                        Stone("wall_doorway_sides",new Vector3(x,y-.07f,zp),new Vector3(4.01f,h,1.20f),yaw,0,.24f+i*.10f);
                        // Parapet cap spreads the weight across pier heads;
                        // warm windows are recessed behind the forward arch lip.
                        Stone("floor_tile_small_broken_A",new Vector3(x,y+h-.14f,zp),
                            new Vector3(3.84f,.30f,1.58f),yaw,0,.16f);
                        if((i+tier)%3!=1)
                            FarEmbers(new Vector3(x,y+.10f,zp+.26f),Vector3.back,Vector3.right,
                                .45f+((i+s+2)%3)*.10f);
                    }
                }
            }
        }
    }
}
