Shader "Podz/Redesign Atmosphere" {
 Properties {
   _RockTex("Weathered rock (CC0)", 2D) = "gray" {}
   [NoScaleOffset] _GrottoWall("Grotto wall albedo", 2D) = "gray" {}
   [NoScaleOffset] _GrottoWallNormal("Grotto wall normal RGB", 2D) = "bump" {}
   [NoScaleOffset] _GrottoWallArm("Grotto wall AO/Roughness", 2D) = "white" {}
   [NoScaleOffset] _GrottoFloor("Grotto floor albedo", 2D) = "gray" {}
   [NoScaleOffset] _GrottoFloorNormal("Grotto floor normal RGB", 2D) = "bump" {}
   [NoScaleOffset] _GrottoFloorArm("Grotto floor AO/Roughness", 2D) = "white" {}
   [NoScaleOffset] _GrottoRock("Grotto mossy rock", 2D) = "gray" {}
   [NoScaleOffset] _StoneWeather("Stone weather (RG phase, B patina)", 2D) = "gray" {}
   _StoneWeatherStrength("Stone weather strength", Range(0,1)) = 0
   [HideInInspector] _GrottoShore("Grotto origin", Vector) = (0,0,0,0)
   [HideInInspector] _StarterFloorMossBounds("Starter floor moss bounds", Vector) = (0,0,0,0)
   [HideInInspector] _F1InteriorRemaster("F1 interior remaster only", Float) = 0
   [HideInInspector] _F1RemasterBounds("F1 room world XZ center/extents", Vector) = (0,0,0,0)
   [HideInInspector] _F1RemasterCorridorCount("F1 exact connector count", Float) = 0
   [HideInInspector] _F1InteriorMood("F1 individual room mood (-1 neutral)", Float) = -1
   [HideInInspector] _F1PavingContextEnabled("F1 continuous connector paving only", Float) = 0
   [HideInInspector] _F1DetailLampCount("F1 interior wall lantern count", Float) = 0
   [HideInInspector] _CompositionStudy("Atlas gallery study", Float) = 0
   [HideInInspector] _OpenFirstFloor("Open cave panorama", Float) = 0
   [HideInInspector] _OpenCaveCamp("Open cave camp position", Vector) = (0,0,0,0)
   [HideInInspector] _GrottoActive("Grotto use", Float) = 0
   [HideInInspector] _AtlasFloor("Atlas floor", Float) = 0
   [HideInInspector] _AtlasHall("Atlas interior origin", Vector) = (0,0,0,0)
   [HideInInspector] _AtlasOrigin("Atlas origin", Vector) = (0,0,0,0)
   [HideInInspector] _AtlasA("Atlas local key A", Vector) = (0,0,0,0)
   [HideInInspector] _AtlasB("Atlas local key B", Vector) = (0,0,0,0)
   [HideInInspector] _AtlasC("Atlas local key C", Vector) = (0,0,0,0)
   _SoilTex("Rock and gravel (CC0)", 2D) = "gray" {}
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
 Pass {
 Tags { "LightMode"="UniversalForward" }
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #pragma multi_compile_fog
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_RockTex); SAMPLER(sampler_RockTex);
 TEXTURE2D(_SoilTex); SAMPLER(sampler_SoilTex);

 TEXTURE2D(_GrottoWall); SAMPLER(sampler_GrottoWall);
 TEXTURE2D(_GrottoFloor); SAMPLER(sampler_GrottoFloor);
 TEXTURE2D(_GrottoWallNormal); SAMPLER(sampler_GrottoWallNormal);
 TEXTURE2D(_GrottoFloorNormal); SAMPLER(sampler_GrottoFloorNormal);
 TEXTURE2D(_GrottoWallArm); SAMPLER(sampler_GrottoWallArm);
 TEXTURE2D(_GrottoFloorArm); SAMPLER(sampler_GrottoFloorArm);
 TEXTURE2D(_GrottoRock); SAMPLER(sampler_GrottoRock);
 TEXTURE2D(_StoneWeather); SAMPLER(sampler_StoneWeather);
 float _StoneWeatherStrength;
 float4 _GrottoShore, _OpenCaveCamp;
 float4 _StarterFloorMossBounds;
 float _F1InteriorRemaster, _F1RemasterCorridorCount, _F1InteriorMood;
 float4 _F1RemasterBounds;
 float4 _F1RemasterCorridors[4];
 float _F1PavingContextEnabled;
 float4 _F1PavingRooms[8], _F1PavingPassages[7];
 float4 _WholeCaveLanterns[8];
 float _F1DetailLampCount;
 float4 _F1DetailLamps[4];
 float _GrottoActive, _CompositionStudy, _OpenFirstFloor;
 float _AtlasFloor; float4 _AtlasOrigin,_AtlasA,_AtlasB,_AtlasC,_AtlasHall;

half CaveLanternPower(float3 world, half3 normalWS)
 {
     half strength=0;
     [unroll] for(int k=0;k<8;k++){
        float3 delta=_WholeCaveLanterns[k].xyz-world;
        float ds=dot(delta,delta);
        half atten=saturate(1-ds*.047);
        half face=.36h+.64h*saturate(dot(normalWS,delta)*rsqrt(ds+.03));
        strength+=atten*atten*face*_WholeCaveLanterns[k].w;
     }
     return strength;
 }

 // Independent property-block opt-in per existing F1 near surface renderer.
 // The packed rectangle is the actual room/connector in world XZ; all other
 // materials, floors, distant stone roles, lake/waterfalls and glowing giants
 // return precisely through the old path. Fade INSIDE the rectangular allowance.
 half F1InteriorRect(float2 p, float4 bounds)
 {
     if(bounds.z<=0 || bounds.w<=0) return 0;
     float2 inset=bounds.zw-abs(p-bounds.xy);
     return smoothstep(-.012,.15,min(inset.x,inset.y));
 }
 // Eight individual material moods; a renderer-local scalar, not a global
 // grading pass. Fade to neutral along the primary room's exact edge, even
 // when the same baked surface also contains a neighboring connector box.
 half3 F1RoomMoodAt(float2 worldXZ, float4 roomBox, float roomMood)
 {
     if(roomMood<-.5 || roomMood>7.5) return half3(1,1,1);
     half3 tone=half3(1,1,1);
     if(roomMood<.5) tone=half3(1.10h,1.04h,.94h);       // arrival: inviting warmth
     else if(roomMood<1.5) tone=half3(.94h,.99h,1.06h);  // wet hall: mineral cool
     else if(roomMood<2.5) tone=half3(1.06h,1.07h,.95h); // mushrooms: subdued ochre/olive
     else if(roomMood<3.5) tone=half3(1.09h,1.05h,.96h); // old gallery: cream limestone
     else if(roomMood<4.5) tone=half3(.92h,1.00h,1.10h); // flooded gallery: blue grey
     else if(roomMood<5.5) tone=half3(.96h,.99h,1.05h);  // stalactites: cool stone
     else if(roomMood<6.5) tone=half3(1.12h,1.05h,.92h); // travellers' camp: lantern gold
     else tone=half3(.90h,.94h,1.01h);                         // descent: deeper cool
     return lerp(half3(1,1,1),tone,F1InteriorRect(worldXZ,roomBox));
 }

 half3 F1RoomMood(float2 worldXZ)
 {
     return F1RoomMoodAt(worldXZ,_F1RemasterBounds,_F1InteriorMood);
 }
 // Resolve identical context in all baked render cells at real connectors.
 half ResolveF1PavingCorridor(float2 worldXZ, inout float4 roomBox,
     inout float roomMood, out half corridorEdge, out half3 corridorTone, out half corridorCamp,
     out half corridorTraffic)
 {
     corridorEdge=0;corridorTone=half3(1,1,1);corridorCamp=0;corridorTraffic=0;
     // Exact passage box extends .30m into the room; the room box adds .32m.
     if(roomMood>=0 && roomBox.z>0 && roomBox.w>0)
     {
         float2 inset=roomBox.zw-abs(worldXZ-roomBox.xy);
         // The worn central route reaches inside both door mouths. This
         // wider early-out still skips the seven boxes in deep room interiors.
         if(min(inset.x,inset.y)>3.10) return 0;
     }
     half corridor=0;int selected=-1;
     [unroll] for(int k=0;k<7;k++)
     {
         float4 b=_F1PavingPassages[k];
         // Unlike the room rectangle, the connector has only longitudinal
         // walking edges. Its ends are door openings, NOT mossy walls.
         float2 d=abs(worldXZ-b.xy);
         bool alongX=b.z>b.w;
         float along=alongX?d.x:d.y;
         float across=alongX?d.y:d.x;
         float reach=max(b.z,b.w);
         // Fade into the room over ~2.3 metres; leave the real lateral
         // margins beyond 1.4m open to irregular small moss colonies.
         half traffic=(1-smoothstep(reach+.05,reach+2.35,along))
                       *(1-smoothstep(.88,1.43,across));
         corridorTraffic=max(corridorTraffic,traffic);
         half mask=F1InteriorRect(worldXZ,b);
         if(mask>corridor){corridor=mask;selected=k;}
         if(mask>0)
         {
             float2 q=abs(worldXZ-b.xy)/max(b.zw,float2(.001,.001));
             half across=b.z>b.w?q.y:q.x;
             corridorEdge=max(corridorEdge,smoothstep(.72h,.98h,across)*mask);
         }
     }
     if(selected<0) return 0;
     // Exact same order as AuthoredFloorSurfaces.F1InteriorPassages:
     // 0-1, 1-2, 2-3, 1-4, 4-5, 5-6, 6-7.
     int a=selected==0?0:selected==1||selected==3?1:selected==2?2:selected;
     int b=selected==3?4:a+1;
     float4 ra=_F1PavingRooms[a], rb=_F1PavingRooms[b], bridge=_F1PavingPassages[selected];
     float2 direction=normalize(rb.xy-ra.xy);
     float reach=max(bridge.z,bridge.w)-.30;
     half longitudinal=smoothstep(-reach,reach,dot(worldXZ-bridge.xy,direction));
     corridorTone=lerp(F1RoomMoodAt(ra.xy,ra,a),F1RoomMoodAt(rb.xy,rb,b),longitudinal);
     corridorCamp=lerp(a==6?1.0h:0.0h,b==6?1.0h:0.0h,longitudinal);
     half ma=F1InteriorRect(worldXZ,ra),mb=F1InteriorRect(worldXZ,rb);
     roomBox=0;roomMood=-1;
     if(ma>0||mb>0){roomBox=ma>=mb?ra:rb;roomMood=ma>=mb?a:b;}
     return corridor;
 }
 half F1InteriorMask(float3 p, half role)
 {
     if(_F1InteriorRemaster<.5 || _AtlasFloor>1.5 || _OpenFirstFloor<.5) return 0;
     bool nearRock=role>.102h && role<.108h;
     bool pavingWall=role>.116h && role<.132h;
     bool localGarden=role>.860h && role<.871h;
     if(!nearRock && !pavingWall && !localGarden) return 0;
     // Keep the large overhead shell, lower apron and exterior bedrock exact.
     bool dressed=role>.1300h && role<.1318h;
     // New actual architectural stone is tagged separately and may reach
     // the original high vault, while old/background rock keeps its 4.75m cap.
     half vertical=smoothstep(-.25,-.06,p.y)*(1-smoothstep(dressed?5.90:(nearRock?3.15:4.50),dressed?6.30:4.75,p.y));
     if(vertical<.001h) return 0;
     half mask=F1InteriorRect(p.xz,_F1RemasterBounds);
     // The actual low CaveRim .105 crest extends beyond the source room's
     // wall by about a metre. Blend only that upper near-stone sill, from
     // its inner face to the existing green exterior, rather than truncating
     // the middle of the visible sloping stone. Never extend a connector,
     // a distant arch, high cliff, low apron or a fungus.
     if(nearRock && _F1RemasterBounds.z>0 && _F1RemasterBounds.w>0)
     {
         float2 outside=abs(p.xz-_F1RemasterBounds.xy)-_F1RemasterBounds.zw;
         half crest=(1-smoothstep(.10,.78,max(outside.x,outside.y)))
                    *smoothstep(.015,.16,p.y)*(1-smoothstep(1.30,1.48,p.y));
         mask=max(mask,crest);
     }
     [unroll] for(int k=0;k<4;k++)
         if(k<_F1RemasterCorridorCount)
             mask=max(mask,F1InteriorRect(p.xz,_F1RemasterCorridors[k]));
     return mask*vertical;
 }

 // Shared light style of the original walkable floor and new actual masonry.
 // Explicit world-meter footprint matches the localized ray geometry:
 // foot = room centre + extents*(-.18,+.24); top = foot+(-2.50,4.80,+1.50).
 half F1SunPoolAt(float3 world, float4 roomBox, float roomMood)
 {
     if(roomMood<-.5 || roomBox.z<=0 || roomBox.w<=0) return 0;
     float2 foot=roomBox.xy+roomBox.zw*float2(-.18,.24);
     float2 axis=(world.xz-foot+world.y*float2(.52,-.31))*float2(.62,.67);
     half main=exp2(-dot(axis,axis)*1.48);
     half roomStrength=(roomMood>6.5||(roomMood>.5&&roomMood<1.5)||(roomMood>3.5&&roomMood<4.5))?.74h:1;
     return main*roomStrength*F1InteriorRect(world.xz,roomBox);
 }

 half F1SunPool(float3 world)
 {
     return F1SunPoolAt(world,_F1RemasterBounds,_F1InteriorMood);
 }
 half3 F1SurfaceLightAt(float3 world, half3 n, half localAmber, float4 roomBox, float roomMood, half corridor, half corridorCamp, out half warmth)
 {
     if(roomMood>=0 && roomMood<8)
     {
         [unroll] for(int k=0;k<4;k++)if(k<_F1DetailLampCount)
         {
             float3 delta=_F1DetailLamps[k].xyz-world;
             float ds=dot(delta,delta);
             half atten=saturate(1-ds*.078);
             half face=.38h+.62h*saturate(dot(n,delta)*rsqrt(ds+.03));
             localAmber+=atten*atten*face*_F1DetailLamps[k].w;
         }
     }
     // Rake is coherent with sun direction (towards the visible shaft top).
     half rake=saturate(dot(n,half3(-.44h,.79h,.43h)));
     half face=smoothstep(.10h,.88h,rake);
     half shaft=F1SunPoolAt(world,roomBox,roomMood);
     half directional=.22h+.78h*rake;
     // Cool recessed stone retains readable values, strong but soft amber pools
     // separate the actual sunlit side rather than bathing every face in yellow.
     half3 light=half3(.21h,.21h,.20h)+half3(.36h,.43h,.50h)*(.52h+.22h*(1-rake))
                 +half3(.46h,.37h,.25h)*face;
     warmth=saturate(localAmber*.94h)+shaft*directional*.86h;
     light+=half3(.94h,.65h,.34h)*warmth;
     // Only the authored room footprint receives this stronger atlas chiaroscuro.
     // Recesses are genuinely cool and dark, while the old visible shaft remains warm.
     if((roomMood>=0 && roomMood<8)||corridor>0)
     {
         half inside=F1InteriorRect(world.xz,roomBox);
         half3 deep=half3(.12h,.17h,.19h)+half3(.20h,.22h,.19h)*rake;
         half3 ochre=half3(.80h,.62h,.34h)*face;
         half3 key=deep+ochre+half3(1.25h,.78h,.36h)*warmth;
         half camp=roomMood>5.5&&roomMood<6.5?1.0h:0.0h;
         if(corridor>0)camp=lerp(corridorCamp,camp,inside);
         key+=half3(.36h,.18h,.05h)*(.48h+.52h*rake)*camp;
         light=lerp(light,key,max(inside,corridor)*.85h);
     }
     return light;
 }



 half3 F1SurfaceLight(float3 world, half3 n, half localAmber, out half warmth)
 {
     return F1SurfaceLightAt(world,n,localAmber,_F1RemasterBounds,_F1InteriorMood,0,0,warmth);
 }
 // Room-only, world-space moss. The existing real lichen-covered stone map is
 // blended as an actual material, not merely a green tint. The macro field
 // grows in coherent colonies across joints, with small mottled boundaries.
 half F1MossMap(float3 world,half3 n,out half3 mossPigment,out half stoneDetail)
 {
     float3 loc=world-float3(_F1RemasterBounds.x,0,_F1RemasterBounds.y);
     half3 a=abs(n);
     float2 uv=a.y>max(a.x,a.z)?loc.xz:a.x>a.z?loc.zy:loc.xy;
     float2 drift=float2(_F1InteriorMood*.413,_F1InteriorMood*.271);
     half3 large=SAMPLE_TEXTURE2D(_StoneWeather,sampler_StoneWeather,uv*.195+drift).rgb;
     half3 edge=SAMPLE_TEXTURE2D(_StoneWeather,sampler_StoneWeather,uv*.91+drift*.51).rgb;
     half3 lichen=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,uv*.83+drift*.37).rgb;
     half photoLuma=dot(lichen,half3(.24h,.56h,.20h)); stoneDetail=photoLuma;
     half lichenGreen=saturate((lichen.g-lichen.r)*4.0h+(lichen.g-lichen.b)*2.1h);
     half fuzz=smoothstep(.045h,.28h,photoLuma);
     // Olive velvet with deep wet occlusion and individual bright tips;
     // avoid painting the wall uniformly bright green.
     mossPigment=lerp(half3(.031h,.056h,.017h),half3(.135h,.228h,.062h),fuzz*.72h+lichenGreen*.28h);
     mossPigment*=.66h+.52h*edge.g;
     half wet=_F1InteriorMood>1.5&&_F1InteriorMood<2.5?1.0h:
         _F1InteriorMood>3.5&&_F1InteriorMood<5.5?.96h:
         _F1InteriorMood>.5&&_F1InteriorMood<1.5?.89h:
         _F1InteriorMood>2.5&&_F1InteriorMood<3.5?.76h:
         _F1InteriorMood>5.5&&_F1InteriorMood<6.5?.44h:.70h;
     half foot=1-smoothstep(.12h,1.12h,world.y);
     half crown=smoothstep(.55h,.89h,a.y);
     half wetUp=wet*(.045h+.095h*foot+.065h*crown);
     // Multi-scale ridges shape the real irregular edges. A few complete
     // blocks remain clear so the original ashlar still reads.
     half field=large.g*.58h+large.b*.17h+edge.b*.25h+wetUp;
          half threshold=.596h-.065h*wet;
     half patch=smoothstep(threshold,threshold+.185h,field+.065h*lichenGreen);
     // Keep the architecture legible: exposed gray stone between colonies,
     // especially on upper arch faces. Lower damp crevices remain richer.
     patch*=lerp(.96h,.78h,smoothstep(1.25h,2.4h,world.y)*(1-crown));
     if(_F1InteriorMood>5.5&&_F1InteriorMood<6.5)
         patch*=lerp(.24h,.95h,smoothstep(.75h,2.4h,world.y));
     return patch*F1InteriorRect(world.xz,_F1RemasterBounds);
 }
 // The floor ARM file actually omits red AO (mean ~.007, max <.05).
 // Its roughness channel, albedo and normal edges are meaningful, so the
 // corrected F1 path supplies a restrained mortar proxy instead of darkening
 // the ENTIRE floor like an occluded seam. No new texture or pass.
 half3 F1InteriorMineral(float3 world, half3 albedo, half3 bumped, half3 arm,
     half3 ink, half pavement, half masonry, half patina, half localAmber, half wet,
      float4 roomBox, float roomMood, half corridor, half corridorEdge, half3 corridorTone, half corridorCamp,
      half corridorTraffic)
 {
     half luma=dot(albedo,half3(.26h,.55h,.19h));
     half pieceTone=lerp(.89h,1.12h,saturate(dot(ink,half3(.27h,.54h,.19h))*1.15h));
     // Stylized chalk pigment over the real atlas texture. Gentle large
     // mineral-tone differences stay visible; deep photographic black spots
     // are restrained on natural rock to avoid a noisy printed-wall look.
     half shade=smoothstep(.055h,.38h,luma);
     half3 mineralRamp=lerp(half3(.116h,.115h,.105h),half3(.43h,.38h,.30h),shade);
     half3 neutral=lerp(luma.xxx,albedo,lerp(.21h,.34h,masonry));
     neutral*=lerp(half3(1.23h,1.12h,.96h),half3(1.18h,1.08h,.88h),masonry);
     half natural=(1-pavement)*(1-masonry);
     mineralRamp=lerp(mineralRamp,lerp(half3(.108h,.119h,.113h),half3(.37h,.34h,.28h),shade),natural);
     neutral=lerp(neutral,mineralRamp,lerp(.54h,.67h,natural));
     neutral*=pieceTone*(.86h+.14h*arm.r);
     half seam=1-smoothstep(.37h,.81h,arm.r);
     half edge=0;
     if(roomBox.z>0&&roomBox.w>0)
     {
         float2 local=(world.xz-roomBox.xy)/roomBox.zw;
         edge=smoothstep(.68,.98,max(abs(local.x),abs(local.y)));
     }
     if(corridor>0) edge=max(edge*F1InteriorRect(world.xz,roomBox),corridorEdge);
     // Floor traffic removes the artificial rectangular end-cap. Keep
     // the genuine sides and fine mortar patina, including at the doorway.
     edge=lerp(edge,max(edge*(1-corridorTraffic),corridorEdge),pavement);
      half aged=smoothstep(.45h,.80h,patina);
     half moss=saturate((.09h+aged*.22h)*(seam*.77h+edge*.35h));
     moss*=lerp(.78h,1.0h,pavement);
     neutral=lerp(neutral,neutral*half3(.67h,.83h,.43h),moss);
      // Damp/moss margin from the existing patina and mortar: no new texture or geometry.
      half dampMargin=corridorEdge*pavement*(.35h+.65h*aged)*(.45h+.55h*seam);
      neutral=lerp(neutral,neutral*half3(.79h,.88h,.68h),dampMargin*.31h);
      wet*=1+dampMargin*.22h;
     if(roomMood>=0 && roomMood<8)
     {
         float2 q=world.xz-roomBox.xy;
         half inside=F1InteriorRect(world.xz,roomBox);
         half3 broad=SAMPLE_TEXTURE2D(_StoneWeather,sampler_StoneWeather,q*.118+float2(.17*roomMood,.28)).rgb;
         half3 grit=SAMPLE_TEXTURE2D(_StoneWeather,sampler_StoneWeather,q*1.15+float2(.37,.21)).rgb;
         half dampGrowth=smoothstep(.37h,.67h,broad.g*.69h+grit.b*.31h);
         half richness=roomMood>1.5&&roomMood<3.5?1.0h:roomMood>5.5&&roomMood<6.5?.42h:.73h;
         // Broad connected olive islands at the edge, breaking into mossy
         // cracks and dark mineral stains toward the existing route.
         half growth=saturate((edge*.70h+seam*.21h+.13h)*dampGrowth*richness*1.56h)*pavement;
         // Near crossings, growth is confined to sparse damp cracks instead
         // of the broad olive islands used on undisturbed room margins.
         half crackGrowth=seam*dampGrowth*richness*.18h*pavement;
         growth=lerp(growth,crackGrowth,corridorTraffic);
         half3 mossPigment=lerp(half3(.045h,.084h,.028h),half3(.18h,.29h,.067h),grit.g);
         neutral=lerp(neutral,mossPigment*(.54h+.46h*shade),growth*inside);
         half worn=smoothstep(.36h,.76h,broad.r*.78h+grit.g*.22h);
         neutral*=lerp(1.0h,lerp(.55h,1.03h,worn),inside*.80h);
         neutral=lerp(neutral,neutral*half3(.72h,.88h,.88h),inside*(1-pavement)*(1-smoothstep(.13h,1.05h,world.y))*.52h);
     }
     // Real material growth on old wall faces and arches, not the accepted
     // floor or its approved plant scatter.
     if(roomMood>=0 && roomMood<8 && pavement<.25h)
     {
         half3 velvet; half stoneDetail;
         half growth=F1MossMap(world,bumped,velvet,stoneDetail)*(1-pavement);
         neutral=lerp(neutral*half3(.88h,.97h,1.01h),velvet,growth*.91h);
     }
     // Water-darkened joints at the foot of an old wall, not green-painted walls.
     half damp=(1-smoothstep(.08h,1.07h,world.y))*(.32h+.68h*aged)*(1-pavement)*.28h;
     neutral=lerp(neutral,neutral*half3(.65h,.76h,.75h),damp);
     neutral*=lerp(1.0h,.83h,seam*.73h);
     half amber;
     half3 diffuse=F1SurfaceLightAt(world,bumped,localAmber,roomBox,roomMood,corridor,corridorCamp,amber);
     half3 c=neutral*diffuse;
     c+=wet*lerp(.022h,.065h,pavement)*(half3(.35h,.48h,.52h)+half3(.76h,.50h,.25h)*amber);
     c+=neutral*(aged-.36h)*.075h;
     half3 tone=F1RoomMoodAt(world.xz,roomBox,roomMood);
     tone+=(corridorTone-1)*corridor*(1-F1InteriorRect(world.xz,roomBox));
     return max(c*tone,0);
 }

 // New actual wall/rib/arch blocks are not flat photocopied rubble.
 // Medium mineral weather and plain limestone grain, not another stone pattern
 // in every carved block; the existing actual geometry defines the joints.
 half3 F1DressedMasonry(float3 world,half3 n,half3 ink)
 {
     float3 loc=world-float3(_F1RemasterBounds.x,0,_F1RemasterBounds.y);
     half3 weights=abs(n);
     float2 uv=weights.y>max(weights.x,weights.z)?loc.xz:weights.x>weights.z?loc.zy:loc.xy;
     half inkLuma=dot(ink,half3(.27h,.54h,.19h));
     // In this existing RockTex, measured linear mineral luma is ~.10–.15
     // at P05–P95. Use that actual interval, not a wide .035–.29 interval
     // which flattened the grain to nearly the same grey on all stones.
     half3 grain=SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,uv*.45+inkLuma*float2(.21,.32)).rgb;
     half mineral=dot(grain,half3(.26h,.54h,.20h));
     half grainTone=.78h+.39h*smoothstep(.082h,.172h,mineral);
     // An irregular painted mineral wash across each stone, stable in world
     // space and softly shifted per actual block (no tiny nested mortar).
     float2 weatherUV=float2(dot(uv,float2(.47,.11)),dot(uv,float2(-.11,.47)))+inkLuma*float2(.33,.21);
     half3 weather=SAMPLE_TEXTURE2D(_StoneWeather,sampler_StoneWeather,weatherUV).rgb;
     half mottled=smoothstep(.22h,.82h,weather.b);
     half coarse=.72h+.49h*mottled;
     // Keep the author's variation, but soften the old unnaturally strong
     // checkerboard and put more variation INSIDE the actual individual blocks.
     half piece=saturate((inkLuma-.43h)*1.60h);
     half3 baseTone=lerp(half3(.285h,.244h,.185h),half3(.48h,.407h,.306h),piece);
     half3 roomMossPigment=0;half roomMoss=0;half roomPhoto=0;
     // Restrict the cool, weathered atlas palette to the eight rooms;
     // corridors and distant architectural materials retain their exact prior path.
     if(_F1InteriorMood>=0 && _F1InteriorMood<8)
     {
         half3 ancient=lerp(half3(.155h,.178h,.165h),half3(.42h,.44h,.395h),piece);
         if(_F1InteriorMood>5.5&&_F1InteriorMood<6.5)
             ancient=lerp(half3(.14h,.115h,.079h),half3(.39h,.32h,.22h),piece);
         baseTone=lerp(baseTone,ancient,F1InteriorRect(world.xz,_F1RemasterBounds));
         roomMoss=F1MossMap(world,n,roomMossPigment,roomPhoto);
         baseTone*=.55h+.68h*smoothstep(.055h,.32h,roomPhoto);
     }
     baseTone*=grainTone*coarse;
     baseTone*=lerp(half3(.90h,.94h,1.01h),half3(1.12h,1.04h,.88h),smoothstep(.20h,.82h,weather.r));
     half recess=1-smoothstep(.42h,.67h,inkLuma);
     baseTone*=1-recess*.25h;
     // Very sparse elongated damp runnels, only on near vertical faces.
     half damp=(1-smoothstep(.10,1.55,world.y))*(.36h+.64h*smoothstep(.34h,.80h,weather.b));
     if(weights.y<.62h)
     {
         half streak=SAMPLE_TEXTURE2D(_StoneWeather,sampler_StoneWeather,float2(uv.x*.74,uv.y*.13)+float2(.52,.18)).g;
         half runnel=smoothstep(.62h,.88h,streak)*(.24h+.76h*damp);
         baseTone*=lerp(half3(1,1,1),half3(.78h,.83h,.82h),runnel*.54h);
     }
     baseTone=lerp(baseTone,baseTone*half3(.67h,.78h,.78h),damp*.20h);
     half moss=damp*smoothstep(.65h,.87h,weather.g)*.16h;
     if(_F1InteriorMood>=0 && _F1InteriorMood<8)
     {
         half inside=F1InteriorRect(world.xz,_F1RemasterBounds);
         half patch=smoothstep(.40h,.72h,weather.g*.70h+weather.b*.30h);
         moss=max(moss,inside*patch*(.21h+.75h*damp)*(_F1InteriorMood>1.5&&_F1InteriorMood<3.5?.81h:.56h));
         baseTone*=lerp(1.0h,.64h+.36h*mottled,inside*.72h);
     }
     baseTone=lerp(baseTone,baseTone*lerp(half3(.68h,.83h,.42h),half3(.65h,.82h,.48h),F1InteriorRect(world.xz,_F1RemasterBounds)*step(0,_F1InteriorMood)),moss*lerp(1.0h,.30h,F1InteriorRect(world.xz,_F1RemasterBounds)*step(0,_F1InteriorMood)));
     if(_F1InteriorMood>=0&&_F1InteriorMood<8)
     {
         baseTone=lerp(baseTone,roomMossPigment,roomMoss*.98h);
     }
     // Actual angled chamfer planes get a readable soft chalk edge, not an
     // artificial white outline. Recesses retain the cool material bounce.
     half chamfer=smoothstep(.08h,.32h,1-max(weights.x,max(weights.y,weights.z)));
     half rake=saturate(dot(n,half3(-.44h,.79h,.43h)));
     baseTone+=chamfer*half3(.045h,.031h,.015h)*(.32h+.68h*rake);
     half warmth;
     half3 wallLight=F1SurfaceLight(world,n,CaveLanternPower(world,n),warmth);
     if(_F1InteriorMood>=0&&_F1InteriorMood<8&&(_F1InteriorMood<5.5||_F1InteriorMood>6.5))
         wallLight*=lerp(half3(.77h,.95h,1.16h),half3(1,1,1),saturate(warmth*.85h));
     half3 c=baseTone*wallLight;
     return max(c*F1RoomMood(world.xz),0);
 }
