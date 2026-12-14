using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Eight distinct side vistas. Every new piece is renderer-only and
            // outside the playable footprint, including the adjoining corridors.
            internal void DressPolishedRuins()
            {
                if (Rooms.Length != 8 || _atlas == null) return;
                Vector3[] looks = {Vector3.back, Vector3.left, Vector3.back, Vector3.right,
                    Vector3.forward, Vector3.forward, Vector3.right, Vector3.right};
                var olive = new Color(.30f,.39f,.17f);
                var leaf = new Color(.48f,.53f,.22f);
                var shadow = new Color(.31f,.30f,.21f);
                var honey = new Color(.77f,.64f,.39f);
                var worn = new Color(.56f,.54f,.34f);

                // Founded viaduct on the shared colonnade sightline.
                var bed=new Color(.30f,.34f,.23f);
                for(int j=0;j<3;j++){
                    float x=42.8f+j*7.5f;
                    CaveScan(new Vector3(x,-8.25f,55.8f),new Vector3(12.1f,5.4f,11.45f),j*27,bed);
                    GrottoModel("wall_archedwindow_open",new Vector3(x,-5.85f,56.15f),new Vector3(7.86f,10.75f,1.95f),0,j==1?honey:worn,AtlasStone);
                    GrottoModel("floor_tile_small_broken_A",new Vector3(x,4.89f,56.15f),new Vector3(7.75f,.39f,2.24f),0,worn,AtlasStone);
                    if(j<2) GrottoModel("pillar",new Vector3(x+3.75f,-6f,55.45f),new Vector3(1.47f,10.6f,2.35f),0,worn,AtlasStone);
                    if(j!=1) NatureIvy(this,new Vector3(x+(j==0?-2.8f:2.55f),4.8f,54.98f),4.25f,olive,leaf,480+j);
                }
                CaveScan(new Vector3(55.8f,-5.7f,44.8f),new Vector3(11.9f,9.3f,14.4f),73,bed);
                CaveScan(new Vector3(49.4f,-7f,72f),new Vector3(27.1f,12.25f,15.4f),28,bed);
                CaveScan(new Vector3(61.5f,-3.9f,76.4f),new Vector3(18.9f,19.1f,13.7f),-31,bed);
                CaveScan(new Vector3(61.75f,10.45f,76.5f),new Vector3(14.2f,4.10f,9.1f),-17,bed);
                GrottoModel("wall_archedwindow_open",new Vector3(61.75f,12.2f,76.5f),new Vector3(6.7f,6.9f,2.15f),-13,worn,AtlasStone);
                GrottoModel("wall_cracked",new Vector3(67f,12.2f,77.2f),new Vector3(4.1f,5.25f,1.9f),-27,worn,AtlasStone);
                Model("tree",new Vector3(56.7f,11.9f,76.4f),new Vector3(4.6f,6.3f,5.25f),-28,olive);

                for (int i=0; i<Rooms.Length; i++)
                {
                    if(i==6)continue; // The authored reference-colonnade view replaces this bay.
                    var r=Rooms[i]; var f=looks[i]; var side=Vector3.Cross(Vector3.up,f);
                    float extent=Mathf.Abs(f.x)>.5f?r.extents.x:r.extents.z;
                    var edge=r.center+f*extent;
                    float yaw=Mathf.Atan2(f.x,f.z)*Mathf.Rad2Deg;
                    Vector3 At(float x,float y,float depth)=>edge+side*x+Vector3.up*y+f*depth;
                    Vector3 Scaled(float w,float h,float depth)=>Mathf.Abs(f.x)>.5f
                        ?new Vector3(depth,h,w):new Vector3(w,h,depth);
                    void Stone(string id,float x,float y,float z,float w,float h,float d,Color tint,float angle=0)
                        => GrottoModel(id,At(x,y,z),new Vector3(w,h,d),yaw+angle,tint,AtlasStone);
                    void Shelf(float x,float top,float z,float w,float depth,int seed)
                    {
                        // Thick rock foundations sit beneath the decorative slabs, no floating silhouettes.
                        Rock(At(x,top-4.0f,z),Scaled(w+1.35f,8.35f,depth+1.25f),shadow,seed);
                        for (int j=-2;j<=2;j++)
                            Stone("floor_tile_small_broken_A",x+j*w*.17f,top-.10f,z,
                                w*.23f,.27f,depth*.79f,Color.Lerp(worn,honey,.20f+.15f*(j+2)),j*4);
                    }
                    void Terrace(float x,float y,float z,float height,float width)
                    {
                        Stone("wall_archedwindow_open",x,y,z,width,height,1.08f,honey);
                        foreach(int wing in new[]{-1,1})
                            Stone("pillar",x+wing*width*.47f,y,z-.19f,width*.115f,height*.90f,
                                .81f,worn,-wing*5);
                        NatureIvy(this,At(x-width*.43f,y+height*.83f,z-.64f),height*.62f,
                            olive,leaf,i*17+2);
                    }

                    float turn=i%2==0?1:-1;
                    float h=3.0f+(i%3)*.65f;
                    Shelf(0,-1.7f,6.6f,7.3f,3.8f,642+i*7);
                    Shelf(turn*1.6f,-.5f,12.3f,8.6f,4.9f,655+i*13);
                    Terrace(turn*.7f,-1.53f,6.6f,h,5.25f);
                    Stone("wall_cracked",-turn*2.7f,-.34f,12.5f,2.25f,h*.70f,1.05f,worn,-turn*17);
                    if (i==1 || i==4 || i==6)
                    {
                        // Garden/well/colonnade vistas: plants grow on the far shelf only.
                        NatureTree(this,At(turn*3.45f,-.37f,12.0f),i==6?6.6f:5.25f,shadow,olive,leaf,173+i);

                        for(int j=0;j<5;j++) NatureGrass(this,At(-2.45f+j*1.1f,-.28f,11.38f),
                            .55f+(j%3)*.14f,leaf,i*41+j);
                    }
                    else if (i==3 || i==5)
                    {
                        // Broken temple frontage; masonry silhouettes from two elevations.
                        Terrace(turn*1.7f,-.34f,12.3f,5.2f,5.7f);
                        Stone("pillar",turn*4.05f,-.31f,12.4f,1.1f,2.34f,1.12f,worn,17);
                    }
                    else
                    {
                        Stone("pillar",turn*1.9f,-.34f,12.35f,1.06f,4.1f,1.06f,honey,12);
                        Stone("wall_doorway_sides",-turn*.75f,-.34f,13.4f,4.6f,4.6f,1.24f,worn);
                    }
                }
            }
        }
    }
}
