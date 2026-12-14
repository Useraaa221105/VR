using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            const float RuinGarden=.866f;

            internal void RuinBlossom(Vector3 baseAt,float scale,float yaw)
            {
                var leaf=new Color(.47f,.61f,.095f);
                var petals=yaw%37<14?new Color(.55f,.66f,1f):new Color(1f,.89f,.63f);
                GrottoModel("plant_bushDetailed",baseAt,new Vector3(.88f,.38f,.54f)*scale,yaw,leaf,RuinGarden);
                GrottoModel("flower_yellowB",baseAt+new Vector3(-.09f,0,.012f)*scale,
                    new Vector3(.54f,.63f,.51f)*scale,yaw+41,petals,RuinGarden);
            }

            // Six columns already support the gallery in the design and have
            // individual collision boxes. Spring the arches from actual capitals;
            // don't spawn any new posts or alter the passage under the arcade.
            void RestoreRuinGallery()
            {
                var room=Rooms[4].center;
                var caps=new System.Collections.Generic.List<Vector3>();
                var limestone=new Color(.73f,.64f,.44f);
                foreach(var f in _world.GetComponentsInChildren<MeshFilter>(true)){
                    if(f.name!="WeatheredStoneColumn" || f.sharedMesh==null) continue;
                    var xf=_world.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    var b=f.sharedMesh.bounds;
                    var p=xf.MultiplyPoint3x4(b.center+Vector3.up*b.extents.y);
                    if(Mathf.Abs(p.x-room.x)>4.5f || Mathf.Abs(p.z-room.z)>4.1f || p.y<2.94f) continue;
                    caps.Add(p);
                    GrottoModel("floor_tile_small_broken_A",p-Vector3.up*.105f,
                        new Vector3(1.16f,.30f,1.13f),0,limestone,AtlasStone);
                    NatureIvy(this,p+new Vector3(.49f,.10f,-.18f),1.04f,
                        new Color(.21f,.30f,.055f),new Color(.52f,.57f,.16f),91+caps.Count);
                }
                foreach(var a in caps)foreach(var b in caps){
                    if(Mathf.Abs(a.x-b.x)>.12f || b.z-a.z<3.3f || b.z-a.z>3.7f)continue;
                    Vector3 Rim(int n,float outer,float side){
                        float rad=n*Mathf.PI/16f;
                        return (a+b)*.5f+new Vector3(side,.06f+(1.62f+outer)*Mathf.Sin(rad),
                            -((b.z-a.z)*.5f-.16f+outer)*Mathf.Cos(rad));
                    }
                    for(int k=0;k<16;k++){
                        Color pigment=limestone*(k%4==0?.80f:k%3==0?1.08f:.94f);
                        const float w=.33f;
                        CaveWater(Rim(k,0,-w),Rim(k,0,w),Rim(k+1,0,w),Rim(k+1,0,-w),pigment*.77f,AtlasStone);
                        CaveWater(Rim(k,w,w),Rim(k,w,-w),Rim(k+1,w,-w),Rim(k+1,w,w),pigment,AtlasStone);
                        foreach(int j in new[]{-1,1})
                            CaveWater(Rim(k,0,w*j),Rim(k+1,0,w*j),Rim(k+1,w,w*j),Rim(k,w,w*j),pigment,AtlasStone);
                    }
                }
            }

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
                RestoreRuinGallery();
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
                        GrottoModel("tree_detailed",P(x,y-.11f,z),new Vector3(3.78f,4.12f,3.86f)*scale,
                            yaw+23,new Color(.32f,.45f,.119f),RuinGarden);
                        // Layer a lower spreading crown and pendant foliage into the
                        // tall imported tree rather than silhouette its boxy canopy.
                        GrottoModel("plant_bushDetailed",P(x,y+1.25f*scale,z-.38f*scale),
                            new Vector3(3.85f,2.05f,3.47f)*scale,yaw+53,leaf*.63f,RuinGarden);
                        NatureIvy(this,P(x-.54f*scale,y+2.53f*scale,z-1.35f*scale),1.67f*scale,vine,leaf,i+72);
                        RuinBlossom(P(x-.48f,y,z-.61f),scale,yaw+43f);
                    }
                    // A second tier of aqueducts beyond the rooms, no false walkable
                    // destination in the foreground. Keep the gap to the fort visible.
                    void Aqueduct(float x,float z,int count,float bay,float rise,float baseY)
                    {
                        // The aqueduct runs at right angles to a cardinal axis.
                        // Its widest rotated tree projects 2.90 m from that axis.
                        // Keep even the canopy past the whole playable envelope,
                        // not merely outside the room the player is looking from.
                        var bound=f.x<0 || f.z<0 ? Min : Max;
                        z=Mathf.Max(z,Vector3.Dot(bound-edge,f)+3.55f);
                        for(int j=0;j<count;j++){
                            float at=x+(j-(count-1)*.5f)*bay;
                            // Let light through a broken outer bay rather than
                            // repeating an unbroken rectangular skyline in every view.
                            if(j==0 || (j==count-1 && i%2==0)){
                                S("wall_cracked",at,baseY,z,bay+.09f,rise*(j==0?.68f:.81f),1.92f,old*.72f);
                                continue;
                            }
                            S("wall_archedwindow_open",at,baseY,z,bay+.08f,rise,1.96f,old*.77f);
                            S("floor_tile_small_broken_A",at,baseY+rise-.12f,z,bay+.09f,.46f,2.54f,bone*.88f);
                            if((j+i)%3==1)NatureIvy(this,P(at-bay*.31f,baseY+rise,z-1.17f),2.52f,vine,leaf,53+j);
                            if((j+i)%3!=0)
                                GrottoModel("plant_bushDetailed",P(at-.72f,baseY+rise+.09f,z-.23f),
                                    new Vector3(5.02f,1.08f+(j%3)*.26f,1.72f),yaw,leaf*.70f,RuinGarden);
                        }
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
                        Aqueduct(-1.5f,20.1f,5,6.6f,15.6f,-6f);
                        RuinBlossom(P(-3.53f,-.65f,3.59f),1.34f,yaw+6);
                        break;
                    case 1: // Mandrake gardens: sunlit planting beds behind a low wall.
                        Terrace(0,-.18f,5.7f,10.6f,6.6f,3);
                        Terrace(.94f,.65f,11.56f,9.5f,4.7f,4);
                        for(int j=-1;j<2;j++){
                            float x=j*2.84f;
                            S("floor_tile_small_broken_A",x,-.10f,5.52f,1.86f,.29f,3.86f,shade,j*2.7f);
                            S("wall_cracked",x,-.13f,3.65f,1.84f,.52f,.53f,old,3*j);
                            for(int k=0;k<3;k++)RuinBlossom(P(x+(k%2==0?-.25f:.26f),.13f,4.42f+k*.99f),
                                1.31f+k*.07f,yaw+7*j+12*k);
                        }
                        Grove(3.3f,.72f,11.75f,.91f);
                        Arch(-.48f,.70f,11.49f,5.38f,4.62f);
                        Aqueduct(1.1f,22.6f,5,7.6f,17.1f,-6f);
                        Grove(-3.81f,-.13f,6.78f,.90f);
                        break;
                    case 2: // Market street: patterned awnings on small civic arches.
                        Terrace(.5f,-.46f,5.3f,11.6f,5.85f,5);
                        Terrace(0,.84f,11.8f,11.2f,5.6f,6);
                        for(int j=-1;j<=1;j++){
                            float x=j*3.47f;
                            S("wall_archedwindow_open",x,-.41f,6.48f,3.25f,3.12f,1.09f,bone);
                            var canvas=j==0?new Color(.67f,.25f,.10f):new Color(.74f,.42f,.13f);
                            GrottoModel("stall-red",P(x,-.43f,4.29f),new Vector3(3.13f,3.12f,2.44f),
                                yaw+180,canvas,RuinGarden);
                        }
                        S("wall_cracked",3.93f,.82f,12.21f,4.23f,3.86f,1.58f,old,-14);
                        Grove(-3.36f,.91f,11.00f,1.03f);
                        Aqueduct(.83f,22.4f,4,7.11f,16.74f,-6f);
                        RuinBlossom(P(-4.68f,-.42f,3.19f),1.05f,yaw+32);
                        break;
                    case 3: // Basilisk enclave: sheltered nest silhouette, no fake enemy or nest trigger.
                        Terrace(.8f,.045f,6.17f,9.3f,7.31f,7);
                        Terrace(1.65f,.10f,11.35f,8.52f,5.6f,8);
                        S("wall_cracked",2.84f,.12f,12.14f,6.17f,3.13f,1.87f,old,5);
                        RuinBlossom(P(1.14f,.11f,4.06f),1.24f,yaw+16);
                        Grove(-2.41f,.10f,5.67f,.92f);
                        Aqueduct(.41f,20.78f,5,6.54f,15.9f,-6f);
                        for(int j=0;j<12;j++){
                            float a=j*Mathf.PI/6f;
                            Vector3 Reed(float angle,float y,float spread)=>P(.82f+Mathf.Cos(angle)*spread,y,5.94f+Mathf.Sin(angle)*spread*.80f);
                            Tube(Reed(a,.105f,1.57f),Reed(a+.72f,.44f+(j%3)*.075f,1.45f),.114f,.093f,wood,6);
                            Tube(Reed(a,.35f,1.51f),Reed(a+.63f,.56f,1.47f),.102f,.081f,wood*1.34f,6);
                        }
                        S("wall_cracked",3.88f,.07f,6.3f,2.28f,1.42f,.92f,old,-21);
                        RuinBlossom(P(2.76f,.09f,4.81f),1.17f,yaw);
                        break;
                    case 4: // Well quarter: an ancient decorative cistern, distinct from the real well.
                        Terrace(-.5f,-.86f,5.81f,9.8f,7.23f,9);
                        Terrace(.8f,.55f,11.62f,9.1f,5.65f,10);
                        GrottoModel("fountain-round-detail",P(-.7f,-.82f,5.45f),new Vector3(3.86f,3.26f,3.86f),
                            yaw,bone,AtlasStone);
                        Aqueduct(-2.12f,24.12f,4,7.14f,16.8f,-6.17f);
                        StepStrip(2.37f,-.78f,6.77f,6,.23f,.69f);
                        S("wall_cracked",3.43f,.57f,12.38f,3.04f,2.36f,.83f,old,-20);
                        Grove(-2.71f,.62f,11.80f,.76f);
                        break;
                    case 5: // Temple: rising procession, columns, ivy, and golden light in the niche.
                        Terrace(.55f,-1.04f,6.01f,10.64f,7.77f,11);
                        Terrace(.25f,1.0f,11.91f,10.08f,6.5f,12);
                        StepStrip(-.54f,-.92f,5.23f,9,.24f,.74f);
                        Arch(-.55f,1.09f,12.7f,7.12f,7.16f);
                        foreach(int j in new[]{-1,1}){
                            S("pillar",j*3.8f,1.08f,12.11f,1.24f,5.01f,1.28f,old);
                            S("wall_cracked",j*5.27f,1.01f,12.82f,3.4f,4.46f,1.03f,old,j*7);
                            RuinBlossom(P(j*2.41f,1.03f,9.72f),1.56f,yaw+j*19);
                        }
                        S("floor_tile_small_broken_A",-.04f,5.89f,12.11f,9.28f,.66f,1.72f,bone);
                        Grove(3.93f,-.96f,6.32f,.83f);
                        Grove(-3.74f,-.96f,6.54f,1.17f);
                        break;
                    case 7: // Descent vista: flank the real stairs with a stepped overlook toward the stronghold.
                        Terrace(-.27f,-1.23f,5.37f,9.76f,7.34f,13);
                        Terrace(.66f,-3.02f,11.9f,10.35f,7.2f,14);
                        Arch(-.7f,-1.14f,4.69f,5.89f,5.44f);
                        StepStrip(.44f,-1.13f,6.10f,8,-.25f,.73f);
                        Arch(.82f,-2.94f,13.07f,7.16f,7.03f,false);
                        S("wall_cracked",4.47f,-2.92f,13.61f,3.35f,5.08f,1.61f,old,8);
                        RuinBlossom(P(-3.04f,-1.19f,4.17f),1.36f,yaw+29);
                        Grove(3.54f,-1.19f,6.12f,.97f);
                        break;
                    }
                }
            }
        }
    }
}
