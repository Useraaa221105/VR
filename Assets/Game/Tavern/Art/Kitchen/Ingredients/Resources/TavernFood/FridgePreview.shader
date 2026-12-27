Shader "Podz/Tavern/FridgePreview"
{
    Properties { _BaseMap ("Food atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent+500" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Back ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            CBUFFER_END
            struct Attributes { float4 p:POSITION; float3 n:NORMAL; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 p:SV_POSITION; float2 uv:TEXCOORD0; half light:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = TransformObjectToHClip(v.p.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                float3 viewNormal = TransformWorldToViewDir(TransformObjectToWorldNormal(v.n), true);
                o.light = .65h + .45h * saturate(dot(viewNormal, normalize(float3(-.35, .65, .8))));
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return half4(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * i.light, 1);
            }
            ENDHLSL
        }
    }
}
