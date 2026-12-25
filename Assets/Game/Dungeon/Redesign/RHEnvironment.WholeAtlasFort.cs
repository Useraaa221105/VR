using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // The existing CC0 stone set, masonry textures and ember mesh all
            // go through the floor's normal batcher. No new lights, collision
            // geometry, scripts, random draws or interactive objects.
            const float FortBrocade = .907f; // .912 belongs to the distant sky, not fabrics.
            static readonly Color FortOchre = new Color(.69f,.41f,.13f);
            static readonly Color FortAsh = new Color(.59f,.66f,.78f);
            static readonly Color FortInk = new Color(.075f,.102f,.155f);

            internal void DressWholeAtlasFortress()
            {
                if (_atlas==null || Rooms.Length<4) return;
                var view=_host.GetComponent<RedesignView>();
                if(view==null)throw new System.InvalidOperationException("Missing fortress render view");
                ResolveFortressRooms();
                int authored = 0, objects = 0;
                for (int i = 0; i < Rooms.Length; i++)
                {
                    var room = Rooms[i];
                    int type = _fortTypes[i], openings = _fortOpenings[i];
                    var module = _fortSources[i];
                    if (module != null)
                    {
                        // Pre-baked equivalent visibility groups; no vertices copied or generated at runtime.
                        if(TryMountPreparedFortressRoom(view,module,room,openings))
                        {
                            authored++;
                            _authoredVaultCount++;
                            continue;
                        }
#if UNITY_EDITOR
                        // Explicit editor capture can rebuild from the eight original editable
                        // rooms after redundant per-mask derivative assets are retired.
                        // Normal gameplay mounts PreparedFixedFortress and never takes this path.
                        if(PreparedFixedFortress.EditorCaptureRequested || UnityEditor.SessionState.GetBool("Podz.UseLegacyFortressRoomAppend",false))
                        {
                            int slot=i;
                            objects+=AppendPrefabMeshes(module.transform,module.Preview,room.center,
                                part=>module.Includes(part,openings,slot)&&!module.IsLegacyFoundation(part));
                            authored++;
                            _authoredVaultCount++;
                            continue;
                        }
#endif
                        throw new System.InvalidOperationException("Missing/stale prepared fortress visual room "+module.Key);
                    }
#if UNITY_EDITOR
                    if(UnityEditor.SessionState.GetBool("Podz.SkipAuthoredFortressRooms",false))
                    {
                        if(type<0)continue;
                        bool greatHall=type==3&&(room.center-_atlasHall).sqrMagnitude<1.25f;
                        FortVault(room,greatHall);
                        int showcase=FortressRoomVisual.Showcase(openings);
                        for(int wall=0;wall<4;wall++)
                            FortBay(room,type,wall,(openings&(1<<wall))!=0,showcase==wall);
                        if(type==0||type==4)
                            FortInlay(room.center+Vector3.forward*(type==0?.70f:-.70f),type==0?1.35f:.96f);
                        continue;
                    }
#endif
                    throw new System.InvalidOperationException($"No editable fortress visual source for room {i}, type {type}, mask {openings}");
                }
                Debug.Log($"[Fortress authored rooms] rooms={authored}; fallback={Rooms.Length - authored}; objects={objects}");
            }

            void FortInlay(Vector3 center,float radius)
            {
                Vector3 Point(float a,float r)=>center+new Vector3(Mathf.Cos(a)*r*radius,.018f,Mathf.Sin(a)*r*radius);
                for(int i=0;i<24;i++){
                    float a=i*Mathf.PI/12f, b=a+Mathf.PI/12f;
                    CaveWater(Point(a,1),Point(b,1),Point(b,.966f),Point(a,.966f),FortOchre,FortBrocade);
                    CaveWater(Point(a,.31f),Point(b,.31f),Point(b,.27f),Point(a,.27f),FortOchre*.85f,FortBrocade);
                    if((i&1)!=0)continue;
                    CaveWater(Point(a,.33f),Point(a-.19f,.47f),Point(a,i%4==0?.93f:.68f),
                        Point(a+.19f,.47f),FortOchre*.96f,FortBrocade);
                }
            }

            void FortVault(Bounds room,bool greatHall)
            {
                if (TryAppendFortressVault(room,greatHall)) return;
                float w=room.extents.x, d=room.extents.z;
                float width=greatHall ? w-.20f : w-.27f;
                float spring=greatHall ? 4.76f : 4.64f;
                float rise=greatHall ? 1.76f : (room.size.x+.6f)*.18f;
                Vector3 Arc(float a,float z,float inset=0)=>room.center+
                    new Vector3(-(width-inset)*Mathf.Cos(a),spring+(rise-inset)*Mathf.Sin(a),z);
                // End drums close the gap behind the ribs. Retain the existing
                // Atlas knight-hall barrel; only the other rooms need a ceiling.
                int segments=greatHall ? 22 : 20;
                for(int i=0;i<segments;i++)
                {
                    float a=i*Mathf.PI/segments,b=(i+1)*Mathf.PI/segments;
                    if (_bakingFortressVault) BeginProp();
                    var tone=FortAsh*(.73f+.09f*Mathf.Cos(i*2.5f));
                    if(!greatHall)
                        CaveWater(Arc(a,-d),Arc(a,d),Arc(b,d),Arc(b,-d),tone,AtlasStone);
                    for(int k=-1;k<=1;k+=2)
                    {
                        float end=k*(d-.21f), z0=k*(d-1.16f);
                        var p=Arc(a,end); var q=Arc(b,end);
                        CaveWater(p,q,new Vector3(q.x,room.center.y+spring-.04f,q.z),
                            new Vector3(p.x,room.center.y+spring-.04f,p.z),tone,AtlasStone);
                        // A continuous rib follows the curve into the existing
                        // fluted capital, with a projecting keystone at the apex.
                        float t=Mathf.Abs(i+.5f-segments*.5f)<1 ? .245f : .16f;
                        var rib=FortAsh*(i%3==0 ? 1.04f : .92f);
                        CaveWater(Arc(a,z0-.19f,t),Arc(a,z0+.19f,t),Arc(b,z0+.19f,t),Arc(b,z0-.19f,t),rib,AtlasStone);
                        for(int s=-1;s<=1;s+=2){
                            float z=z0+.19f*s;
                            CaveWater(Arc(a,z),Arc(b,z),Arc(b,z,t),Arc(a,z,t),rib*.78f,AtlasStone);
                        }
                    }
                    if (_bakingFortressVault) EndProp($"Vault arch segment {i+1:00}",Arc((a+b)*.5f,0));
                }
            }

            void FortBay(Bounds room,int type,int face,bool passage,bool featured,FortScope scope = FortScope.Whole)
            {
                bool end=(face&1)==0, gilt=type==4 || type==7;
                Vector3 outwards=face==0 ? Vector3.forward : face==1 ? Vector3.right :
                                  face==2 ? Vector3.back : Vector3.left;
                Vector3 across=Vector3.Cross(Vector3.up,outwards);
                float half=end ? room.extents.x : room.extents.z;
                float offset=end ? room.extents.z : room.extents.x;
                var origin=room.center+outwards*offset;
                Vector3 P(float x,float y,float depth)=>origin+across*x+Vector3.up*y-outwards*depth;
                void Facet(float x0,float y0,float x1,float y1,float depth,Color col,float role=AtlasStone)
                    =>CaveWater(P(x0,y0,depth),P(x0,y1,depth),P(x1,y1,depth),P(x1,y0,depth),col,role);
                void Band(float x0,float x1,float y0,float y1,float depth,Color col)
                {
                    Facet(x0,y0,x1,y1,depth,col);
                    CaveWater(P(x0,y0,-.05f),P(x1,y0,-.05f),P(x1,y0,depth),P(x0,y0,depth),col*.55f,AtlasStone);
                    CaveWater(P(x0,y1,depth),P(x1,y1,depth),P(x1,y1,-.05f),P(x0,y1,-.05f),col*1.1f,AtlasStone);
                }
                var stone=Color.Lerp(FortAsh,new Color(.82f,.62f,.40f),gilt?.28f:.045f);
                var trim=Color.Lerp(FortAsh,FortOchre,gilt?.80f:.18f);
                var ruby=new Color(.275f,.031f,.043f);
                const float span=1.44f, baseLine=2.78f, arcHeight=1.21f, shoulder=1.73f;
                Vector3 Arch(float a,float bump,float depth)
                    =>P((span+bump)*Mathf.Cos(a),baseLine+(arcHeight+bump)*Mathf.Sin(a),depth);
                if(scope != FortScope.Outlet)
                {
                // Continuous spandrels and recesses over the low collision rail.
                // Passage clearance = 2.88 m x 2.78 m before the arch starts.
                // Never place dressing in the centre of the 2.40 m doorway.
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float near=sign*span, far=sign*(half+.10f);
                    // Local pools of firelight are baked into the tessellated
                    // masonry colour, not added as per-pixel point lights.
                    float lit=sign*(2.06f+.21f*(half-4f));
                    Color Shade(float x,float y){
                        float falloff=(x-lit)*(x-lit)*1.6f+(y-1.93f)*(y-1.93f)*1.05f;
                        float energy=(end ? .95f : .30f)/(1+falloff);
                        var result=stone*Mathf.Lerp(.58f,.89f,Mathf.Clamp01(y*.53f))+
                                   new Color(.77f,.24f,.033f)*energy;
                        result.a=AtlasStone; return result;
                    }
                    for(int col=0;col<3;col++)for(int row=0;row<3;row++){
                        float x0=col==0?near:col==1?lit:sign*(half-.6f);
                        float x1=col==0?lit:col==1?sign*(half-.6f):far;
                        float y0=row==0?-.10f:row==1?1.94f:3.45f;
                        float y1=row==0?1.94f:row==1?3.45f:4.86f;
                        var a=P(x0,y0,0);var b=P(x0,y1,0);var c=P(x1,y1,0);var e=P(x1,y0,0);
                        var n=-outwards;
                        var ca=Shade(x0,y0);var cb=Shade(x0,y1);var cc=Shade(x1,y1);var ce=Shade(x1,y0);
                        CaveTriangle(a,b,c,n,n,n,ca,cb,cc); CaveTriangle(a,c,e,n,n,n,ca,cc,ce);
                    }
                    Band(near,far,.18f,.38f,.16f,stone*.78f);
                    // Recessed reveals, both on exterior windows and inside
                    // communicating doorways. Cased stone projects only at jambs.
                    CaveWater(P(near,0,-.42f),P(near,baseLine,-.42f),P(near,baseLine,.19f),P(near,0,.19f),stone*.57f,AtlasStone);
                    Facet(near,0,sign*shoulder,baseLine,.19f,trim);
                    if(gilt)Facet(near+.06f*sign,.16f,near+.103f*sign,baseLine,.202f,FortOchre,FortBrocade);
                    Band(near,sign*1.86f,baseLine-.17f,baseLine,.237f,trim);
                    CaptureFortPiece(sign < 0 ? "Левая кладка" : "Правая кладка", P(sign * (half + span) / 2f, 0, 0));
                    if(end){
                        // Reuse the licensed KayKit supports and its mesh shelf;
                        // no interactable torches or new rigidbodies.
                        float pier=sign*(half-.37f);
                        GrottoModel("pillar",P(pier,-.03f,.11f),new Vector3(.53f,4.64f,.56f),face*90f,stone,AtlasStone);
                        CaptureFortPiece("Опора у стены", P(pier,-.03f,.11f));
                        float lanternX=sign<0 && face==0 ? sign*1.89f : lit;
                        GrottoModel("floor_tile_small_broken_A",P(lanternX,1.52f,.16f),
                            new Vector3(.52f,.19f,.53f),face*90f,trim,AtlasStone);
                        CaptureFortPiece("Каменная полка", P(lanternX,1.52f,.16f));
                        AtlasBrazier(P(lanternX,1.702f,.27f),.47f);
                        CaptureFortPiece("Жаровня", P(lanternX,1.702f,.27f));
                    }
                }
                Band(-half,half,4.36f,4.59f,.31f,stone*.83f);
                Band(-half,half,4.59f,4.82f,.40f,stone*1.07f);
                if(gilt) Facet(-half,4.47f,half,4.511f,.318f,FortOchre,FortBrocade);
                if(face==0){
                    // The room's existing sign at -2.3/2.3 was suspended in air.
                    for(int k=-1;k<=1;k+=2)
                        Facet(-2.32f+k*.67f,2.48f,-2.28f+k*.67f,4.39f,.285f,FortInk,FortBrocade);
                }

                CaptureFortPiece("Карниз и крепления", P(0,4.36f,0));
                // Segmented voussoirs sit in front of the continuous wall,
                // with a deep soffit rather than a thin floating arch.

                for(int i=0;i<15;i++){
                    float a=i*Mathf.PI/15f,b=(i+1)*Mathf.PI/15f;
                    float dx=i==7?.36f:.29f;
                    var c=trim*(.93f+.09f*Mathf.Cos(i*2.81f));
                    CaveWater(Arch(a,0,0),P(span*Mathf.Cos(a),4.86f,0),P(span*Mathf.Cos(b),4.86f,0),Arch(b,0,0),stone*.84f,AtlasStone);
                    CaveWater(Arch(a,0,.19f),Arch(b,0,.19f),Arch(b,0,-.42f),Arch(a,0,-.42f),stone*.59f,AtlasStone);
                    CaveWater(Arch(a+.003f,0,.19f),Arch(b-.003f,0,.19f),Arch(b-.003f,dx,.19f),Arch(a+.003f,dx,.19f),c,AtlasStone);
                    CaveWater(Arch(a,dx,.19f),Arch(a,dx,0),Arch(b,dx,0),Arch(b,dx,.19f),c*.88f,AtlasStone);
                    if(gilt)
                        CaveWater(Arch(a,.052f,.20f),Arch(b,.052f,.20f),Arch(b,.10f,.20f),Arch(a,.10f,.20f),FortOchre,FortBrocade);
                }

                CaptureFortPiece("Арка", P(0,baseLine,0));
                }

                void Wheel(float cx,float cy,float depth,float radius,bool glass)
                {
                    Vector3 Q(float a,float r)=>P(cx+radius*r*Mathf.Cos(a),cy+radius*r*Mathf.Sin(a),depth);
                    var rim=FortOchre*1.17f;
                    var blue=new Color(.154f,.47f,.80f);
                    var pale=new Color(.76f,.86f,.94f);
                    for(int i=0;i<24;i++){
                        float a=i*Mathf.PI/12f,b=a+Mathf.PI/12f;
                        CaveWater(Q(a,1),Q(b,1),Q(b,.935f),Q(a,.935f),rim,FortBrocade);
                        CaveWater(Q(a,.31f),Q(b,.31f),Q(b,.258f),Q(a,.258f),rim,FortBrocade);
                        if(glass){
                            var pane=(i%3==0 ? pale : blue)*(i%2==0 ? 1 : .75f);
                            CaveWater(Q(a+.022f,.92f),Q(b-.022f,.92f),Q(b-.017f,.78f),Q(a+.017f,.78f),pane,FortBrocade);
                        }
                        if((i&1)==0){
                            var t=glass ? (i%4==0 ? blue : pale) : rim;
                            CaveWater(Q(a,.32f),Q(a-.20f,.47f),Q(a,glass?.76f:.90f),Q(a+.20f,.47f),t,FortBrocade);
                        }
                        CaveWater(Q(a,.24f),Q(b,.24f),Q(b,0),Q(a,0),glass ? new Color(1,.68f,.22f) : rim*.78f,FortBrocade);
                    }
                }

                // One ceremonial textile on each end wall. Keep the original
                // hanging sign, paired side banners and knight-hall standards.
                if(scope != FortScope.Outlet && end && type!=3){
                    float u=(half+1.88f)*.5f;
                    var cloth=type==6 ? new Color(.034f,.13f,.34f) : type==5 ? new Color(.15f,.095f,.052f) : ruby;
                    for(int j=0;j<8;j++){
                        float x0=u-.43f+.1075f*j,x1=x0+.1075f;
                        float da=.115f+.027f*Mathf.Sin(j*1.8f),db=.115f+.027f*Mathf.Sin((j+1)*1.8f);
                        float v0=2.10f+Mathf.Abs(x0-u)*.78f,v1=2.10f+Mathf.Abs(x1-u)*.78f;
                        CaveWater(P(x0,v0,da),P(x0,4.37f,da),P(x1,4.37f,db),P(x1,v1,db),cloth*(.84f+.17f*Mathf.Sin(j*1.8f)),FortBrocade);
                        CaveWater(P(x0,v0,da),P(x0,v0+.047f,da),P(x1,v1+.047f,db),P(x1,v1,db),FortOchre,FortBrocade);
                    }
                    Wheel(u,3.40f,.152f,.32f,false);
                    CaptureFortPiece("Гобелен с гербом", P(u,4.37f,.115f));
                }
                if(scope != FortScope.Outlet && !end){
                    // Existing side tapestries hang at z=-1.1. Connect their
                    // crossbars to the real cornice, including at an open bay.
                    float u=face==1 ? 1.1f : -1.1f;
                    Facet(u-.55f,3.39f,u+.55f,3.455f,.177f,FortOchre*.54f,FortBrocade);
                    for(int k=-1;k<=1;k+=2)
                        Facet(u+k*.43f-.018f,3.45f,u+k*.43f+.018f,4.38f,.177f,FortInk,FortBrocade);
                }
                if (scope == FortScope.Frame) return;
                if(passage){
                    // Jewellery is high enough not to intrude on a user, their
                    // equipment, or the visual read of the entrance.
                    if(end) Wheel(0,4.12f,.22f,.192f,type==6);
                    return;
                }

                // All closed collision walls have a physical-looking stone
                // apron. The outlooks frame the existing keep through tracery.
                Facet(-span,-.09f,span,1.06f,0,stone*.77f);
                Band(-1.52f,1.52f,.98f,1.12f,.225f,trim);
                CaveWater(P(-span,1.12f,-.46f),P(span,1.12f,-.46f),P(span,1.12f,.22f),P(-span,1.12f,.22f),stone,AtlasStone);

                CaptureFortPiece("Парапет", P(0,0,0));
                bool library=type==3 && (featured || face==2);
                bool furnace=type==1 && featured;
                bool rose=type==6 && featured;
                bool strongbox=gilt && featured;
                bool storage=type==5 && (featured || end);
                bool enclosed=furnace || rose || strongbox || library || storage;
                if(!enclosed){
                    // Vertical mullions on the parapet explain why this bay
                    // is an outlook rather than an unwalkable passage.
                    for(int k=-1;k<=1;k+=2){
                        float u=.53f*k;
                        Facet(u-.064f,1.115f,u+.064f,3.96f,-.09f,stone*.83f);
                        CaveWater(P(u-.064f,1.115f,-.09f),P(u-.064f,3.96f,-.09f),
                            P(u-.064f,3.96f,-.32f),P(u-.064f,1.115f,-.32f),stone*.50f,AtlasStone);
                        Band(u-.112f,u+.112f,2.76f,2.88f,.015f,trim);
                    }
                    Facet(-span,2.78f,span,2.865f,-.10f,stone*.69f);
                    if(type==2) // Warm internal barracks, cooler leaded glass above the bunks.
                        for(int k=-3;k<=3;k++)
                            Facet(k*.38f-.027f,1.11f,k*.38f+.027f,3.41f,-.26f,FortInk,FortBrocade);
                    return;
                }
                // Close just the inside of this arch, never the adjacent wall.
                Facet(-span,1.04f,span,baseLine,-.29f,FortInk,FortBrocade);
                for(int i=0;i<15;i++){
                    float a=i*Mathf.PI/15,b=(i+1)*Mathf.PI/15;
                    CaveWater(Arch(a,0,-.29f),Arch(b,0,-.29f),P(0,baseLine,-.29f),P(0,baseLine,-.29f),FortInk,FortBrocade);
                }
                if(rose){
                    // Pale glass on a deep lapis ground, cut by gold leading.
                    Wheel(0,2.49f,-.19f,1.305f,true);
                    for(int k=-2;k<=2;k++){
                        if(k==0)continue;
                        float u=k*.62f,h=Mathf.Abs(k)==2?.55f:.27f;
                        Facet(u-.044f,1.12f,u+.044f,1.12f+h,.014f,new Color(.87f,.71f,.41f),FortBrocade);
                        CaveWater(P(u-.044f,1.12f+h,.014f),P(u,1.26f+h,.014f),P(u+.044f,1.12f+h,.014f),
                            P(u,1.10f+h,.014f),new Color(1f,.66f,.22f),AtlasEmber);
                    }
                } else if(furnace){
                    // Low crucible with a full-depth firebox and radiating brick crown.
                    var brick=new Color(.91f,.42f,.20f);
                    for(int i=0;i<12;i++){
                        float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
                        Vector3 Flue(float n,float r,float depth)=>P(r*Mathf.Cos(n),1.42f+r*Mathf.Sin(n),depth);
                        CaveWater(Flue(a,.98f,.008f),Flue(b,.98f,.008f),Flue(b,1.38f,.008f),
                            Flue(a,1.38f,.008f),brick*(.7f+.18f*(i%2)),AtlasStone);
                        CaveWater(Flue(a,.98f,.008f),Flue(b,.98f,.008f),Flue(b,.98f,-.26f),
                            Flue(a,.98f,-.26f),new Color(.49f,.093f,.017f),AtlasEmber);
                    }
                    for(int i=-6;i<=6;i++){
                        float x=i*.135f,high=1.38f+.65f*(1-Mathf.Abs(i)/7f)+.14f*Mathf.Sin(2.4f*i);
                        CaveWater(P(x-.10f,1.13f,-.082f),P(x-.083f,1.34f,-.137f),P(x+.056f,high,-.185f),
                            P(x+.112f,1.13f,-.082f),new Color(.99f,.23f+.032f*(i%3),.026f),AtlasEmber);
                        CaveWater(P(x-.083f,1.13f,-.013f),P(x,high*.84f,-.041f),P(x+.075f,1.13f,-.013f),
                            P(x,1.13f,-.013f),new Color(1,.69f,.14f),AtlasEmber);
                    }
                    for(int k=-1;k<=1;k+=2)
                        Facet(k*.98f,1.11f,k*1.38f,1.44f,.009f,brick);
                    Band(-1.43f,1.43f,2.79f,2.96f,.12f,stone*.72f);
                    Wheel(0,3.32f,-.21f,.31f,false);
                } else if(strongbox){
                    // Sun motif echoes the gate and the gilded markings on the
                    // approach, never an extra door, pickup or service button.
                    for(int k=-6;k<=6;k++){
                        float x=k*.211f;
                        float top=baseLine+arcHeight*Mathf.Sqrt(Mathf.Clamp01(1-x*x/(span*span)))-.075f;
                        Facet(x-.091f,1.11f,x+.091f,top,-.244f,FortOchre*(.38f+.09f*(k%2)),FortBrocade);
                    }
                    Facet(-1.42f,1.32f,1.42f,1.38f,-.20f,FortOchre,FortBrocade);
                    Facet(-1.42f,1.48f,1.42f,1.51f,-.20f,FortOchre,FortBrocade);
                    Wheel(0,2.63f,-.17f,1.18f,false);
                } else {
                    // The library is an archive within the existing knight
                    // hall, not a ninth room type or an invented gameplay goal.
                    var walnut=new Color(.255f,.112f,.05f);
                    for(int row=0;row<4;row++){
                        float y=1.13f+.49f*row;
                        Band(-1.42f,1.42f,y,y+.063f,.09f,walnut*1.55f);
                        if(library){
                            for(int i=0;i<21;i++){
                                float x=-1.33f+i*.128f,h=.345f+.047f*Mathf.Cos(i*2.46f+row);
                                var dye=(i+row)%4==0 ? ruby : (i+2*row)%3==1 ? new Color(.066f,.164f,.183f) : walnut;
                                Facet(x,y+.064f,x+.111f,y+h,.022f,dye,FortBrocade);
                                Facet(x,y+h-.071f,x+.111f,y+h-.051f,.029f,FortOchre*.83f,FortBrocade);
                            }
                        } else {
                            for(int i=-2;i<=2;i++){
                                float x=i*.526f;
                                Facet(x-.224f,y+.064f,x+.224f,y+.413f,.023f,walnut*(.84f+.13f*((i+row)%2)),FortBrocade);
                                for(int k=-1;k<=1;k+=2)
                                    Facet(x+k*.142f-.016f,y+.064f,x+k*.142f+.016f,y+.413f,.031f,FortInk,FortBrocade);
                            }
                        }
                    }
                    Band(-1.013f,1.013f,3.09f,3.17f,.055f,walnut);
                    Wheel(0,3.54f,-.20f,.32f,false);
                }
            }
        }
    }
}
