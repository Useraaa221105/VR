Shader "Podz/F1 Passage Art"
{
 Properties {
  _Stone("Aged stone albedo",2D)="gray"{}
  _Moss("Wet moss albedo",2D)="gray"{}
  _Normal("Stone normal data",2D)="bump"{}
  _ARM("AO roughness metallic",2D)="white"{}
  _Leaf("Leaf texture and veins",2D)="white"{}
  [HideInInspector]_LampA("Local lamp A",Vector)=(0,0,0,0)
  [HideInInspector]_LampB("Local lamp B",Vector)=(0,0,0,0)
  [HideInInspector]_LampC("Local lamp C",Vector)=(0,0,0,0)
  [HideInInspector]_LampD("Local lamp D",Vector)=(0,0,0,0)
 }
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass{
 Tags{"LightMode"="UniversalForward"} Cull Back ZWrite On
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_Stone); SAMPLER(sampler_Stone);
 TEXTURE2D(_Moss); SAMPLER(sampler_Moss);
 TEXTURE2D(_Normal); SAMPLER(sampler_Normal);
 TEXTURE2D(_ARM); SAMPLER(sampler_ARM);
 TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
 CBUFFER_START(UnityPerMaterial)
 float4 _LampA,_LampB,_LampC,_LampD;
 CBUFFER_END
 struct A{float4 pos:POSITION;half3 n:NORMAL;half4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half4 color:TEXCOORD2;float2 uv:TEXCOORD3;half warm:TEXCOORD4;UNITY_VERTEX_OUTPUT_STEREO};
 half Warm(float3 p,half3 n,float4 lamp){float3 d=lamp.xyz-p;float r=dot(d,d);half falloff=saturate(1-r*.30);falloff*=falloff;return falloff*lamp.w*(.22h+.78h*saturate(dot(n,d*rsqrt(max(r,.01)))));}
 V vert(A i){V o=(V)0;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(i.n);o.color=i.color;o.uv=i.uv;
 o.warm=saturate(Warm(o.world,o.n,_LampA)+Warm(o.world,o.n,_LampB)+Warm(o.world,o.n,_LampC)+Warm(o.world,o.n,_LampD));return o;}
 half4 frag(V i):SV_Target{
 UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
 half3 n=normalize(i.n);half3 ink=max(i.color.rgb,.012h);half role=i.color.a;
 float3 ray=GetCameraPositionWS()-i.world;float d=length(ray);half3 Vdir=ray/max(d,.01);
 half3 pigment=ink*ink+.037h*ink;
 half lobe=saturate(dot(n,half3(-.46h,.80h,.41h)));
 half3 ambient=half3(.32h,.42h,.44h)+lobe*half3(.67h,.68h,.58h)+saturate(n.y)*half3(.05h,.08h,.06h);
 half3 warm=half3(.88h,.37h,.06h)*i.warm*.58h;
 half3 col;
 if(role>=.77h){
   half flicker=.95h+.03h*sin(_Time.y*2.7h+i.world.x)+.02h*sin(_Time.y*6.4h+i.world.z);
   col=ink*(1.60h+.28h*flicker)+half3(.23h,.09h,.013h);
 }else if(abs(role-.42h)<.004h){
   half3 an=abs(n);float2 q=an.y>max(an.x,an.z)?i.world.xz:an.x>an.z?i.world.zy:i.world.xy;
   half3 m=SAMPLE_TEXTURE2D(_Moss,sampler_Moss,q*4.8).rgb;
   half grain=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,q*13.0).g;
   half rough=saturate(dot(m,half3(.24h,.58h,.18h))*1.6h+grain*.45h);
   clip(rough-.29h);
   col=lerp(half3(.030h,.055h,.011h),half3(.13h,.23h,.048h),rough)*(ambient+warm);
 }else if(role>.35h&&role<.60h){
   half3 vein=SAMPLE_TEXTURE2D(_Leaf,sampler_Leaf,i.uv).rgb;
   col=pigment*(ambient+warm)*(.70h+.65h*vein.g);
   col+=pigment*.10h*saturate(-dot(n,Vdir));
 }else if(role>.17h&&role<.27h){
   half spec=saturate(dot(n,normalize(Vdir+half3(-.46h,.8h,.41h))));spec*=spec;spec*=spec;spec*=spec;
   half patina=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,i.uv*4).g;col=pigment*(ambient+warm)*lerp(.72h,1.30h,patina)+spec*half3(.09h,.085h,.07h)+i.warm*half3(.055h,.022h,.005h);
 }else{
   half3 a=abs(n);float2 q=a.y>max(a.x,a.z)?i.world.xz:a.x>a.z?i.world.zy:i.world.xy;
   half3 tex=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,q*.68).rgb;
   half lum=dot(tex,half3(.23h,.55h,.22h));
   col=pigment*(ambient+warm)*lerp(.60h,1.35h,smoothstep(.03h,.42h,lum));
   if(d<20.0){
      half3 moss=SAMPLE_TEXTURE2D(_Moss,sampler_Moss,q*.72).rgb;
      half green=saturate((moss.g-moss.r)*3.1h);
      half mask=smoothstep(.20h,.70h,green*.44h+saturate(n.y)*.31h+saturate((ink.g-ink.r)*2.8h)*.27h);
      col=lerp(col,half3(.035h,.078h,.021h)*(ambient+warm),mask*.65h);
      half2 nm=SAMPLE_TEXTURE2D(_Normal,sampler_Normal,q*.68).rg*2-1;
      half3 u=normalize((a.x>a.y&&a.x>a.z?half3(0,0,1):half3(1,0,0))-n*dot(n,(a.x>a.y&&a.x>a.z?half3(0,0,1):half3(1,0,0))));
      half3 nn=normalize(n+(u*nm.x+cross(n,u)*nm.y)*.22h);
      half3 arm=SAMPLE_TEXTURE2D(_ARM,sampler_ARM,q*.68).rgb;
      half spec=saturate(dot(nn,normalize(Vdir+half3(-.46h,.8h,.41h))));spec*=spec;spec*=spec;spec*=spec;
      half damp=saturate((1-lum)*.55h+green*.27h);
      col*=lerp(.75h,1,arm.r);
      col+=damp*spec*(1-arm.g)*half3(.11h,.19h,.17h)+damp*i.warm*half3(.06h,.025h,.004h);
   }
 }
 half fog=smoothstep(12.0,90.0,d)*.58h;
 col=lerp(col,half3(.07h,.28h,.28h),role>=.77h?fog*.65h:fog);
 return half4(col,1);
 }
 ENDHLSL
 }
 }
}