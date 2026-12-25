Shader "Podz/Blue Vistas" {
 Properties {
  [NoScaleOffset] _Stone ("Existing shared rock texture", 2D) = "gray" {}
  _Haze ("Vista haze", Color) = (.10,.13,.14,1)
  [HideInInspector] _PreparedVistaOffset ("Prepared F3 UV offset (X,Z,enabled)", Vector) = (0,0,0,0)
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
 CBUFFER_START(UnityPerMaterial)
 half4 _Haze;
 float4 _PreparedVistaOffset;
 CBUFFER_END
 struct In { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; float2 uv:TEXCOORD0; float2 uvAxis:TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Out { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half4 tint:COLOR; half2 lightHaze:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
 Out Vert(In i) {
  Out o=(Out)0;
  UNITY_SETUP_INSTANCE_ID(i);
  UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  float3 world=TransformObjectToWorld(i.positionOS.xyz);
  o.pos=TransformWorldToHClip(world);
  o.uv=i.uv;
  // Axis is captured from the generator triangle itself, not recomputed from
  // half-precision normals. Legacy floors keep the original UV input.
  if(_PreparedVistaOffset.z>.5) {
   float x=_PreparedVistaOffset.x, z=_PreparedVistaOffset.y;
   o.uv += i.uvAxis.x<.5 ? float2(x,z)*.58 :
           i.uvAxis.x<1.5 ? float2(z*.58,0) : float2(x*.58,0);
  }
  o.tint=i.color;
  half key=saturate(dot(TransformObjectToWorldNormal(i.normalOS),half3(-.44,.78,-.44))*.56h+.47h);
  o.lightHaze=half2(lerp(.60h,1.10h,key),smoothstep(37.,155.,distance(_WorldSpaceCameraPos,world))*.74);
  return o;
 }
 half4 Frag(Out i):SV_Target {
  UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
  half stone=SAMPLE_TEXTURE2D(_Stone,sampler_Stone,i.uv).r;
  half3 rgb=i.tint.rgb * lerp(.59h,1.46h,saturate(stone*1.17h)) * i.lightHaze.x;
  rgb=lerp(rgb,i.tint.rgb,saturate(i.tint.a));
  return half4(lerp(rgb,_Haze.rgb,i.lightHaze.y),1);
 }
 ENDHLSL
 }
 }
}
