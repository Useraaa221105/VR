using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Call after AtlasDistrict(3), before Flush. Materials and trims
            // are batched into the same scenery cells; no new roots or colliders.
            internal void PolishFortress()
            {
                if(_atlas==null || Rooms.Length<4)return;
                Bounds hall=Rooms[0];
                foreach(var room in Rooms)
                    if((room.center-_atlasHall).sqrMagnitude<(hall.center-_atlasHall).sqrMagnitude)
                        hall=room;

                // Enhance the blue rake on the raised distant galleries, but
                // keep local amber sources apart rather than tinting the floor.
                if((hall.center-_atlasHall).sqrMagnitude<1.25f)
                    _atlas.SetVector("_AtlasA",_world.TransformPoint(hall.center+new Vector3(3.2f,2.4f,2.56f)));
                _atlas.SetVector("_AtlasB",_world.TransformPoint(new Vector3(C.x-2.8f,9.3f,Max.z+19.5f)));

                if((hall.center-_atlasHall).sqrMagnitude<1.25f){
                    float x=hall.extents.x-.31f,z=hall.extents.z*.69f;
                    var steel=new Color(.49f,.62f,.76f);
                    var ash=new Color(.36f,.42f,.60f);
                    for(int i=-1;i<=1;i+=2)
                    for(int j=-1;j<=1;j+=2){
                        // Pilasters are on the side walls and away from every
                        // centred doorway. Base stays below the paving.
                        var at=hall.center+new Vector3(i*x,-.012f,j*z);
                        GrottoModel("pillar",at,new Vector3(.38f,4.76f,.48f),0,steel,AtlasStone);
                        GrottoModel("floor_tile_small_broken_A",at,new Vector3(.67f,.18f,.61f),90,ash,AtlasStone);
                    }
                    // Raised ribs above VR head clearance follow the original
                    // barrel's profile; separate stones catch the blue rake.
                    float wide=hall.extents.x-.24f;
                    for(int k=-1;k<=1;k+=2)
                    for(int j=0;j<13;j++){
                        float a=(j+.50f)*Mathf.PI/13f;
                        var at=hall.center+new Vector3(-Mathf.Cos(a)*wide,4.59f+Mathf.Sin(a)*1.76f,k*z);
                        GrottoModel("floor_tile_small_broken_A",at,new Vector3(wide*.25f+.04f,.25f,.37f),0,
                            Color.Lerp(ash,steel,.39f+.19f*Mathf.Sin(j*2.7f)),AtlasStone,90f-a*Mathf.Rad2Deg);
                    }
                }

                // Recesses high over the outside parapet: visible as a second
                // plane rather than another wall at the playable room edge.
                var deep=new Color(.37f,.50f,.68f);
                for(int s=-1;s<=1;s+=2){
                    for(int j=0;j<3;j++){
                        float z=Max.z+21.4f+j*3.4f;
                        float x=C.x+s*(13.1f+j*4.4f);
                        var foot=new Vector3(x,3.8f-j*.66f,z);
                        GrottoModel("wall_archedwindow_open",foot,new Vector3(4.3f,5.1f,1.56f),s*-18,deep,AtlasStone);
                        GrottoModel("wall_cracked",foot-Vector3.up*4.55f,new Vector3(4.54f,4.67f,2.45f),s*-18,
                            deep*.79f,AtlasStone);
                    }
                }
            }
        }
    }
}
