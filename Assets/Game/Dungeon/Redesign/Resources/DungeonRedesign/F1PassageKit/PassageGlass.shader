Shader "Podz/F1 Passage Glass"
{
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
 Pass{
 Tags{"LightMode"="UniversalForward"} Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float4 pos:POSITION;half3 n:NORMAL;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V{float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 n:TEXCOORD1;half4 color:TEXCOORD2;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(A i){V o=(V)0;UNITY_SETUP_INSTANCE_ID(i);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.world=TransformObjectToWorld(i.pos.xyz);o.pos=TransformWorldToHClip(o.world);o.n=TransformObjectToWorldNormal(i.n);o.color=i.color;return o;}
 half4 frag(V i):SV_Target{UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);half fresnel=1-saturate(abs(dot(normalize(i.n),normalize(GetCameraPositionWS()-i.world))));fresnel*=fresnel;return half4(half3(.22h,.105h,.026h)+fresnel*half3(.33h,.27h,.14h),.10h+.20h*fresnel);}
 ENDHLSL
 }
 }
}