half3 GrottoHaze(half3 color, float3 p, float3 eye)
 {
     if(_OpenFirstFloor>.5) return color;
     float3 ray=p-eye;
     float len=length(ray);
     half back=smoothstep(7.0,53.0,len);
     half shaft=exp2(-dot((p.xz-float2(-10,25))*float2(.036,.048),
                           (p.xz-float2(-10,25))*float2(.036,.048)));
     half vertical=lerp(.72h,1.0h,smoothstep(-1.2,16.0,p.y));
     half3 mist=lerp(half3(.010h,.024h,.019h),half3(.105h,.44h,.32h),shaft*vertical);
     if(_CompositionStudy>.5){
        half opening=exp2(-dot((p.xz-float2(-9,38))*float2(.038,.031),(p.xz-float2(-9,38))*float2(.038,.031)));
        mist=lerp(half3(.007h,.018h,.029h),half3(.082h,.40h,.52h),opening*smoothstep(-5,14,p.y)*.92h);
        return lerp(color,mist,back*(.24h+opening*.43h));
     }
     return lerp(color,mist,back*(.26h+shaft*.30h));
 }
 half GrottoNoise(float2 uv)
 {
     float2 cell=floor(uv),f=frac(uv); f=f*f*(3-2*f);
     float4 a=frac(sin(float4(dot(cell,float2(37.21,71.7)),dot(cell+float2(1,0),float2(37.21,71.7)),
         dot(cell+float2(0,1),float2(37.21,71.7)),dot(cell+1,float2(37.21,71.7))))*4375.123);
     return lerp(lerp(a.x,a.y,f.x),lerp(a.z,a.w,f.x),f.y);
 }

 // One world-locked second layer, sampled once on tagged paving/stone. XY gently
 // varies the phase of ALL fine maps together; Z is broken seams and scuffed mineral.
 // No decal meshes, transparent passes, frame noise, or changes to interaction geometry.
 half3 ReadStoneWeatherScaled(float2 metres,float strength)
 {
    float2 coarse=float2(dot(metres,float2(.061,.035)),dot(metres,float2(-.031,.066)))+float2(.37,.23);
    return (SAMPLE_TEXTURE2D(_StoneWeather,sampler_StoneWeather,coarse).rgb-.5h)*strength;
 }
 half3 ReadStoneWeather(float2 metres)
 {
    return ReadStoneWeatherScaled(metres,_StoneWeatherStrength);
 }

 half3 StoneWeatherTint(half pigment,half biome)
 {
    half3 dirt=half3(.52h,.32h,.39h),scuff=half3(.27h,.33h,.25h); // damp cave
    if(biome>1.5h && biome<2.5h){dirt=half3(.30h,.40h,.55h);scuff=half3(.40h,.32h,.21h);} // warm mineral
    else if(biome>2.5h && biome<3.5h){dirt=half3(.50h,.45h,.39h);scuff=half3(.27h,.34h,.42h);} // cold ash
    else if(biome>3.5h){dirt=half3(.43h,.52h,.57h);scuff=half3(.39h,.31h,.25h);} // char
    return 1+max(pigment,0.0h)*2*scuff-max(-pigment,0.0h)*2*dirt;
 }

 struct Attributes { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Varyings {
    float4 positionHCS:SV_POSITION; half3 normalWS:TEXCOORD0; half4 color:COLOR; half fog:TEXCOORD1;
    float3 world:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO
 };
 Varyings vert(Attributes i) {
    Varyings o=(Varyings)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world=TransformObjectToWorld(i.positionOS.xyz);
    if(_OpenFirstFloor>.5 && i.color.a>.953h && i.color.a<.960h){
        float height=saturate((o.world.y-_OpenCaveCamp.y-.14)/.47);
        float time=_Time.y;
        o.world+=float3(.044*sin(time*7.5+height*5.1),.051*sin(time*6.9+o.world.x*6),.03*sin(time*8.3+height*7))*height;
    }
    o.positionHCS=TransformWorldToHClip(o.world); o.normalWS=TransformObjectToWorldNormal(i.normalOS);
    o.color=i.color; o.fog=ComputeFogFactor(o.positionHCS.z); return o;
 }
 half4 frag(Varyings i, FRONT_FACE_TYPE side:FRONT_FACE_SEMANTIC):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(side,1,-1);

    // Only FloodedCave emits these codes. The other three floors keep their original shading paths.
    half role=i.color.a;

    // Actual F1 masonry blocks (unique local role; all pre-existing .128
    // stones keep their own branch). Avoid running the old haze/material
    // calculations on this new opaque architecture.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && role>.1300h && role<.1318h)
    {
       half mask=F1InteriorMask(i.world,role);
       if(mask>.001h)
           return half4(F1DressedMasonry(i.world,n,i.color.rgb),1);
    }

    // Wet moss/algae on the first floor only. A compact opaque approximation
    // of a water film: muted green inclusions and grazing highlights, no
    // transparency layers or new lighting objects on mobile VR.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && role>.874h && role<.879h)
    {
       half3 V=normalize(GetWorldSpaceViewDir(i.world));
       half f=pow(1-saturate(dot(n,V)),3);
       half speck=GrottoNoise(i.world.xz*17.0+i.world.y*5.0);
       half inclusions=smoothstep(.35h,.72h,speck);
       half amber;
       half3 light=F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),amber);
       half fresnel=f*(.025h+.035h*inclusions);
       half reflection=pow(saturate(dot(reflect(-V,n),normalize(half3(.33h,.83h,.44h)))),24);
       half3 c=i.color.rgb*(.65h+speck*.62h)*light;
       c+=fresnel*half3(.16h,.22h,.14h)+reflection*half3(.24h,.30h,.22h)*.19h;
       return half4(c,1);
    }

    // Material for the locally grown roots. Directional bark ridges and
    // subtle cracks vary along the twisted mesh, never affect other floors.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>=0 && role>.879h && role<.882h)
    {
        half warmth;half3 key=F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),warmth);
        half grain=GrottoNoise(float2(i.world.y*2.4+i.world.z*.45,i.world.x*20.1+i.world.z*7.3));
        half groove=smoothstep(.30h,.75h,grain);
        half3 c=i.color.rgb*key*(.54h+.65h*groove);
        return half4(c+half3(.011h,.006h,.002h)*groove,1);
    }
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>5.5 && _F1InteriorMood<6.5 && role>.891h && role<.895h)
    {
        half warmth;half3 key=F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),warmth);
        half weave=sin(i.world.x*117.0)*sin(i.world.z*126.0+i.world.y*49.0);
        half grain=GrottoNoise(i.world.xz*11.7+i.world.y*5.0);
        return half4(i.color.rgb*key*(.80h+.13h*grain+.028h*weave),1);
    }
    // Small actual moss relief on the masonry, with the same photographed
    // moss texture as the contiguous shader colonies. Not used on another floor.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>=0 && role>.1335h && role<.1355h)
    {
        half3 moss; half stoneDetail;
        half patch=F1MossMap(i.world,n,moss,stoneDetail);
        half warmth;
        half3 key=F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),warmth);
                // Texture-cutout edges reveal the actual underlying stone. The
        // small meshes are an opaque moss volume without rectangular decals.
        half grain=GrottoNoise(i.world.xz*43.3+i.world.y*31.7);
        half feather=GrottoNoise(i.world.xz*16.1+i.world.y*13.9);
        half ragged=(grain*.63h+feather*.37h);
        clip(.83h-i.color.b+ragged*.38h-.17h);
        half3 velvet=lerp(half3(.041h,.078h,.021h),moss,.68h+.27h*patch);
        velvet*=.67h+.50h*ragged;
        return half4(velvet*key,1);
    }
    // Actual cage metal and warm glass surfaces of the wall-mounted lanterns.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>=0 && role>.1355h && role<.1375h)
    {
        half warmth;half3 key=F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),warmth);
        half rv=pow(saturate(dot(reflect(-normalize(GetWorldSpaceViewDir(i.world)),n),normalize(half3(.3h,.88h,.37h)))),20);
        return half4(i.color.rgb*key+rv*half3(.22h,.12h,.039h),1);
    }
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>=0 && role>.1375h && role<.1395h)
    {
        half flicker=.90h+.10h*sin(_Time.y*6.2+i.world.x*.86);
                half glassGrain=GrottoNoise(i.world.xz*26.0+i.world.y*12.7);
        half3 warmGlass=lerp(half3(.59h,.19h,.024h),i.color.rgb,.48h+.51h*glassGrain);
        return half4(warmGlass*(1.05h+.21h*flicker)+half3(.06h,.028h,.004h),1);
    }
    // Local trickle originating from the stone ledge in the stalactite hall.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>4.5 && _F1InteriorMood<5.5 && role>.780h && role<.782h)
    {
        float2 uv=float2(i.world.x+i.world.z*.41,i.world.y);
        half lateral=saturate(i.color.r),down=saturate(i.color.b);
        half stream=GrottoNoise(float2(uv.x*38.3,uv.y*1.72+_Time.y*4.3));
        half ripple=GrottoNoise(float2(uv.x*66.1,uv.y*6.92+_Time.y*5.9));
        half lace=smoothstep(.34h,.86h,stream*.67h+ripple*.33h);
        half edge=smoothstep(.0h,.15h,lateral)*(1-smoothstep(.85h,1.0h,lateral));
        clip(edge*(.56h+.44h*ripple)-.16h);
        half foam=smoothstep(.76h,1.0h,down)*smoothstep(.28h,.77h,ripple);
        half3 c=lerp(half3(.021h,.069h,.085h),half3(.47h,.72h,.74h),lace*lace*.76h+foam*.31h);
        return half4(c,1);
    }

    // F1 atlas hero fungi: rounded opaque caps and actual raised radial gills,
    // with subtle local bioluminescence rather than a flat cyan material.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>=0 && role>.882h && role<.886h)
    {
        half micro=GrottoNoise(i.world.xz*13.1+i.world.y*2.4);
        half3 pigment=i.color.rgb;
        half cool=saturate((pigment.g-pigment.r)*2.7h);
        half warmth;
        half3 lighting=F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),warmth);
        half3 c=pigment*lighting*(.79h+.25h*micro);
        c+=pigment*cool*(.10h+.27h*saturate(-n.y));
        half sheen=pow(saturate(dot(reflect(-normalize(GetWorldSpaceViewDir(i.world)),n),normalize(half3(.34h,.83h,.44h)))),25);
        c+=sheen*half3(.12h,.21h,.18h)*cool;
        return half4(c,1);
    }
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>5.5 && _F1InteriorMood<6.5 && role>.887h && role<.891h)
    {
        half warmth;half3 light=F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),warmth);
        half abrasion=GrottoNoise(i.world.xz*24+i.world.y*14);
        half reflection=pow(saturate(dot(reflect(-normalize(GetWorldSpaceViewDir(i.world)),n),normalize(half3(.4h,.83h,.37h)))),18);
        return half4(i.color.rgb*light*(.42h+.32h*abrasion)+reflection*half3(.22h,.16h,.08h),1);
    }

    // New F1-only decorative foliage, wood and small ordinary mushrooms preserve
    // their authored pigments. In the exact old material branch .866 belonged
    // to F2 and was not a near F1 role; this opt-in doesn't alter any old flora.
    if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && role>.860h && role<.871h)
    {
       half mask=F1InteriorMask(i.world,role);
       if(mask>.001h)
       {
           half3 pigment=i.color.rgb;
           half lum=dot(pigment,half3(.27h,.55h,.18h));
           half foliage=smoothstep(.025h,.13h,pigment.g-pigment.r);
           pigment=lerp(lum.xxx,pigment,.89h);
           // Ordinary fungi and wood remain their original amber/brown hue.
           // Green leaves shift toward living sage/olive, not radioactive lime.
           half leafLum=lum*.83h;
           half roomFoliage=F1InteriorRect(i.world.xz,_F1RemasterBounds)*step(0,_F1InteriorMood); half3 mossLeaf=lerp(leafLum.xxx,pigment*lerp(half3(.91h,.78h,.93h),half3(.81h,1.05h,.65h),roomFoliage),lerp(.82h,.91h,roomFoliage));
           pigment=lerp(pigment,mossLeaf,foliage);
           half amber;
           half3 c=pigment*F1SurfaceLight(i.world,n,CaveLanternPower(i.world,n),amber);
           half variation=GrottoNoise(i.world.xz*1.13+i.world.y*.66);
           c*=lerp(1.0h,.88h+variation*.23h,foliage);
           // Thin leaf bounce is neutral and delicate, never emissive green.
           c+=pigment*half3(.055h,.055h,.043h);
           half3 old=(i.color.rgb*.78h+half3(.027h,.041h,.023h))*half3(1.18h,1.08h,.73h);
           return half4(lerp(old,c*lerp(half3(1,1,1),F1RoomMood(i.world.xz),.55h),mask),1);
       }
    }

    // The garden's imported foliage, petals and weathered canvas share the
    // existing opaque batch. No alpha cards or new realtime lights per room.
    if(_AtlasFloor>1.5 && _AtlasFloor<2.5 && role>.860h && role<.871h)
    {
       half light=saturate(dot(n,half3(-.43h,.86h,.26h)));
       float2 ink=i.world.xz+float2(.39,.69)*i.world.y;
       half detail=GrottoNoise(ink*3.6);
       half veining=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,ink*.94).r;
       half3 shade=half3(.17h,.22h,.21h)+half3(.76h,.61h,.35h)*(.10h+light*.74h+detail*.28h);
       half3 pigment=i.color.rgb;
       half canopy=smoothstep(-.02h,.055h,pigment.g-pigment.r);
       pigment*=lerp(half3(.79h,.68h,.52h),half3(.26h,.47h,.34h),canopy);
       half lichen=.42h+detail*.32h+veining*1.32h;
       return half4(pigment*shade*lichen,1);
    }

    if(_AtlasFloor>2.5 && _AtlasFloor<3.5 && role>.904h && role<.910h)
    {
       float2 q=i.world.xz-_AtlasHall.xz;
       half fleck=GrottoNoise(q*15.0);
       half thread=.93h+.07h*cos(q.x*155)*cos(q.y*162);
       half mottling=.81h+fleck*.24h;
       float3 key=i.world-_AtlasHall.xyz-float3(2.4,1.9,-1.7);
       half warm=rcp(1+dot(key,key)*.18);
       return half4(i.color.rgb*mottling*thread*(.81h+warm*.43h),1);
    }
    if(_AtlasFloor>1.5 && role>.911h && role<.917h)
    {
       // Color and sediment are world-locked. They do not wash out the near geometry.
       float3 q=i.world-_AtlasOrigin.xyz;
       float az=atan2(q.x,q.z);
       float2 broad=float2(az*5.1,q.y*.082);
       half strata=GrottoNoise(broad+float2(.075*q.y,0));
       half folded=GrottoNoise(q.xz*.082+q.y*float2(.032,.096));
       half mineral=GrottoNoise(float2(az*32,q.y*.54)+folded*.75);
       half ribs=smoothstep(.12h,.84h,folded*.68h+strata*.46h);
       half rift=exp2(-pow((az-.25)*2.34,2)-pow((q.y-29)*.050,2));
       half farRim=exp2(-pow((az+.53)*1.95,2)-pow((q.y-43)*.048,2));
       half3 shade=half3(.023h,.034h,.051h), rock=half3(.115h,.17h,.24h), bright=half3(.25h,.46h,.63h);
       if(_AtlasFloor<2.5){
          // Warm breaches against a cool rock shelf. Use continuous coordinates
          // around the vault rather than a green band with an atan2 seam.
          float2 dir=q.xz*rsqrt(max(.1,dot(q.xz,q.xz)));
          // A receding, mineral cliff face and oblique grotto opening. A
          // second frequency breaks the old broad vertical bands at eye level.
          float2 cliffUV=dir*24.9+float2(.091,-.082)*q.y;
          half ledge=GrottoNoise(cliffUV*.39);
          half chasm=GrottoNoise(cliffUV*1.87+folded*.8);
          half crag=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,cliffUV*.48).r;
          half ridge=ledge*.39h+chasm*.16h+folded*.25h+crag*.32h;
          half opening=smoothstep(.40h,.78h,ridge);
          half horizon=smoothstep(-16,18,q.y+ledge*8.0);
          half roof=1-smoothstep(34,64,q.y);
          half rimLight=horizon*(.18h+opening*.78h)*roof;
          half3 depth=lerp(half3(.013h,.026h,.041h),half3(.042h,.092h,.102h),horizon);
          half3 mist=lerp(half3(.13h,.227h,.241h),half3(.75h,.55h,.23h),smoothstep(.67h,.95h,opening));
          return half4(lerp(depth*(.48h+ridge*.95h),mist,rimLight)*(.64h+crag*.81h),1);
       }
       else if(_AtlasFloor>3.5){shade=half3(.037h,.027h,.041h);rock=half3(.111h,.065h,.061h);bright=half3(.38h,.19h,.12h);}
       half3 output=lerp(shade,rock,ribs*.85h)+bright*(rift*.53h+farRim*.34h)*(.58h+strata*.42h);
       output*=.66h+.34h*mineral+.13h*strata;
       return half4(output,1);
    }
    float3 toCamp=_OpenCaveCamp.xyz+float3(0,.33,0)-i.world;
    half campPower=0;
    if(_OpenFirstFloor>.5&&_OpenCaveCamp.w>.5)
       campPower=(.93h+.07h*sin(_Time.y*7.25)+.035h*sin(_Time.y*11.1))
          *rcp(1+dot(toCamp,toCamp)*1.25)*(1-smoothstep(1.1,4.6,length(toCamp)));
    if(_OpenFirstFloor>.5 && role>.953h && role<.960h){
       half ember=.94h+.09h*sin(i.world.y*13+_Time.y*7.3);
       return half4(i.color.rgb*ember,1);
    }
    if(_OpenFirstFloor>.5 && role>.961h && role<.969h){
       half bark=GrottoNoise((i.world.xz-_OpenCaveCamp.xz)*float2(21,43));
       return half4(i.color.rgb*(.57h+bark*.40h)+campPower*half3(.20h,.073h,.020h),1);
    }

    if(_GrottoActive > .5 && (role < .135h || (role>.70h && role<.805h) || (role>.922h && role<.947h)))
    {
      float3 p=i.world-_GrottoShore.xyz, eye=GetCameraPositionWS()-_GrottoShore.xyz;
      float3 v=normalize(eye-p);
      const half3 keyDir=half3(-.42h,.67h,.46h);

      float3 seam=p-float3(-4.55,.65,2.85);
      float3 seam2=p-float3(-5.39,.01,10.65);
      float3 seam3=p-float3(-9.68,.45,18.22);
      half lamp=rcp(1+dot(seam,seam)*.65)*.78h+rcp(1+dot(seam2,seam2)*.49)*.89h+rcp(1+dot(seam3,seam3)*.43)*.68h;
      float3 gap=p-float3(-9,13,36);
      half basin=exp2(-dot(gap*float3(.055,.071,.039),gap*float3(.055,.071,.039))*1.42);
      half3 amber=half3(1,.46,.095);
      half3 ice=half3(.18,.72,.91);
      float3 farPoint=p-float3(-.95,3.59,42.15);
      half farLamp=rcp(1+dot(farPoint,farPoint)*.38)*2.08h;

      half window=smoothstep(-11,-5,p.z)*(1-smoothstep(8,14,abs(p.x)));
      if(role>.922h)
      {
          half h=i.color.b;
          half gills=smoothstep(.40h,.68h,h)*(1.0h-smoothstep(.83h,.99h,h));
          half cap=smoothstep(.60h,.83h,h);
          half radial=atan2(n.x,n.z)*13.0h;
          half striation=.7h+.3h*cos(radial+p.y*.5);
          half speck=GrottoNoise(p.xz*15+p.y*.4);
          half3 stem=half3(.063h,.128h,.075h)*(.6h+.4h*saturate(dot(n,keyDir)));
          half3 cool=lerp(half3(.034h,.92h,.69h),half3(.34h,.89h,.44h),i.color.r);
          half3 c=lerp(stem,half3(.034h,.16h,.157h)*(.54h+speck*.52h),cap)
                    +cool*gills*i.color.g*striation*(.38h+.54h*saturate(-n.y))
                                     +cool*cap*smoothstep(.82h,.98h,speck)*.18h;
          if(_CompositionStudy>.5)c+=cool*(pow(1-saturate(dot(n,v)),3)*.093h+gills*.04h);
          return half4(GrottoHaze(c,p,eye),1);
      }
      if(role>.75h)
      {
          float u=.83*p.x+.56*p.z, y=p.y, t=_Time.y;
          half streams=GrottoNoise(float2(u*7.2,y*.35+t*4.8));
          half turbulence=GrottoNoise(float2(u*2.5-p.y*.09,y*.86+t*6.6));
          half lace=smoothstep(.48h,.86h,streams*turbulence+.23h);
          half impact=(1-smoothstep(-1.25h,1.7h,y));
          half3 c=lerp(half3(.024h,.101h,.089h),half3(.61h,.88h,.74h),lace*.45h+impact*.42h);
          c+=half3(.14h,.29h,.23h)*smoothstep(.67h,.96h,streams)*.55h;
          if(_CompositionStudy>.5){
             half ribbons=GrottoNoise(float2(u*17.7+t*.043+sin(y*.51+t*.45)*.12,y*.63+t*5.8));
             half air=GrottoNoise(float2(u*7.3,y*.53+t*5.7));
             half veil=smoothstep(.36h,.80h,ribbons*.71h+air*.48h);
             half foam=impact*smoothstep(.25h,.73h,air*.61h+ribbons*.48h);
             half fracture=GrottoNoise(float2(u*8.3+air*.73,y*.81+t*4.22));
             c=half3(.058h,.151h,.173h)+half3(.18h,.34h,.39h)*veil*(.55h+.45h*fracture)
                 +half3(.46h,.66h,.64h)*foam;
             c*=lerp(.70h,1.0h,1-smoothstep(-.8h,9.9h,y));
          }
          return half4(GrottoHaze(c,p,eye),1);
      }
      if(role>.70h)
      {
          float t=_Time.y;
          float2 q=p.xz;
          float drift=GrottoNoise(q*.66)*3.1; float2 waves=float2(sin(dot(q,float2(2.6,1.15))-t*1.71+drift),sin(dot(q,float2(-1.8,3.2))+t*1.13-drift));
          float3 wn=normalize(float3(waves.x*.077+waves.y*.018,1,waves.y*.065));
          half fresnel=pow(1-saturate(dot(wn,v)),4);
          half shimmer=GrottoNoise(q*4.2+t*.45)*GrottoNoise(q*9.1-t*.63); half reflected=pow(saturate(dot(reflect(-v,wn),normalize(half3(.20h,.25h,.76h)))),16)*(.24h+shimmer*.76h);
          half2 wake=(q-(_CompositionStudy>.5?float2(8.2,20.12):float2(8.65,22.66)))*half2(.38h,.75h);
          half contact=1-smoothstep(.19h,1.55h,length(wake));
          half wakeBands=GrottoNoise(q*3.1+t*.95)*(sin(length(wake)*29-t*4.0)*.24h+.76h);
          half3 shallows=half3(.013h,.099h,.087h);
          half3 depth=half3(.007h,.036h,.041h);
          half shore=1-smoothstep(.5,8.0,p.z);
          if(p.y>-.45)shore=.73h;
          half3 c=lerp(depth,shallows,shore)+fresnel*half3(.039h,.13h,.134h)
                    +reflected*half3(.188h,.41h,.37h)
                    +contact*smoothstep(.18h,.74h,wakeBands)*half3(.28h,.58h,.46h);
          if(_CompositionStudy>.5){
             float2 traces=float2(q.x+.23*sin(q.y*4+t*1.3),q.y);
             half glow=exp2(-abs(traces.x+4.8)*1.8-abs(traces.y-6.7)*.21);
             half ripple=saturate(.42h+waves.x*.34h+waves.y*.24h);
             half reflection=exp2(-abs(traces.x-8.8)*.60-abs(traces.y-15)*.093);
             half breath=GrottoNoise(q*1.6+waves*.45);
             half glint=smoothstep(.58h,.88h,GrottoNoise(q*float2(10.8,13.2)+waves*.31));
             c=half3(.005h,.027h,.032h)+ice*(.03h+basin*.09h+fresnel*.11h)*(.36h+.64h*breath)
                  + reflection*ripple*ripple*ice*.34h + glow*ripple*ripple*amber*.42h
                  + glint*ripple*(.03h+.12h*reflection)*ice
                  + contact*smoothstep(.32h,.73h,wakeBands)*half3(.25h,.49h,.49h);
          }
          if(role>.740h && role<.749h){
              half aerated=smoothstep(.22h,.68h,GrottoNoise(q*float2(7.5,10.6)+float2(t*.3,t*.68)));
              c=lerp(c,half3(.37h,.63h,.57h),smoothstep(.0h,.33h,i.color.b)*aerated*.79h);
          }
          if(_OpenFirstFloor>.5)c+=amber*CaveLanternPower(i.world,wn)*(.15h+.33h*reflected+fresnel*.14h);
          if(_F1InteriorRemaster>.5 && _AtlasFloor<1.5 && _F1InteriorMood>=0 &&
             abs(i.world.y)<.6 && role>.729h && role<.749h)
          {
              half inside=F1InteriorRect(i.world.xz,_F1RemasterBounds);
              float2 local=i.world.xz-_F1RemasterBounds.xy;
              half tonal=GrottoNoise(local*.53+waves*.08);
              half wakes=sin(local.y*11.4+sin(local.x*3.2)*.7-t*.85);
              half detail=GrottoNoise(local*float2(3.8,11.6)+float2(t*.12,t*.25));
              half glint=smoothstep(.79h,.98h,detail*.68h+wakes*.18h+.15h);
              half3 deep=lerp(half3(.004h,.018h,.022h),half3(.015h,.070h,.067h),tonal*.74h);
              half shaft=F1SunPool(i.world);
              half localLamp=CaveLanternPower(i.world,wn);
              half3 light=half3(.105h,.23h,.27h)*glint*(.20h+.80h*fresnel)+
                  half3(.92h,.56h,.15h)*localLamp*(.18h+.60h*glint);
              half3 water=deep+half3(.050h,.13h,.14h)*fresnel+light+
                  half3(.29h,.43h,.40h)*shaft*(.08h+.19h*glint);
              // Narrow distorted reflected streak, softly broken by the waves,
              // aligned to the old shaft/cascade instead of painting a solid white lake.
              half strip=exp2(-abs(local.x+_F1RemasterBounds.z*.50+waves.x*.11)*2.20);
              half bands=smoothstep(.23h,.78h,.49h+.42h*sin(local.y*10.1+waves.y*.9-t*.78));
              water+=half3(.13h,.28h,.29h)*strip*bands*(.30h+.45h*fresnel);
              c=lerp(c,water,inside);
          }
          return half4(GrottoHaze(c,p,eye),1);
      }
      if(_OpenFirstFloor>.5 && role>.108h && role<.114h){
          // Only the distant stone vault: use large-scale silhouettes rather
          // than repeating a near-camera ground texture across the horizon.
          half bed=GrottoNoise(p.xz*.050+float2(p.y*.089,-p.y*.056));
          half feather=GrottoNoise(p.xz*.092-p.y*.072);
          half dim=smoothstep(1,24,p.y);
          half sideGlow=saturate((.52h+.48h*normalize(p+float3(.001,.001,.001)).z));
          half reach=GrottoNoise(float2(atan2(p.x,p.z)*2.95,p.y*.037));
          half opening=smoothstep(.30h,.82h,reach*.63h+sideGlow*.32h)*smoothstep(-5,12,p.y);
          half strata=.56h + .44h*smoothstep(.22h,.72h,GrottoNoise(p.xz*.064+p.y*.19));
          half3 farColor=lerp(half3(.009h,.024h,.032h),half3(.053h,.27h,.32h),opening*strata);
          farColor*=lerp(.80h,1.04h,dim)*(.68h+bed*.34h+feather*.29h);
          // Keep the wet horizon; darken only distant stone high over the open first-floor basin.
          half upperVault=smoothstep(12.0,28.0,p.y)*smoothstep(27.0,53.0,length(p.xz-eye.xz));
          half rockGrain=smoothstep(.22h,.76h,bed*.63h+feather*.37h);
          half3 roofStone=lerp(half3(.011h,.019h,.022h),half3(.030h,.047h,.047h),rockGrain);
          farColor=lerp(farColor,roofStone,upperVault*.70h);
          return half4(GrottoHaze(farColor,p,eye),1);
      }
      half masonry=step(.126h,role);
      if(_OpenFirstFloor>.5 || p.z>-10.20 || masonry>.5h)
      {
          half isFloor=step(.82h,abs(n.y))*(1-masonry)*step(-5.8,p.z)*step(p.z,1.0)*step(-.48,p.y)*step(p.y,.48);
          bool isOpenCavePaving=_OpenFirstFloor>.5 && role>.116h && role<.124h;
          if(isOpenCavePaving)isFloor=1;
          float2 axis=abs(n.x)>abs(n.z)?float2(-p.z,p.y):p.xy;
          half remaster=F1InteriorMask(i.world,role);
           float4 pavingRoomBox=_F1RemasterBounds;
           float pavingRoomMood=_F1InteriorMood;
           half pavingCorridor=0,pavingEdge=0,pavingCamp=0,pavingTraffic=0;
           half3 pavingTone=half3(1,1,1);
           if(isOpenCavePaving && _AtlasFloor<1.5 && _F1PavingContextEnabled>.5)
           {
               pavingCorridor=ResolveF1PavingCorridor(i.world.xz,pavingRoomBox,pavingRoomMood,pavingEdge,pavingTone,pavingCamp,pavingTraffic);
               if(pavingCorridor>0)
               {
                   half vertical=smoothstep(-.25,-.06,i.world.y)*(1-smoothstep(4.50,4.75,i.world.y));
                   remaster=max(remaster,max(pavingCorridor,F1InteriorRect(i.world.xz,pavingRoomBox))*vertical);
               }
           }
           float2 uv=isFloor>.5h?p.xz*.68:axis*.42;
          // Existing cobblestone atlas has about seven stones per tile. Scale
          // .31 repeat/metre gives ~46 cm blocks instead of the old ~21 cm.
          // All maps share identical remap to preserve actual mortar normals.
          if(remaster>.001h)
          {
             float2 floorUV=float2(dot(p.xz,float2(.994,-.109)),dot(p.xz,float2(.109,.994)))*.31;
             uv=lerp(uv,isFloor>.5h?floorUV:axis*.28,remaster);
          }
          half3 weatherTint=1;
          half f1Patina=.5h;
          bool caveWall=_OpenFirstFloor>.5 && role>.125h && role<.131h; // authored .128 masonry
          if((_StoneWeatherStrength>0 || remaster>.001h) && (isOpenCavePaving || caveWall))
          {
             half3 weather=ReadStoneWeatherScaled(isOpenCavePaving?p.xz:axis,remaster>.001h?max(_StoneWeatherStrength,remaster*.64h):_StoneWeatherStrength);
             float2 shift=isOpenCavePaving?float2(.70,.70):float2(.52,.22);
             weatherTint=StoneWeatherTint(weather.z,1);
             if(remaster>.001h)
             {
                 float2 f1Shift=isOpenCavePaving?float2(.44,.44):float2(.37,.24);
                 shift=lerp(shift,f1Shift,remaster);
                 half3 chalkTint=lerp(half3(.86h,.88h,.84h),half3(1.13h,1.10h,1.04h),saturate(.5h+weather.z*1.50h));
                 weatherTint=lerp(weatherTint,chalkTint,remaster);
                 f1Patina=saturate(.5h+weather.z*1.55h);
             }
             uv+=weather.xy*shift;
          }
          half3 albedo;half3 normalTex;half3 arm;
          if(isFloor>.5h)
          {
             albedo=SAMPLE_TEXTURE2D(_GrottoFloor,sampler_GrottoFloor,uv).rgb;
             normalTex=SAMPLE_TEXTURE2D(_GrottoFloorNormal,sampler_GrottoFloorNormal,uv).rgb;
             arm=SAMPLE_TEXTURE2D(_GrottoFloorArm,sampler_GrottoFloorArm,uv).rgb;
             if(isOpenCavePaving && _StarterFloorMossBounds.w>0.0)
             {
                // The baked chunk can include nearby passage triangles. Fade inside the room boundary.
                float2 roomXZ=i.world.xz-_StarterFloorMossBounds.xy;
                float2 inset=_StarterFloorMossBounds.zw-abs(roomXZ);
                half edge=smoothstep(.35,1.05,min(inset.x,inset.y));
                half patches=smoothstep(.34h,.70h,GrottoNoise(roomXZ*float2(.28,.34)+float2(5.3,17.1)));
                float2 mossUV=float2(dot(roomXZ,float2(.072,-.046)),dot(roomXZ,float2(.046,.072)))+float2(.37,.21);
                half3 moss=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,mossUV).rgb;
                albedo=lerp(albedo,moss,edge*patches*.26h*lerp(1.0h,.76h,remaster)*(1-pavingTraffic*.90h));
             }
          }
          else if(masonry>.5h)
          {
             albedo=SAMPLE_TEXTURE2D(_GrottoWall,sampler_GrottoWall,uv).rgb;
             normalTex=SAMPLE_TEXTURE2D(_GrottoWallNormal,sampler_GrottoWallNormal,uv).rgb;
             arm=SAMPLE_TEXTURE2D(_GrottoWallArm,sampler_GrottoWallArm,uv).rgb;
             half mistMoss=saturate(.98h-p.y*.19h + (GrottoNoise(p.xz*.87+p.y*.28)-.50h)*1.49h);
             half3 mossRock=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,uv*.81).rgb;
             half colonized=mistMoss*smoothstep(.19h,.69h,mossRock.g*2.7h+arm.r*.077h);
             half3 legacyMoss=lerp(albedo*.37h,mossRock*half3(.88h,1.36h,.62h),.79h);
             if(remaster>.001h)
             {
                 half3 stoneMoss=lerp(albedo*.63h,mossRock*half3(.90h,1.03h,.72h),.42h);
                 albedo=lerp(albedo,lerp(legacyMoss,stoneMoss,remaster),colonized*lerp(1.0h,.31h,remaster));
             }
             else albedo=lerp(albedo,legacyMoss,colonized);
          }
          else
          {
             half3 nn=abs(n);
             // Keep the rock's original world UV projection. Interpolating
             // tiling with a spatial mask stretched the texture into a band
             // on the edge crest; only blend its material response.
             float2 rockUV=nn.y>max(nn.x,nn.z)?p.xz*.66:axis*.66;
             albedo=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,rockUV).rgb;
             normalTex=half3(.5h,.5h,1);arm=half3(.83h,.63h,0);
          }
          albedo*=weatherTint;
          half3 f1Color=0;
          if(remaster>.001h)
          {
             half3 correctedNormal=n;
             half3 correctedArm=arm;
             if(isFloor>.5h || masonry>.5h)
             {
                 // Source JPEG normal maps encode flat texels around RG 155/154 (floor)
                 // or 163/162 (wall), not 128/128. Decode calibrated neutral, preserving
                 // the actual embossed mortar and using the world projection's basis.
                 half2 centre=isFloor>.5h?half2(.609h,.605h):half2(.639h,.636h);
                 half2 bump=(normalTex.xy-centre)*2.44h;
                 half3 axisU=isFloor>.5h?half3(.994h,0,-.109h):(abs(n.x)>abs(n.z)?half3(0,0,-1):half3(1,0,0));
                 half3 axisV=isFloor>.5h?half3(.109h,0,.994h):half3(0,1,0);
                 axisU=normalize(axisU-n*dot(axisU,n));
                 axisV=normalize(axisV-n*dot(axisV,n));
                 correctedNormal=normalize(n+(axisU*bump.x+axisV*bump.y)*1.03h);
                 if(isFloor>.5h)
                 {
                     half mortarRough=smoothstep(.69h,.84h,arm.g);
                     half dark=1-smoothstep(.075h,.24h,dot(albedo,half3(.26h,.55h,.19h)));
                     correctedArm.r=1-mortarRough*(.36h+.34h*dark);
                 }
             }
             half3 v1=normalize(eye-p);
             half3 sunDir=half3(-.44h,.79h,.43h);
             half wet1=pow(saturate(dot(reflect(-v1,correctedNormal),sunDir)),lerp(28.0h,9.0h,arm.g));
             f1Color=F1InteriorMineral(i.world,albedo,correctedNormal,correctedArm,i.color.rgb,isFloor,masonry,f1Patina,
                                     CaveLanternPower(i.world,correctedNormal),wet1,
                                      pavingRoomBox,pavingRoomMood,pavingCorridor,pavingEdge,pavingTone,pavingCamp,pavingTraffic);
             if(remaster>.998h)return half4(f1Color,1);
          }
          half3 t=normalize(abs(n.y)>.82h||abs(n.z)>abs(n.x)?cross(half3(0,1,.001h),n)+half3(.001h,0,0):cross(n,half3(0,1,0)));
          if(isFloor>.5h)t=normalize(half3(1,0,0)-dot(half3(1,0,0),n)*n);
          half3 b=normalize(cross(n,t));
          half3 bumped=normalize(n+(t*(normalTex.x*2-1)+b*(normalTex.y*2-1))*.62h);
          float3 key0=p-float3(-4.3,2.1,1.25);
          float3 key1=p-float3(5.1,2.1,2.75);
          half focus=rcp(1+dot(key0,key0)*.21)*1.19h+rcp(1+dot(key1,key1)*.15)*.84h;
          half key=.27h+.70h*saturate(dot(bumped,keyDir));
          half green=saturate((albedo.g-albedo.r*.82h)*10.6h);
          half3 baseColor=albedo*(.54h+.46h*arm.r)*lerp(half3(.91h,.99h,.69h),half3(.67h,1.39h,.56h),green);
          half wet=pow(saturate(dot(reflect(-v,bumped),keyDir)),lerp(34.0h,8.0h,arm.g));
          half3 tint=lerp(half3(.73h,.91h,.92h),half3(.49h,1.07h,1.02h),saturate(focus+.18h));
          half3 c=baseColor*key*tint*(.75h+focus*1.05h)
                  +half3(.06h,.21h,.18h)*wet*(.4h+focus)*lerp(.34h,.89h,isFloor);
          half nearAmber=0;
          if(_CompositionStudy>.5){
             half rake=saturate(dot(bumped,normalize(half3(-.59h,.51h,.62h))));
             half localFace=.26h+.74h*saturate(dot(bumped,normalize(-seam2+float3(0,.01,0))));
             half rim=saturate(dot(bumped,normalize(half3(.27h,.69h,.66h))));
             c=baseColor*(half3(.35h,.46h,.55h)*(.40h+rake*.77h)+ice*(basin*.81h+rim*.12h)
                  +amber*(lamp*(.49h+localFace*1.12h)+farLamp*.86h));
             if(_OpenFirstFloor>.5){
                float2 lightMaze=float2(p.x+2.4*sin(p.z*.23),p.z+.75*cos(p.x*.16));
                half mistBounce=.43h+.27h*GrottoNoise(lightMaze*.10);
                c+=baseColor*ice*mistBounce*(.24h+rim*.42h);
                half coolFace=(1-isFloor)*smoothstep(10,48,length(p.xz));
                c+=baseColor*ice*coolFace*(.27h+.55h*rim);
                c+=wet*ice*(.05h+mistBounce*.17h);
                nearAmber=CaveLanternPower(i.world,bumped);
                c+=amber*nearAmber*(baseColor*2.00h+(.11h+wet*.28h)*lerp(.46h,1.0h,isFloor));
             }
             c+=wet*(ice*(.04h+basin*.21h)+amber*lamp*.15h);
          }
          c+=baseColor*half3(1.43h,.71h,.29h)*campPower*(.36h+.98h*saturate(dot(bumped,normalize(toCamp+float3(0,.001,0)))));
          if(masonry>.5h)c*=i.color.rgb;
          if(masonry<.5h && isFloor<.5h){half flank=GrottoNoise(p.xz*.31+p.y*.33); c*=lerp(.48h,.91h,flank)*lerp(.18h,.91h,(1-smoothstep(7,38,p.y)));}
          if(remaster>.001h)c=lerp(c,f1Color,remaster);
          return half4(GrottoHaze(c,p,eye),1);
      }
    }


    // Atlas: the same material response on four floors; location and light direction
    // (not a uniform grading pass) set the atmosphere. All math is stereo safe.
    if(_AtlasFloor > .5 && ((role<.85h && (role>.09h || _AtlasFloor<1.5)) || role>.95h))
    {
       const half3 luma=half3(.27h,.56h,.17h);
       float3 p=i.world, eye=GetCameraPositionWS();
       float dist=length(p-eye);
       float3 v=normalize(eye-p);
       half f=_AtlasFloor;
       half3 warm=half3(1.00h,.54h,.19h), cold=half3(.29h,.64h,.91h), fog=half3(.038h,.105h,.139h);
       if(f<1.5h){warm=half3(.96h,.57h,.23h);cold=half3(.22h,.66h,.68h);fog=half3(.019h,.084h,.090h);}
       else if(f<2.5h){warm=half3(1.00h,.84h,.37h);cold=half3(.37h,.58h,.48h);fog=half3(.079h,.113h,.081h);}
       else if(f>3.5h){warm=half3(1.00h,.37h,.13h);cold=half3(.43h,.40h,.55h);fog=half3(.144h,.055h,.029h);}
       float3 dx=_AtlasA.xyz-p,dy=_AtlasB.xyz-p,dz=_AtlasC.xyz-p;
       half a=rcp(1+dot(dx,dx)*.078)*saturate(dot(n,normalize(dx+float3(0,.01,0)))*.61h+.39h);
       half b=rcp(1+dot(dy,dy)*.032)*saturate(dot(n,normalize(dy+float3(0,.01,0)))*.56h+.44h);
       half d=rcp(1+dot(dz,dz)*.096)*saturate(dot(n,normalize(dz+float3(0,.01,0)))*.64h+.36h);
       half3 overhead=(f>3.5h ? normalize(half3(-.30h,-.52h,.69h)) : normalize(half3(-.29h,.79h,.49h)));
       half rake=.18h+.71h*saturate(dot(n,overhead));
       half cavern=1.0h-exp2(-max(0,dist-11)*.017);
       float3 location=p-_AtlasOrigin.xyz;
       float3 hall=p-_AtlasHall.xyz;
       float veilRadius = length(float2(location.x*.023, (location.y-8)*.024));
       half lightVeil=exp2(-veilRadius*veilRadius)*cavern;
       if(role>.831h&&role<.846h)
       {
          half ember=.92h+.08h*sin(_Time.y*4.9+p.x*13);
          return half4(lerp(i.color.rgb*ember,fog,cavern*.48h),1);
       }
       half3 nn=abs(n);
       float2 side=nn.x>nn.z?p.zy:p.xy;
       float2 uv=nn.y>max(nn.x,nn.z)?p.xz:side;
       half3 c;
       if(role>.61h&&role<.701h)
       {
          float2 q=p.xz;
          float t=_Time.y;
          half grain=GrottoNoise(q*4.3+t*.14);
          float2 waves=float2(sin(dot(q,float2(1.8,1.1))+t*.83+grain*1.8),sin(dot(q,float2(-2.0,1.2))-t*.69));
          half3 wn=normalize(half3(waves.x*.09h,1,waves.y*.08h));
          half fresnel=pow(1-saturate(dot(v,wn)),4);
          half spark=pow(saturate(dot(reflect(-v,wn),overhead)),22);
          half3 pigment=i.color.rgb;
          if(role>.641h&&role<.652h)pigment.b=.33h;
          c=pigment*.44h+cold*(fresnel*.22h+spark*.39h*grain)+warm*grain*(a*.38h+d*.15h);
          if(role>.641h&&role<.652h){
              half froth=smoothstep(.18h,.71h,GrottoNoise(q*float2(10.3,15.2)+float2(t*1.12,-t*.36)));
              c=lerp(c,half3(.44h,.62h,.47h),froth*smoothstep(.0h,.24h,i.color.b)*.67h);
          }
       }
       else
       {
          half paving=(role>.820h&&role<.828h)?1:0;
          half masonry=(role>.809h&&role<.820h)||role>.95h?1:0;
          half3 albedo;
          half3 lifted=n,weatherTint=1;
          float2 shift=0;
          // .816/.823 are authored masonry/paving. The legacy >.95 stone-like
          // prop role, water, emitters, foliage, cloth and sky keep their old shading.
          if(_StoneWeatherStrength>0 && f>1.5h && role>.809h && role<.828h)
          {
             half3 weather=ReadStoneWeather(uv);
             shift=weather.xy*(paving>.5h?float2(.48,.48):float2(.52,.22));
             weatherTint=StoneWeatherTint(weather.z,f);
          }
          if(paving>.5h){
             albedo=SAMPLE_TEXTURE2D(_GrottoFloor,sampler_GrottoFloor,uv*.43+shift).rgb;
             half2 bump=SAMPLE_TEXTURE2D(_GrottoFloorNormal,sampler_GrottoFloorNormal,uv*.43+shift).xy*2-1;
             lifted=normalize(n+half3(bump.x,0,bump.y)*.37h);
          }else if(masonry>.5h&&f>1.5h){
             albedo=SAMPLE_TEXTURE2D(_GrottoWall,sampler_GrottoWall,uv*.38+shift).rgb;
             half2 bump=SAMPLE_TEXTURE2D(_GrottoWallNormal,sampler_GrottoWallNormal,uv*.38+shift).xy*2-1;
             half3 tangent=normalize(cross(half3(0,.999h,.026h),n)+half3(.002h,0,0));
             lifted=normalize(n+(tangent*bump.x+cross(n,tangent)*bump.y)*.38h);
          }else{
             albedo=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,uv*.52).rgb;
          }
          albedo*=weatherTint;
          half grain=dot(albedo,luma);
          half aged=lerp(.36h+grain*2.38h,1.02h,saturate((dist-12)*.012h));
          half3 body=lerp(i.color.rgb*aged,albedo*i.color.rgb*2.35h,max(paving,masonry)*.65h);
          half steep=.36h+.58h*saturate(dot(lifted,overhead));
          half wet=pow(saturate(dot(reflect(-v,lifted),overhead)),18);
          half3 materialLight=half3(.41h,.46h,.47h)+cold*(.26h+rake*.37h+b*1.05h)+warm*(a*1.18h+d*1.08h);
          if(f>1.5h&&f<2.5h) materialLight=half3(.21h,.245h,.29h)+cold*(.18h+rake*.28h+b*.71h)+warm*(a*1.19h+d*.74h);
          else if(f>2.5h&&f<3.5h) materialLight=half3(.235h,.29h,.40h)+cold*(.16h+rake*.44h+b*.79h)+warm*(a*.88h+d*.53h);
          else if(f>3.5h) materialLight=half3(.255h,.230h,.263h)+cold*(.18h+rake*.45h+b*.62h)+warm*(a*1.25h+d*.74h);
          c=body*steep*materialLight+wet*lerp(.047h,.19h,paving)*(cold*.58h+warm*(a+d));
          if(f>1.5h && f<2.5h){
             float2 sun=float2((hall.x+hall.y*.49+1.6)*.29,(hall.z-1.25)*.22);
             half sunspot=exp2(-dot(sun,sun)*1.2)*(.39h+.61h*saturate(lifted.y));
             half weather=GrottoNoise(uv*1.9);
             // The authored ruin grid has a 20 m pitch. Illuminate the edges
             // of the paving and pick out the gaps between leaves on the walls.
             float2 gardenUV=hall.xz+float2(.512,-.207)*hall.y;
             float2 gardenCell=frac(gardenUV*.05+.5)*20-10;
             float2 gap=(gardenCell-float2(1.33,-.88))*float2(.29,.345);
             half beam=exp2(-dot(gap,gap));
             half leaves=GrottoNoise(gardenUV*.83+GrottoNoise(gardenUV*.35)*.52);
             half brokenLight=smoothstep(.33h,.69h,leaves*.85h+weather*.15h);
             half facingSun=.20h+.80h*saturate(dot(lifted,half3(-.45h,.87h,.20h)));
             half amber=(.14h+beam*.82h)*(.28h+brokenLight*1.37h)*facingSun;
             // Cool pockets of moss collect in shaded paving, not grass
             // silhouettes along the mandrake route.
             half moss=smoothstep(.52h,.84h,leaves*.70h+weather*.30h)*(1-beam);
             c=lerp(c,c*half3(.42h,.70h,.28h),moss*(.73h+.22h*paving));
             c+=body*half3(1.00h,.73h,.29h)*amber;
             // The entrance's eight-point sun is inlaid in its existing
             // stones, not a raised disc, another portal, or a floating decal.
             float2 court=hall.xz+float2(40,40);
             float rr=dot(court,court);
             if(paving>.5h && rr<6.1 && abs(hall.y)<.25){
                float rad=sqrt(max(rr,.0001));
                float2 d8=abs(court/rad);
                float spoke=max(max(d8.x,d8.y),(d8.x+d8.y)*.707107);
                half band=1-smoothstep(.021,.044,min(abs(rad-2.28),abs(rad-2.04)));
                half star=1-smoothstep(.02,.056,abs(rad-(.47+1.42*pow(spoke,43.0))));
                half brass=max(star,band)*(.47h+.51h*weather);
                half rim=smoothstep(2.02,2.08,rad)*(1-smoothstep(2.26,2.32,rad));
                c=lerp(c,c*half3(.29h,.53h,.55h),rim);
                c=lerp(c,c*half3(1.31h,.88h,.25h)+half3(.22h,.109h,.019h),brass);
             }
             c+=body*half3(1.00h,.76h,.30h)*sunspot*(.50h+weather*.85h);
             c+=body*half3(.28h,.20h,.065h)*sunspot*saturate(lifted.y);
             float along=(hall.x-1.27*hall.y+1.6)*.52;
             half lace=smoothstep(.44h,.80h,GrottoNoise(float2(along,hall.z*.44)+weather*.16));
             half window=exp2(-pow((hall.x+.61*hall.y-1.74)*.25,2)-pow((hall.z-.65)*.17,2));
             half facing=.26h+.74h*saturate(dot(lifted,normalize(half3(-.41h,.79h,.48h))));
             c+=body*half3(1,.73h,.36h)*window*facing*(.45h+lace*1.27h);
             c+=wet*half3(.55h,.41h,.18h)*window*.23h*paving;
          }
          if(f>2.5h && f<3.5h){
             half blue=exp2(-dot(hall*float3(.15,.10,.144),hall*float3(.15,.10,.144)));
             half sconce=exp2(-abs(abs(hall.x)-3.3)*.85-abs(hall.y-2.7)*.44-abs(hall.z-1.2)*.26);
             float archX=hall.x+hall.y*.58f+2.42;
             half steelRake=exp2(-pow(archX*.40,2)-pow((hall.z-1.95)*.143,2));
             half pools=exp2(-pow((abs(hall.x)-3.4)*.50,2)-pow(hall.y*.42,2));
             half torchSpots=saturate(sconce*.7h+pools*(.75h+.25h*cos(hall.z*1.13)));
             c+=body*(half3(.38h,.56h,.91h)*(blue*.30h+steelRake*.67h)
                  +half3(1.0h,.47h,.15h)*torchSpots*.64h);
             c+=wet*half3(.33h,.41h,.54h)*steelRake*.15h*paving;
          }
          if(f>3.5h && paving>.5h){
             // Worn pavement inlays on the existing court, not geometry or a trigger.
             float courtRadius=length(location.xz);
             float courtBand=min(abs(courtRadius-7.00),abs(courtRadius-7.44));
             float lip=min(abs(courtRadius-3.76),abs(courtRadius-3.98));
             half braid=1-smoothstep(.024,.075,min(courtBand,lip));
             half engraved=1-smoothstep(.12,.19,abs(courtRadius-7.22));
             half pigment=GrottoNoise(location.xz*1.06);
             c*=1-engraved*.38h;
             c+=half3(.20h,.096h,.028h)*braid*(.25h+pigment*.75h);
             // Restricted to the side of the arena; this is an ash-seam initially
             // painted on existing mesh, not a damage volume or a new floor gap.
             float edgeX=abs(hall.x);
             half edge= smoothstep(6.0,9.1,edgeX) * (1-smoothstep(13.8,17.2,edgeX));
             float breakage=GrottoNoise(hall.xz*.76)*1.40+GrottoNoise(hall.xz*1.7)*.32;
             float vein=abs(frac(hall.x*.27+hall.z*.117+breakage*.43)-.5);
             half ember= (1-smoothstep(.007h,.027h,vein))*edge;
             half crackGlow=(1-smoothstep(.02h,.10h,vein))*edge;
             c+=half3(.32h,.081h,.008h)*ember+half3(.14h,.031h,.004h)*crackGlow;
          }
          // Keep the hottest pockets below masonry and colder smoke above.
          if(f>3.5h){
             c+=warm*max(a,b*.67h)*(.12h+.15h*saturate(-location.y*.20h));
             float2 flank=float2((abs(hall.x)-12.8)*.081,(hall.z-23)*.062);
             half houseLights=exp2(-dot(flank,flank))*exp2(-abs(hall.y-1.3)*.10);
             half greyRim=saturate(dot(lifted,normalize(half3(-.27h,.67h,.53h))));
             c+=body*(half3(.34h,.28h,.415h)*greyRim*.45h+half3(.83h,.33h,.09h)*houseLights*.64h);
             // Local reflected furnace light on the apse, below the surviving vault.
             float2 forge=float2(location.x*.073,(location.z-27.1)*.085);
             half bronzeLight=exp2(-dot(forge,forge)-abs(location.y-3.6)*.138);
             c+=body*half3(.73h,.235h,.068h)*bronzeLight*(.28h+.61h*saturate(-lifted.z));
          }
       }
              half3 air=fog*(.49h+.66h*lightVeil);
       if(f>1.5h&&f<2.5h)
       {
          // Warm shafts recede toward the ruins; they leave the lower gaps cool.
          float2 bearing=float2((location.x+location.y*.38+4.5)*.084,(location.z-37)*.030);
          half shaft=exp2(-dot(bearing,bearing)*1.5)*smoothstep(1,22,location.y);
          half strata=exp2(-abs(location.y-12.5)*.057);
          air+=warm*(shaft*.10h+strata*lightVeil*.032h);
          c+=warm*shaft*strata*.035h;
       }
       if(f>1.5h && f<2.5h){
          float2 glade=float2((hall.x+hall.y*.45+1.7)*.21,(hall.z-1.0)*.17);
          half shaft=exp2(-dot(glade,glade)*1.45)*smoothstep(.8,6,hall.y);
          air+=half3(.16h,.124h,.055h)*shaft;
       }
       // Atlas floors retain localized atmospheric depth, not a flat screen of fog.
       half depthBlend=(f>1.5h)?smoothstep(27,128,dist)*(.16h+.16h*lightVeil):cavern*(.56h+.22h*lightVeil);
       return half4(_OpenFirstFloor>.5?c:lerp(c,air,depthBlend),1);
    }

    if(role < .135h || (role > .700h && role < .805h) || (role > .85h && role < .91h))
    {
       float3 eye=GetCameraPositionWS();
       float3 view=normalize(eye-i.world);
       float distanceToEye=distance(eye,i.world);
       half3 result;
       if(role < .135h) {
          half3 weights=pow(max(abs(n),.0001h),4);
          weights/=max(.0001h,dot(weights,half3(1,1,1)));
          half3 rock=(SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,i.world.zy*.61).rgb*weights.x+
                      SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,i.world.xz*.61).rgb*weights.y+
                      SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,i.world.xy*.61).rgb*weights.z);
          half stone=dot(rock,half3(.25h,.55h,.20h));
          half key=.33h+.61h*saturate(dot(n,normalize(half3(-.38h,.56h,-.58h))));
          half vein=.972h+.028h*sin(i.world.y*1.7+i.world.x*.32+i.world.z*.31+stone*3.1h);
          half lithology=lerp(.42h+stone*2.12h,.94h,saturate(distanceToEye*.004));
          result=i.color.rgb*key*lithology*vein*half3(.98h,1.04h,.68h);
          result+=half3(.016h,.024h,.006h)*saturate(n.y*.4h+.4h);
       } else if(role > .85h) {
          result=i.color.rgb*.78h+half3(.027h,.041h,.023h);
       } else if(role > .75h) {
          float y=i.world.y;
          float time=_Time.y;
          half filaments=.69h+.31h*sin(i.world.x*36+y*-.74+sin(y*.8+time*.4)*.77);
          half sheets=.78h+.22h*sin(i.world.x*13+y*-.81-time*2.45);
          half bubbles=smoothstep(.64h,.96h,sin(y*1.57+time*3.4)*sin(i.world.x*8.3+time*.54));
          result=i.color.rgb*(.72h+.32h*filaments*sheets)+half3(.072h,.087h,.078h)*bubbles;
       } else {
          float2 q=i.world.xz;
          float t=_Time.y;
          float dx=.028*sin(q.x*1.71+q.y*.85-t*1.18)+.018*sin(q.y*3.4+t*.93);
          float dz=.029*sin(q.y*1.29-q.x*.61+t*1.05)+.013*sin(q.x*5.0-q.y*.7+t*1.49);
          float ndv=saturate(dot(normalize(float3(dx,1,dz)),view));
          half sheen=pow(1-ndv,4);
          half glint=pow(saturate(sin(q.x*.86+q.y*1.78-t*.86)*sin(q.y*1.2-q.x*.87+t*.49)),4);
          result=lerp(i.color.rgb*.55h,i.color.rgb*.92h+half3(.019h,.038h,.027h),sheen)
            +half3(.035h,.073h,.057h)*glint*(.34h+.66h*sheen);
       }
       half haze=(1.0h-exp2(-max(0.0,distanceToEye-11)*.0128))*.82h;
       return half4(lerp(result*half3(1.18h,1.08h,.73h),half3(.032h,.078h,.049h),_OpenFirstFloor>.5?0:haze),1);
    }

    half3 nn=abs(n);
    half light=.51h+.45h*saturate(dot(n,normalize(half3(-.43h,.84h,-.36h))))+.13h*saturate(n.y);
    float2 uv=nn.y>max(nn.x,nn.z)?i.world.xz:(nn.x>nn.z?i.world.zy:i.world.xy);
    half3 color=i.color.rgb;
    if(i.color.a < .57h) {
       // Dominant-axis projection needs one texture fetch, with a lower contrast at distance.
       half3 grain;
       if(i.color.a < .30h) grain=SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,uv*.52).rgb;
       else grain=SAMPLE_TEXTURE2D(_SoilTex,sampler_SoilTex,uv*.64).rgb;
       half value=dot(grain,half3(.25h,.50h,.25h));
       half strength=lerp(.93h,.45h,saturate(distance(i.world,GetCameraPositionWS())*.011h));
       color*=lerp(.88h,.64h+value*1.32h,strength);
       // Low ambient bounce over ledges; damp recesses and faces have less diffuse lift.
       light*=lerp(.81h,1.04h,saturate(n.y*.7h+.26h));
    } else if(i.color.a < .81h) {
       float w=sin(i.world.x*2.9 + i.world.z*1.7 + i.world.y*1.6 + _Time.y*.7);
       float k=sin(i.world.z*3.15 - i.world.x*.92 - _Time.y*.47);
       half foam=smoothstep(.70h,.99h,w*k);
       color*=.83h+.12h*(.5h+w*.5h)+foam*.18h;
       light=max(light,.72h);
    } else {
       half grain=.94h+.06h*sin(i.world.x*.63+i.world.y*.88)*sin(i.world.z*.86-i.world.y*.35);
       color*=grain;
    }
    return half4(MixFog(color*light,i.fog),1);
 }
 ENDHLSL
 }
 }
}