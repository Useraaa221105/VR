Shader "Podz/F1 Exterior World"
{
 Properties {
   _Stone("Weathered stone (existing CC0)",2D)="gray"{}
   [NoScaleOffset]_MossRock("Lichen-covered rock (existing CC0)",2D)="gray"{}
   [NoScaleOffset]_Weather("Mineral variation",2D)="gray"{}
   [NoScaleOffset]_FlowTex("Seamless falling water density and foam",2D)="gray"{}
   [NoScaleOffset]_WetNormal("Wet rock normal data",2D)="bump"{}
   [NoScaleOffset]_WetARM("Rock ambient occlusion and roughness",2D)="white"{}
   [HDR]_FungalEmission("Fungal gill emission",Color)=(.12,1.10,.66,1)
   [HDR]_GoldEmission("Warm window and lantern emission",Color)=(1.35,.72,.19,1)
   _LightingStage("Atmosphere stage (1 / 2 / 3)",Range(1,3))=3
   [HideInInspector]_WorldCenter("Local cavern origin",Vector)=(0,0,0,0)
   [HideInInspector]_SkyA("Actual eastern skylight",Vector)=(55,75,12,0)
   [HideInInspector]_SkyB("Actual northwest skylight",Vector)=(-45,70,48,0)
   [HideInInspector]_SkyC("Actual southern skylight",Vector)=(-21,62,-53,0)
   [HideInInspector]_TechnicalClarity("Technical review only",Float)=0
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
 Pass {
 Tags { "LightMode"="UniversalForward" }
 Cull Off
 ZWrite On
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
 TEXTURE2D(_MossRock); SAMPLER(sampler_MossRock);
 TEXTURE2D(_Weather); SAMPLER(sampler_Weather);
 TEXTURE2D(_FlowTex); SAMPLER(sampler_FlowTex);
 TEXTURE2D(_WetNormal); SAMPLER(sampler_WetNormal);
 TEXTURE2D(_WetARM); SAMPLER(sampler_WetARM);
 CBUFFER_START(UnityPerMaterial)
 float4 _WorldCenter,_SkyA,_SkyB,_SkyC;
 half4 _FungalEmission,_GoldEmission;
 float _TechnicalClarity,_LightingStage;
 CBUFFER_END
 struct Attributes { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 color:TEXCOORD2; half4 light:TEXCOORD3; half4 localGlow:TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
 half Glow(float2 q,float2 focusXZ,float falloff) {float2 d=(q-focusXZ)*falloff;return exp2(-dot(d,d));}
 half Glow3(float3 p,float3 origin,float falloff){float3 d=(p-origin)*falloff;return exp2(-dot(d,d));}
 Varyings vert(Attributes i)
 {
    Varyings o=(Varyings)0;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionWS=TransformObjectToWorld(i.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.positionWS);
    o.normalWS=TransformObjectToWorldNormal(i.normalOS);o.color=i.color;
    float3 p=o.positionWS-_WorldCenter.xyz;
    half a=Glow(p.xz,_SkyA.xz+float2(-12,10),.033);
    half b=Glow(p.xz,_SkyB.xz+float2(12,-10),.034);
    half c=Glow(p.xz,_SkyC.xz+float2(8,12),.036);
    half sun=saturate(a*.83h+b*.74h+c*.65h);
    half facing=saturate(dot(o.normalWS,normalize(_SkyA.xyz-p)))*a+saturate(dot(o.normalWS,normalize(_SkyB.xyz-p)))*b+saturate(dot(o.normalWS,normalize(_SkyC.xyz-p)))*c;
    half lobe=saturate(dot(o.normalWS,half3(-.57h,.64h,.51h)));
    half fill=saturate(o.normalWS.y*.5h+.5h);
    half waterBounce=(1-saturate(abs(p.y+17.5)*.11))*saturate(-o.normalWS.y*.65h+.48h);
    // Spatial, not global ambient: the lake and three actual aperture locations
    // illuminate the lower surfaces and the silhouettes facing the openings.
    half3 ambient=half3(.24h,.39h,.40h)+lobe*half3(.73h,.78h,.65h)+fill*half3(.07h,.09h,.10h);
    half3 lighting=ambient+half3(.73h,.94h,.86h)*facing+waterBounce*half3(.025h,.22h,.18h);
    half fungal=saturate(Glow3(p,float3(34,5.5,9),.17)*.90h+Glow3(p,float3(44,5.7,17),.16)*.80h+Glow3(p,float3(37,4.7,25),.19)*.73h);
    half warm=saturate(Glow3(p,float3(-53,9,-6),.15)+Glow3(p,float3(60,15,65),.14)+Glow3(p,float3(0,5,66),.22)+Glow3(p,float3(-40,-4,-57),.22));
    half mist=saturate(Glow(p.xz,float2(-20,57),.047)+Glow(p.xz,float2(65,10),.052)+Glow(p.xz,float2(-48,10),.059)+Glow(p.xz,float2(12,-51),.052))*(1-smoothstep(-20.0,12.0,p.y));
    if(_LightingStage>=2)lighting+=fungal*half3(.028h,.23h,.16h)*(.62h+.38h*fill);
    if(_LightingStage>=3)lighting+=warm*half3(.23h,.115h,.022h);
    o.light=half4(lighting,sun);o.localGlow=half4(fungal,warm,mist,waterBounce);
    return o;
 }
 // Analytical single-ray / shaft closest approach. Soft continuous radial falloff
 // integrates a local scattering approximation on already-rendered exterior
 // surfaces: no transparent cone geometry, full-screen pass, or extra camera.
 half Shaft(float3 eye,float3 dir,float rayLen,float3 top,float3 bottom,half gain)
 {
    float3 axis=bottom-top;
    float len=max(length(axis),.01);axis/=len;
    float3 w=eye-top;float k=dot(dir,axis);
    float s=clamp((k*dot(axis,w)-dot(dir,w))/max(.05,1-k*k),0,rayLen);
    float3 closest=eye+dir*s;
    float t=clamp(dot(closest-top,axis),0,len);
    float f=t/len;
    float radius=lerp(1.0,8.0,f);
    float3 delta=closest-(top+axis*t);
    half radial=1-smoothstep(.07,1.0,dot(delta,delta)/max(radius*radius,.01));
    half along=smoothstep(0.0,.045,f)*(1-smoothstep(.77,1.0,f))*(1-.55h*f);
    half variation=.86h+.14h*sin(closest.y*.43+closest.x*.17+_Time.y*.17);
    return radial*along*variation*gain;
 }
 half4 frag(Varyings i):SV_Target
 {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 p=i.positionWS-_WorldCenter.xyz;
    float3 ray=GetCameraPositionWS()-i.positionWS;
    float distanceWS=length(ray);
    half3 n=normalize(i.normalWS);
    half3 ink=max(i.color.rgb,half3(.012h,.012h,.012h));
    half3 pigment=ink*ink*.94h+ink*.06h;
    half role=i.color.a;
    half sunlight=i.light.a;
    bool bio=_LightingStage>=2;
    bool finish=_LightingStage>=3;
    half3 col;
    if(role>.625h && role<.675h) {
       float2 q=p.xz;float timeW=_Time.y*.31;
       half3 wav=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,q*.12+float2(timeW*.079,-timeW*.032)).rgb;
       half r1=sin(dot(q,float2(1.71,.73))-timeW*1.6+wav.g*1.7);
       half r2=sin(dot(q,float2(-.64,2.14))+timeW*1.4+wav.r*1.4);
       half3 wn=normalize(half3(r1*.024h,1,r2*.034h));
       half3 V=ray/max(distanceWS,.01);
       half fresnel=1-saturate(abs(dot(wn,V)));fresnel*=fresnel;fresnel*=fresnel;
       half shallow=smoothstep(.22h,.53h,ink.g);
       half3 waterInk=lerp(half3(.004h,.072h,.079h),half3(.020h,.31h,.23h),shallow);
       half3 reflected=lerp(half3(.019h,.092h,.11h),half3(.13h,.39h,.34h),sunlight*.70h+wav.g*.14h);
       half glint=smoothstep(.66h,.96h,wav.r*.65h+r1*r2*.20h+.20h);
       half spec=saturate(dot(reflect(-V,wn),half3(.27h,.91h,.31h)));spec*=spec;spec*=spec;spec*=spec;spec*=spec;
       col=waterInk*(.63h+.59h*wav.g)+reflected*(.15h+.85h*fresnel)+half3(.42h,.69h,.59h)*spec*(.03h+.26h*sunlight)+glint*half3(.009h,.044h,.035h);
       if(bio){
          half caustic=saturate(1-abs(r1+r2*.78h));caustic*=caustic;caustic*=caustic;
          half reflectedMush=saturate(Glow(q+float2(r1*.8,r2*.7),float2(34,9),.085)+Glow(q+float2(r1*.8,r2*.7),float2(44,17),.08)+Glow(q,float2(37,25),.081));
          half reflectedGold=exp2(-abs(q.x-60+r1)*.34-abs(q.y-66)*.041)+exp2(-abs(q.x+53-r2)*.34-abs(q.y+6)*.042);
          col+=half3(.025h,.29h,.22h)*shallow*caustic*(.35h+.65h*sunlight)
                  +half3(.024h,.43h,.30h)*reflectedMush*(.12h+.44h*glint)
                  +half3(.49h,.23h,.045h)*reflectedGold*glint*.32h;
          col+=sunlight*half3(.035h,.15h,.12h)*shallow;
       }
    } else if(role>=.675h&&role<.755h) {
       float2 crossAxis=normalize(float2(n.z,-n.x)+float2(.002,.003));
       float2 flow=float2(dot(p.xz,crossAxis),p.y);
       half3 detail=SAMPLE_TEXTURE2D(_FlowTex,sampler_FlowTex,float2(flow.x*.31,flow.y*.068+_Time.y*.49)).rgb;
       half rib=smoothstep(.16h,.86h,detail.r);
       half lace=smoothstep(.47h,.88h,detail.b)*(.65h+.35h*detail.g);
       half depth=saturate(ink.g*.7h+.24h);
       col=lerp(half3(.011h,.095h,.115h),half3(.07h,.33h,.34h),rib*depth)+half3(.48h,.70h,.67h)*lace*.48h+sunlight*half3(.14h,.23h,.20h)*rib*.55h;
       if(finish){
           half white=smoothstep(.34h,.80h,detail.b)*(.55h+.45h*sunlight);
           col=lerp(col,half3(.64h,.85h,.84h),white*.56h);
           col+=half3(.07h,.13h,.12h)*rib;
       }
       col*=.79h+ink.g*.38h;
    } else if(role>=.755h&&role<.775h) {
       half grain=SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p.xz*.87+float2(p.y*.38,_Time.y*.09)).g;
       clip(grain-.54h);
       col=lerp(half3(.03h,.14h,.16h),half3(.27h,.57h,.55h),grain)*(.62h+.38h*sunlight);
       if(finish)col+=half3(.075h,.19h,.17h)*i.localGlow.z;
    } else if(role>=.775h&&role<.875h) {
       bool gold=ink.r>ink.b*1.32h && ink.r>ink.g*1.02h;
       col=gold?ink*(finish?1.50h:1.28h):lerp(half3(.026h,.11h,.12h),half3(.64h,.79h,.73h),SAMPLE_TEXTURE2D(_Weather,sampler_Weather,p.xz*.32+float2(_Time.y*.18,p.y*.19)).g)*(.72h+.28h*sunlight);
       if(gold&&finish)col+=_GoldEmission.rgb*.15h;
    } else {
       half3 axis=abs(n);
       float2 uv=axis.y>max(axis.x,axis.z)?p.xz:axis.x>axis.z?p.zy:p.xy;
       bool organic=role>=.475h&&role<.60h;
       bool natural=role>.075h&&role<.17h;
       bool ancient=role>.175h&&role<.275h;
       half nearDetail=1-smoothstep(40.0,94.0,distanceWS);
       half grain=.39h;
       if(distanceWS<185.0)grain=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*(distanceWS>90?.075:organic?.38:natural?.16:.26)).g;
       half tone=lerp(.54h,1.31h,smoothstep(.025h,.48h,grain));
       col=pigment*i.light.rgb*tone;
       if(organic){
           half mottling=distanceWS<85.0?SAMPLE_TEXTURE2D(_Weather,sampler_Weather,uv*.15).g:.43h;
           col*=.64h+.69h*mottling;
           if(role>.535h){
               // Baked radial vertex brightness is the emission mask, strongest
               // around the stem, distinct from matte dark cap.
               half mask=saturate((ink.g-.20h)*1.44h)*(.66h+.34h*saturate(-n.y));
               col+=bio?_FungalEmission.rgb*mask*(.46h+.50h*mask):ink*(.16h+.24h*saturate(-n.y));
           } else {
               half rim=1-saturate(abs(dot(n,ray/max(distanceWS,.01))));rim*=rim;
               col+=bio?half3(.018h,.16h,.105h)*rim*i.localGlow.x:ink*.027h;
           }
       }else if(nearDetail>.001h&&(natural||ancient||role>.375h&&role<.475h)){
          half3 mossTex=SAMPLE_TEXTURE2D(_MossRock,sampler_MossRock,uv*(natural?.39:.30)+float2(.37,.21)).rgb;
          half lum=dot(mossTex,half3(.23h,.55h,.22h));
          half green=saturate((mossTex.g-mossTex.r)*3.2h+(mossTex.g-mossTex.b)*1.5h);
          half wet=max(1-smoothstep(-17.5,-11.0,p.y),i.localGlow.z*.64h);
          half artist=saturate((ink.g-ink.r)*2.1h);
          half coverage=smoothstep(.22h,.74h,grain*.22h+green*.33h+saturate(n.y)*.24h+wet*.09h+artist*.29h+.08h);
          half3 moss=lerp(half3(.015h,.031h,.011h),half3(.10h,.16h,.045h),smoothstep(.035h,.36h,lum));
          half3 rockDetail=lerp(half3(.43h,.48h,.50h),half3(1.46h,1.34h,1.23h),smoothstep(.04h,.43h,lum));
          col*=lerp(1,rockDetail,nearDetail*.91h);
          col=lerp(col,moss*i.light.rgb,coverage*nearDetail*(natural?.78h:.43h));
          col*=lerp(1,.68h+grain*.32h,wet);
          if(finish&&distanceWS<36.0&&wet>.07h){
             // The existing linear normal and AO/roughness texture channels
             // are sampled only on near wet surfaces.
             half2 map=SAMPLE_TEXTURE2D(_WetNormal,sampler_WetNormal,uv*.46).rg*2-1;
             half3 arm=SAMPLE_TEXTURE2D(_WetARM,sampler_WetARM,uv*.46).rgb;
             half3 tangent=normalize((axis.x>axis.z&&axis.x>axis.y?half3(0,0,1):half3(1,0,0))-n*dot(n,(axis.x>axis.z&&axis.x>axis.y?half3(0,0,1):half3(1,0,0))));
             half3 bitangent=cross(n,tangent);
             half3 nn=normalize(n+(tangent*map.x+bitangent*map.y)*.28h);
             half3 V=ray/max(distanceWS,.01);
             half spec=saturate(dot(nn,normalize(V+half3(-.57h,.64h,.51h))));spec*=spec;spec*=spec;spec*=spec;
             half fresnel=1-saturate(abs(dot(nn,V)));fresnel*=fresnel;
             col*=lerp(.72h,1.0h,arm.r);
             col+=wet*(.15h+.85h*(1-arm.g))*spec*half3(.14h,.27h,.24h)+wet*fresnel*half3(.016h,.075h,.063h);
          }
       }
    }
    // Local aerial perspective with non-uniform illuminated haze. Atmospheric
    // color increases through distance while foreground stone stays readable.
    half longFog=smoothstep(16.0,175.0,distanceWS);
    half deep=1-smoothstep(-30.0,19.0,p.y);
    half high=smoothstep(16.0,77.0,p.y);
    half cloud=saturate(.5h+.29h*sin(p.x*.017+p.z*.013+p.y*.045)+.21h*sin(p.x*.032-p.z*.021-p.y*.014));
    half fog=saturate(longFog*.84h+deep*smoothstep(12.0,115.0,distanceWS)*.13h+high*longFog*.10h+i.localGlow.z*smoothstep(10.0,85.0,distanceWS)*.14h);
    half3 nearHaze=half3(.019h,.135h,.137h);
    half3 farHaze=lerp(half3(.040h,.19h,.21h),half3(.29h,.70h,.69h),smoothstep(.15h,.84h,cloud*.67h+sunlight*.31h+deep*.10h));
    half3 haze=lerp(nearHaze,farHaze,smoothstep(25.0,170.0,distanceWS));
    haze+=i.localGlow.z*half3(.075h,.20h,.18h)*smoothstep(12.0,75.0,distanceWS);
    if(bio)haze+=i.localGlow.x*half3(.012h,.16h,.095h)*smoothstep(8.0,55.0,distanceWS);
    if(role>=.775h&&role<.875h&&ink.r>ink.b*1.32h)fog*=.67h;
    col=lerp(col,haze,fog*(1-saturate(_TechnicalClarity)*.85h));
    if(finish&&distanceWS>12.0){
       float3 eye=p+ray;float3 viewDir=-ray/max(distanceWS,.01);
       half scattering=Shaft(eye,viewDir,distanceWS,_SkyA.xyz,float3(_SkyA.x-12,-15,_SkyA.z+10),.14h)
                      +Shaft(eye,viewDir,distanceWS,_SkyB.xyz,float3(_SkyB.x+12,-17,_SkyB.z-10),.13h)
                      +Shaft(eye,viewDir,distanceWS,_SkyC.xyz,float3(_SkyC.x+8,-15,_SkyC.z+12),.10h);
       col=lerp(col,half3(.43h,.72h,.68h),saturate(scattering)*smoothstep(12.0,35.0,distanceWS));
    }
    return half4(col,1);
 }
 ENDHLSL
 }
 }
}