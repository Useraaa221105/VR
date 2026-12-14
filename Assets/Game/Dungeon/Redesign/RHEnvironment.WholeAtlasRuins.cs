using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Fixed medieval quarter. Visual terraces never enter the existing
            // floor footprint or passage graph, and never install colliders.
            internal void DressWholeAtlasRuins()
            {
                if (Rooms.Length != 8 || _atlas == null) return;
                Vector3[] axes = {Vector3.back, Vector3.left, Vector3.back, Vector3.right,
                    Vector3.forward, Vector3.forward, Vector3.right, Vector3.right};
                var bone = new Color(.76f,.67f,.46f);
                var old = new Color(.61f,.56f,.38f);
                var shade = new Color(.43f,.44f,.24f);
                var leaf = new Color(.61f,.61f,.28f);
                var vine = new Color(.34f,.39f,.17f);
                var water = new Color(.22f,.47f,.36f);
                var wood = new Color(.34f,.21f,.09f);

                for(int i=0;i<8;i++){
                    if(i==6) continue; // existing bespoke colonnade is retained.
                    var r=Rooms[i]; var f=axes[i]; var s=Vector3.Cross(Vector3.up,f);
                    float reach=Mathf.Abs(f.x)>.5f?r.extents.x:r.extents.z;
                    var edge=r.center+f*reach;
                    float yaw=Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;
                    Vector3 P(float x,float y,float z)=>edge+s*x+Vector3.up*y+f*z;
                    Vector3 Size(float w,float h,float z)=>Mathf.Abs(f.x)>.5f?new Vector3(z,h,w):new Vector3(w,h,z);
                    void S(string id,float x,float y,float z,float w,float h,float l,Color c,float angle=0,float roll=0)
                        =>GrottoModel(id,P(x,y,z),new Vector3(w,h,l),yaw+angle,c,AtlasStone,roll);
                    void Terrace(float x,float y,float z,float w,float depth,int seed)
                    {
                        // Textured cap covers the join onto an irregular rock
                        // cheek; far terraces are decorative, not fake paths.
                        CaveScan(P(x,y-4.9f,z+.14f),Size(w+.48f,5.05f,depth+.60f),yaw+19+seed*3,shade);
                        S("floor_tile_small_broken_A",x,y-.31f,z,w,.36f,depth,old,(seed%3-1)*3);
                    }
                    void Arch(float x,float y,float z,float width,float height,bool plants=true)
                    {
                        S("wall_archedwindow_open",x,y,z,width,height,1.31f,bone);
                        foreach(int j in new[]{-1,1})
                            S("pillar",x+j*width*.42f,y-.03f,z-.43f,Mathf.Min(.99f,width*.15f),height*.66f,.88f,old,j*3);
                        if(plants) NatureIvy(this,P(x-width*.34f,y+height*.81f,z-.70f),height*.52f,vine,leaf,i*52+12);
                    }
                    void Grove(float x,float y,float z,float scale)
                    {
                        Model("tree",P(x,y,z),new Vector3(3.2f,4.1f,3.8f)*scale,yaw+23,leaf*.82f);
                        for(int j=0;j<4;j++)NatureGrass(this,P(x-.67f+j*.43f,y+.08f,z-.54f+j*.14f),(.41f+j*.045f)*scale,leaf,i*6+j);
                    }
                    void Lamp(float x,float y,float z,float h)
                    {
                        S("pillar",x,y,z,.30f,h,.29f,old);
                        var hot=new Color(1f,.68f,.27f);
                        var p=P(x,y+h+.01f,z);
                        CaveWater(p-s*.076f,p+s*.076f,p+s*.022f+Vector3.up*.21f,p-s*.031f+Vector3.up*.21f,hot,AtlasEmber);
                        CaveWater(p-f*.075f,p+f*.075f,p+f*.024f+Vector3.up*.21f,p-f*.03f+Vector3.up*.21f,hot,AtlasEmber);
                    }
                    void Pool(float x,float y,float z,float w,float d)
                    {
                        CaveWater(P(x-w*.5f,y,z-d*.5f),P(x-w*.5f,y,z+d*.5f),
                            P(x+w*.5f,y,z+d*.5f),P(x+w*.5f,y,z-d*.5f),water,.66f);
                    }
                    void StepStrip(float x,float start,float z,int steps,float ascent,float spacing)
                    {
                        for(int j=0;j<steps;j++)
                            S("floor_tile_small_broken_A",x,start+j*ascent-.22f,z+j*spacing,3.3f,.30f,.89f,Color.Lerp(old,bone,(j%4)*.20f));
                    }

                    switch(i){
                    case 0: // Courtyard: old tree on a broad plinth and geometric masonry.
                        Terrace(0,-.7f,5.7f,9.7f,5.7f,1);
                        Terrace(1.0f,.65f,10.8f,9.5f,5.5f,2);
                        Arch(-.9f,-.66f,5.49f,6.53f,5.7f);
                        Grove(3.18f,-.61f,6.24f,1.23f);
                        StepStrip(-.53f,-.64f,7.23f,6,.22f,.7f);
                        S("wall_cracked",-2.65f,.68f,11.38f,3.03f,2.52f,1.2f,old,-13);
                        Lamp(-3.55f,-.58f,3.52f,.58f);
                        break;
                    case 1: // Mandrake gardens: sunlit planting beds behind a low wall.
                        Terrace(0,-.80f,5.7f,10.6f,6.6f,3);
                        Terrace(.94f,.65f,11.56f,9.5f,4.7f,4);
                        for(int j=-1;j<2;j++){
                            float x=j*2.84f;
                            S("floor_tile_small_broken_A",x,-.71f,5.52f,1.86f,.29f,3.86f,shade,j*2.7f);
                            S("wall_cracked",x,-.67f,3.65f,1.84f,.52f,.53f,old,3*j);
                            for(int k=0;k<4;k++)NatureGrass(this,P(x+(k%2==0?-.44f:.45f),-.44f,4.52f+k*.68f),.73f,leaf,i*29+j*7+k);
                        }
                        Grove(3.3f,.72f,11.75f,.91f);
                        Arch(-.48f,.70f,11.49f,5.38f,4.62f);
                        Lamp(2.63f,-.71f,3.4f,.73f);
                        break;
                    case 2: // Market street: patterned awnings on small civic arches.
                        Terrace(.5f,-.46f,5.3f,11.6f,5.85f,5);
                        Terrace(0,.84f,11.8f,11.2f,5.6f,6);
                        for(int j=-1;j<=1;j++){
                            float x=j*3.47f;
                            S("wall_archedwindow_open",x,-.41f,6.48f,3.25f,3.12f,1.09f,bone);
                            for(int k=-1;k<=1;k+=2)Tube(P(x+k*1.14f,-.31f,4.22f),P(x+k*1.14f,1.74f,4.22f),.053f,.045f,wood,6);
                            var canvas=j==0?new Color(.49f,.31f,.20f):new Color(.63f,.41f,.25f);
                            for(int k=0;k<8;k++){
                                float a=x-1.23f+k*.308f,b=a+.312f;
                                var tint=k%2==0?canvas:canvas*1.25f;
                                Quad(P(a,1.77f,4.22f),P(a,2.02f,5.24f),P(b,2.02f,5.24f),P(b,1.77f,4.22f),tint);
                                Quad(P(a,1.77f,4.22f),P(b,1.77f,4.22f),P(b,1.60f,4.12f),P(a,1.61f,4.12f),tint);
                            }
                        }
                        Arch(.25f,.90f,12.81f,6.15f,5.45f);
                        Lamp(-4.37f,-.39f,4.83f,.62f);
                        break;
                    case 3: // Basilisk enclave: sheltered nest silhouette, no fake enemy or nest trigger.
                        Terrace(.8f,-1.34f,6.17f,9.3f,7.31f,7);
                        Terrace(1.65f,.10f,11.35f,8.52f,5.6f,8);
                        Arch(1.82f,.15f,11.98f,6.01f,5.97f);
                        Grove(-2.41f,-1.25f,5.67f,.92f);
                        for(int j=0;j<12;j++){
                            float a=j*Mathf.PI/6f;
                            Vector3 Reed(float angle,float y,float spread)=>P(.82f+Mathf.Cos(angle)*spread,y,5.94f+Mathf.Sin(angle)*spread*.80f);
                            Tube(Reed(a,-1.27f,1.21f),Reed(a+.72f,-1.09f+(j%3)*.07f,1.13f),.081f,.056f,wood,5);
                        }
                        S("wall_cracked",3.41f,-1.25f,6.3f,2.56f,1.32f,.92f,old,-21);
                        break;
                    case 4: // Well quarter: an ancient decorative cistern, distinct from the real well.
                        Terrace(-.5f,-.86f,5.81f,9.8f,7.23f,9);
                        Terrace(.8f,.55f,11.62f,9.1f,5.65f,10);
                        for(int j=0;j<8;j++){
                            float a=j*Mathf.PI/4f;
                            S("floor_tile_small_broken_A",-.70f+Mathf.Cos(a)*1.57f,-.78f,5.45f+Mathf.Sin(a)*1.4f,
                                1.43f,.55f,.39f,bone,90-a*Mathf.Rad2Deg);
                        }
                        Pool(-.70f,-.41f,5.45f,2.18f,1.97f);
                        StepStrip(2.37f,-.78f,6.77f,6,.23f,.69f);
                        Arch(1.68f,.61f,12.48f,4.8f,4.36f);
                        Grove(-2.71f,.62f,11.80f,.76f);
                        break;
                    case 5: // Temple: rising procession, columns, ivy, and golden light in the niche.
                        Terrace(.55f,-1.04f,6.01f,10.64f,7.77f,11);
                        Terrace(.25f,1.0f,11.91f,10.08f,6.5f,12);
                        StepStrip(-.54f,-.92f,5.23f,9,.24f,.74f);
                        Arch(-.55f,1.09f,12.7f,7.12f,7.16f);
                        foreach(int j in new[]{-1,1}){
                            S("pillar",j*3.8f,1.08f,12.11f,1.24f,5.01f,1.28f,old);
                            Lamp(j*2.41f,1.08f,9.72f,.91f);
                        }
                        Grove(3.93f,-.96f,6.32f,.59f);
                        break;
                    case 7: // Descent vista: flank the real stairs with a stepped overlook toward the stronghold.
                        Terrace(-.27f,-1.23f,5.37f,9.76f,7.34f,13);
                        Terrace(.66f,-3.02f,11.9f,10.35f,7.2f,14);
                        Arch(-.7f,-1.14f,4.69f,5.89f,5.44f);
                        StepStrip(.44f,-1.13f,6.10f,8,-.25f,.73f);
                        Arch(.82f,-2.94f,13.07f,7.16f,7.03f,false);
                        S("pillar",4.54f,-2.9f,13.6f,1.35f,8.76f,1.5f,old,9);
                        Lamp(-2.97f,-1.15f,4.07f,.88f);
                        Lamp(2.2f,-1.15f,5.66f,.73f);
                        break;
                    }
                }
            }
        }
    }
}
