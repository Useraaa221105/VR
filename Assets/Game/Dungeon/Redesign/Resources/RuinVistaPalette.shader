Shader "Podz/Ruin Vista Palette" {
 Properties {
  [NoScaleOffset] _Stone ("Weathered masonry", 2D) = "gray" {}
  [NoScaleOffset] _LushTile ("Moss and stratified rock", 2D) = "gray" {}
  [NoScaleOffset] _VistaNormal ("Stone relief", 2D) = "bump" {}
  [NoScaleOffset] _VistaArm ("Stone occlusion and roughness", 2D) = "white" {}
  [NoScaleOffset] _VistaVariation ("Low frequency surface variation", 2D) = "gray" {}
  _RuinWarmAnchor ("Warm ledge reference", Vector) = (971,12,0,0)
  _Haze ("Vista haze", Color) = (.10,.13,.14,1)
 }
 SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
 Pass {
 Name "Vista"
 Tags { "LightMode"="UniversalForward" }
 Cull Off
 HLSLPROGRAM
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
 TEXTURE2D(_LushTile); SAMPLER(sampler_LushTile);
 TEXTURE2D(_VistaNormal); SAMPLER(sampler_VistaNormal);
 TEXTURE2D(_VistaArm); SAMPLER(sampler_VistaArm);
 TEXTURE2D(_VistaVariation); SAMPLER(sampler_VistaVariation);
 CBUFFER_START(UnityPerMaterial)
 half4 _Haze; float4 _RuinWarmAnchor;
 CBUFFER_END
 struct In { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; half2 lightHaze:TEXCOORD1; float3 wp:TEXCOORD2; half3 n:TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
 Out Vert(In i) {
  Out o=(Out)0;
  UNITY_SETUP_INSTANCE_ID(i);
  UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  float3 world=TransformObjectToWorld(i.positionOS.xyz);
  o.pos=TransformWorldToHClip(world); o.wp=world; o.uv=i.uv; o.tint=i.color;
  o.n=TransformObjectToWorldNormal(i.normalOS);
  half key=saturate(dot(o.n,half3(-.44,.78,-.44))*.56h+.47h);
  o.lightHaze=half2(lerp(.60h,1.10h,key),smoothstep(27.,132.,distance(_WorldSpaceCameraPos,world))*.71);
  return o;
 }
 half4 Frag(Out i):SV_Target {
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  float2 loc=i.wp.xz-_RuinWarmAnchor.xy;
  float2 west=float2(loc.x+12.0,loc.y-12.0);
  float2 north=float2(loc.x-41.0,loc.y-79.0);
  half edgeKey=max(exp2(-dot(west,west)*.00042),exp2(-dot(north,north)*.00064)*.66h);
  half key=edgeKey*saturate((i.wp.y+9.0)*.046+.53);
  half3 sky=half3(.093h,.190h,.235h);
  half3 n=normalize(i.n); half3 light=half3(-.43h,.81h,-.39h);
  half3 sun=lerp(half3(.64h,.93h,1.19h),half3(1.55h,1.32h,.80h),key);
  half a=i.tint.a;
  half lod=1.0h-i.lightHaze.y;
  half3 rgb;
  if(a>.90h) {
   // A scrolling, skewed texture flow breaks up the old straight stripes.
   // Foam at pool contact is separate geometry, not an alpha plane.
   float2 falling=float2(i.wp.x*.55+i.wp.z*.27,i.wp.y*.37+_Time.y*.52);
   half3 e=SAMPLE_TEXTURE2D(_VistaVariation,sampler_VistaVariation,falling).rgb;
   half3 f=SAMPLE_TEXTURE2D(_VistaVariation,sampler_VistaVariation,falling*float2(1.81,1.16)+float2(e.g*.19,-_Time.y*.08)).rgb;
   half flash=smoothstep(.15h,.68h,abs(e.r-f.g)*1.61h+f.b*.25h);
   half spray=1-smoothstep(.907h,.925h,a);
   half film=smoothstep(.918h,.981h,a);
   rgb=lerp(half3(.050h,.162h,.228h),half3(.57h,.74h,.78h),flash*(.26h+.65h*film));
   rgb=lerp(rgb,half3(.60h,.75h,.76h),spray*flash*.88h);
   rgb*=lerp(sky*.92h+half3(.74h,.78h,.77h),sun, .4h);
  } else if(a>.687h && a<.897h) {
   float2 adv=i.wp.xz*float2(.37,.43);
   float time=_Time.y*.18;
   half3 e=SAMPLE_TEXTURE2D(_VistaVariation,sampler_VistaVariation,adv+float2(time*.67,-time*.35)).rgb;
   half3 f=SAMPLE_TEXTURE2D(_VistaVariation,sampler_VistaVariation,adv*float2(1.31,1.93)+float2(-time*.62,time*.22)+e.rg*.11).rgb;
   half glint=1-smoothstep(.025h,.098h,abs(e.g-f.r+.13h));
   half damp=saturate((a-.70h)/.19h);
   half channel=smoothstep(.20h,.88h,damp);
   half foam=glint * smoothstep(.40h,.62h,damp) * (1-smoothstep(.66h,.96h,damp))*.63h;
   half glintSpec=pow(saturate(dot(normalize(_WorldSpaceCameraPos-i.wp),reflect(-light,half3((e.r-.5h)*.31h,.98h,(f.g-.5h)*.28h)))),9.0h);
   half3 rock=SAMPLE_TEXTURE2D(_LushTile,sampler_LushTile,i.uv*.57+e.rg*.092).rgb;
   // Broad moss colonies read as contiguous terrain from the overhead view.
   // Preserve the animated wet channel and soften the dry bank transition.
   half colony=smoothstep(.22h,.72h,e.g*.40h+f.g*.10h+i.tint.g*2.35h);
   half gravel=dot(rock,half3(.24h,.65h,.11h));
   half3 moss=lerp(half3(.29h,.36h,.226h),half3(.87h,1.19h,.43h),colony);
   half3 bank=lerp(rock*.64h,gravel*moss,.72h)*(.90h+e.b*.28h)
        *lerp(sky*2.1h+half3(.57h,.64h,.55h),sun,key*.61h);
   half3 stream=lerp(half3(.017h,.058h,.077h),half3(.054h,.175h,.183h),saturate(e.g*.65h+f.g*.52h));
   stream+=half3(.23h,.30h,.32h)*(foam*.81h+glint*glintSpec*.23h);
   rgb=lerp(bank,stream,channel);
  } else {
   float2 uv=i.uv;
   half3 weather=SAMPLE_TEXTURE2D(_VistaVariation,sampler_VistaVariation,uv*.173+float2(.41,.19)).rgb;
   half3 stone=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,uv*.81+weather.rg*.142).rgb;
   half3 fogTint=lerp(sky*.94h+half3(.41h,.44h,.42h),sun,key*.78h);
   if(a>.42h && a<.47h) {
    // Leaf veins and small canopy shadows do not add lights or affect rooms.
    half fil=smoothstep(.12h,.77h,stone.g);
    half leafSun=saturate(dot(n,light)*.55h+.48h);
    half patina=smoothstep(.33h,.66h,weather.g*.7h+stone.r*.32h);
    half3 olive=lerp(half3(.10h,.235h,.057h),half3(.68h,.75h,.22h),patina*leafSun);
    rgb=lerp(i.tint.rgb,olive,.50h)*lerp(.46h,1.27h,fil)*lerp(.69h,1.27h,leafSun);
    rgb*=lerp(half3(.74h,.87h,.68h),half3(1.31h,1.09h,.70h),key*leafSun);
   } else if((a>.104h && a<.126h)||(a>.13h && a<.32h)) {
    // Beyond the heavy atmospheric blend, retain the shared stone/albedo,
    // but normal and ARM microrelief no longer resolves on the display.
    half3 arm=half3(.72h,.5h,.5h);
    half2 normalTex=half2(0,0);
    if(i.lightHaze.y<.56h){
      float2 detailUv=uv*.72+weather.rg*.142;
      half3 detail=SAMPLE_TEXTURE2D(_VistaArm,sampler_VistaArm,detailUv).rgb;
      half2 bump=SAMPLE_TEXTURE2D(_VistaNormal,sampler_VistaNormal,detailUv).xy*2-1;
      half strength=1-smoothstep(.43h,.56h,i.lightHaze.y);
      arm=lerp(arm,detail,strength);normalTex=bump*strength;
    }
    half3 tangent=normalize(cross(half3(0,.999h,.022h),n)+half3(.002h,0,0));
    half3 lifted=normalize(n+(tangent*normalTex.x+cross(n,tangent)*normalTex.y)*(.24h+lod*.17h));
    half relief=saturate(dot(lifted,light)*.77h+.48h);
    half3 mossTile=SAMPLE_TEXTURE2D(_LushTile,sampler_LushTile,uv*.51+weather.rg*.31).rgb;
    bool building=a<.13h;
    // West lit slopes grow clustered moss, while the near-vertical faces
    // retain visible mineral. Texture samples are reused, not layered passes.
    half cover=smoothstep(.35h,.72h,weather.g*.61h+weather.b*.39h);
    half exposed=saturate(n.y*.85h+.30h);
    half moss=saturate(cover*.69h+exposed*.45h);
    half luma=dot(stone,half3(.24h,.65h,.11h));
    half3 neutral=lerp(stone,luma.xxx,building?.55h:.74h);
    half3 mineral=neutral*(building?half3(1.09h,1.04h,.88h):half3(.70h,.90h,1.04h));
    half3 green=lerp(mossTile*.83h,dot(mossTile,half3(.22h,.69h,.09h))*half3(1.09h,1.26h,.51h),moss)*lerp(.72h,1.09h,cover);
    half blend=building?moss*.41h:saturate(.17h+moss*.92h);
    rgb=lerp(mineral,green,blend)*lerp(.48h,.90h,arm.r)*lerp(.61h,1.29h,relief)*fogTint;
    if(building){
     half row=frac(uv.y*.73h+weather.r*.025h);
     half seam=smoothstep(.022h,.086h,min(row,1-row));
     rgb*=lerp(.72h,1.08h,seam);
    }
   } else rgb=i.tint.rgb * lerp(.55h,1.51h,stone.r) * i.lightHaze.x * fogTint;
  }
  return half4(lerp(rgb,_Haze.rgb,i.lightHaze.y),1);
 }
 ENDHLSL
 }
 }
}