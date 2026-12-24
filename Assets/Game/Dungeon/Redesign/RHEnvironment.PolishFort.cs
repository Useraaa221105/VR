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

                // Prepared panorama is mounted before this final lighting adjustment.
                // The old appended panorama received these final values only in Flush.
                // Rebind the existing persistent renderers; no mesh/material generation.
                var prepared=_host.Find("Prepared fortress panorama");
                if(prepared!=null&&prepared.TryGetComponent<PreparedFortressPanorama>(out _))
                    foreach(var renderer in prepared.GetComponentsInChildren<MeshRenderer>(false))
                    {BindAtlas(renderer);BindReferenceGrotto(renderer);}

                if (_panorama == null) FortressTerraces();
            }

            void FortressTerraces()
            {
                // Continuous roof ribs now land on FortressReference capitals in FortVault.
                // Long view through either side of the stronghold. Two
                // offset terrace lines read as construction on bedrock, not
                // duplicate silhouettes suspended in the sky.
                var rockBlue=new Color(.27f,.37f,.47f);
                var slate=new Color(.47f,.54f,.64f);
                var ashBlue=new Color(.42f,.51f,.62f);
                var warm=new Color(1.0f,.59f,.22f);
                float y=17.4f, zBase=Max.z+57f;
                void LitSlit(Vector3 at,float width,float height)
                {
                    CaveWater(at+new Vector3(-width*.5f,0,0),at+new Vector3(width*.5f,0,0),
                        at+new Vector3(width*.31f,height,0),at+new Vector3(-width*.31f,height,0),warm,AtlasEmber);
                }
                foreach(int side in new[]{-1,1}){
                    float bankX=C.x+side*(side<0?31.8f:36f);
                    float bankZ=zBase+(side<0?-2f:6.4f);
                    var foot=new Vector3(bankX,-3f,bankZ+5f);
                    CaveScan(foot-Vector3.up*10,new Vector3(19.2f,32.8f,16.3f),side*78,rockBlue);
                    CaveScan(foot+new Vector3(side*6f,10f,6f),
                        new Vector3(16f,34f,17f),side*32,rockBlue*.86f);
                    CaptureFortPiece("Скала под галереей", foot);
                    for(int bay=0;bay<5;bay++){
                        float x=bankX+side*(bay-2)*4.3f;
                        // Wall has a short depth from front lip to the
                        // bedrock support; it doesn't extend into the arena.
                        float z=bankZ+side*(bay-2)*.34f;
                        Vector3 deck=new Vector3(x,y-.05f,z);
                        GrottoModel("wall_archedwindow_open",deck-Vector3.up*6.4f,
                            new Vector3(4.4f,6.6f,2.1f),side*-5,slate,AtlasStone);
                        GrottoModel("floor_tile_small_broken_A",deck,
                            new Vector3(4.4f,.42f,2.65f),side*-5,ashBlue,AtlasStone);
                        var pier=deck+new Vector3(side*2.08f,-14.5f,.14f);
                        GrottoModel("pillar",pier,new Vector3(.95f,9.5f,2.15f),side*-5,
                            ashBlue*.87f,AtlasStone);
                        if(bay==0||bay==2||bay==4){
                            var lantern=deck+new Vector3(side*.92f,.40f,-1.47f);
                            GrottoModel("pillar",lantern-Vector3.up*.40f,new Vector3(.34f,.65f,.38f),0,slate,AtlasStone);
                            LitSlit(lantern+new Vector3(0,.255f,-.21f),.30f,.44f);
                        }
                    }
                    CaptureFortPiece("Верхний ярус галереи", new Vector3(bankX,y,bankZ));
                    // Window wall and a pilastered corner climb behind the
                    // outer bridgehead. A second shelf obscures its footing.
                    var outwork=new Vector3(bankX+side*7.9f,y-.25f,bankZ+5.25f);
                    GrottoModel("wall_archedwindow_open",outwork,new Vector3(6.6f,8.5f,3.8f),0,ashBlue,AtlasStone);
                    GrottoModel("pillar",outwork+new Vector3(side*2.75f,-.9f,.55f),
                        new Vector3(1.5f,10.6f,1.9f),0,slate,AtlasStone);
                    GrottoModel("floor_tile_small_broken_A",outwork+new Vector3(0,8.15f,.12f),
                        new Vector3(7.5f,.63f,4.35f),0,ashBlue,AtlasStone);
                    // Stagger the lights up the keep, visible through the
                    // arched gap but not physically shining into the route.
                    LitSlit(outwork+new Vector3(0,5.15f,-2.14f),.46f,1.65f);
                    LitSlit(outwork+new Vector3(-side*1.16f,6.7f,-2.14f),.29f,.83f);
                    CaptureFortPiece("Дальняя надстройка", outwork);
                }
            }
        }
    }
}
