Shader "Podz/Atlas Light Shafts"
{
 SubShader
 {
  Tags { "Queue"="Transparent+25" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   Blend One One
   ZWrite Off
   ZTest LEqual
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Input { float4 positionOS:POSITION; half3 normalOS:NORMAL; float2 uv:TEXCOORD0; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Interpolator {
    float4 positionCS:SV_POSITION; float3 world:TEXCOORD0; half3 normal:TEXCOORD1;
    float2 uv:TEXCOORD2; half4 color:COLOR; UNITY_VERTEX_OUTPUT_STEREO
   };
   Interpolator vert(Input i)
   {
    Interpolator o=(Interpolator)0;
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world=TransformObjectToWorld(i.positionOS.xyz);
    o.positionCS=TransformWorldToHClip(o.world);
    o.normal=TransformObjectToWorldNormal(i.normalOS);
    o.uv=i.uv; o.color=i.color;
    return o;
   }
   half4 frag(Interpolator i):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 delta=GetCameraPositionWS()-i.world;
    half angle=saturate(abs(dot(normalize(i.normal),normalize(delta))));
    half edge=smoothstep(.03h,.81h,angle);
    half lengthFade=smoothstep(.04h,.29h,i.uv.x)*(1-smoothstep(.69h,.985h,i.uv.x));
    half softDust=.93h+.07h*sin(i.world.y*2.9h+i.world.x*.31h+_Time.y*.34h);
    half energy=edge*lengthFade*softDust*i.color.a*smoothstep(.40h,1.65h,length(delta));
    return half4(i.color.rgb*energy,0);
   }
   ENDHLSL
  }
 }
}
