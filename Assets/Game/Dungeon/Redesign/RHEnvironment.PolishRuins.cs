using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // One shared colonnade sightline. Every piece is renderer-only and
            // outside the playable footprint, including the adjoining corridors.
            internal void DressRuinsViaduct()
            {
                if (Rooms.Length != 8 || _atlas == null) return;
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
                    // Keep the first hanging ivy on the viaduct lip, clear of the stair doorway.
                    if(j!=1) NatureIvy(this,new Vector3(x+(j==0?-.45f:2.55f),4.8f,54.98f),4.25f,olive,leaf,480+j);
                }
                CaveScan(new Vector3(55.8f,-5.7f,44.8f),new Vector3(11.9f,9.3f,14.4f),73,bed);
                CaveScan(new Vector3(49.4f,-7f,72f),new Vector3(27.1f,12.25f,15.4f),28,bed);
                CaveScan(new Vector3(61.5f,-3.9f,76.4f),new Vector3(18.9f,19.1f,13.7f),-31,bed);
                CaveScan(new Vector3(61.75f,10.45f,76.5f),new Vector3(14.2f,4.10f,9.1f),-17,bed);
                GrottoModel("wall_archedwindow_open",new Vector3(61.75f,12.2f,76.5f),new Vector3(6.7f,6.9f,2.15f),-13,worn,AtlasStone);
                GrottoModel("wall_cracked",new Vector3(67f,12.2f,77.2f),new Vector3(4.1f,5.25f,1.9f),-27,worn,AtlasStone);
                Model("tree",new Vector3(56.7f,11.9f,76.4f),new Vector3(4.6f,6.3f,5.25f),-28,olive);
            }
        }
    }
}
