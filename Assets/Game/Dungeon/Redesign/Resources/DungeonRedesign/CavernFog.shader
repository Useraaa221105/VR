Shader "Podz/Redesign Atmosphere" {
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
 struct Attributes { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Varyings { float4 positionHCS:SV_POSITION; half3 normalWS:TEXCOORD0; half4 color:COLOR; half fog:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
 Varyings vert(Attributes i) {
    Varyings o=(Varyings)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionHCS=TransformObjectToHClip(i.positionOS.xyz); o.normalWS=TransformObjectToWorldNormal(i.normalOS);
    o.color=i.color; o.fog=ComputeFogFactor(o.positionHCS.z); return o;
 }
 half4 frag(Varyings i, FRONT_FACE_TYPE side:FRONT_FACE_SEMANTIC):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(side,1,-1);
    half lit=.66h+.34h*saturate(dot(n,normalize(half3(-.4h,.87h,-.27h))))+.12h*saturate(n.y);
    return half4(MixFog(i.color.rgb*lit,i.fog),1);
 }
 ENDHLSL
 }
 }
}