Shader "Podz/Reference Grotto Spray"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes
            {
               float4 p:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;
               UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
               float4 p:SV_POSITION; half4 color:COLOR; float2 uv:TEXCOORD0;
               UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes i)
            {
                Varyings o=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p=TransformObjectToHClip(i.p.xyz); o.color=i.color; o.uv=i.uv;
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv=i.uv*2.0-1.0;
                half a=saturate(1.0h-dot(uv,uv));
                return half4(i.color.rgb, i.color.a*a*a*.70h);
            }
            ENDHLSL
        }
    }
}