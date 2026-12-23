Shader "Podz/Tavern/SpiceGlass"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 p : SV_POSITION; half3 n : TEXCOORD0; half3 eye : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Output vert(Input v)
            {
                Output o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 world = TransformObjectToWorld(v.p);
                o.p = TransformWorldToHClip(world);
                o.n = TransformObjectToWorldNormal(v.n);
                o.eye = GetWorldSpaceNormalizeViewDir(world);
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.n);
                half3 eye = normalize(i.eye);
                half rim = 1 - saturate(dot(n,eye));
                half glint = pow(saturate(dot(reflect(-eye,n), normalize(half3(-.5,.6,-.6)))), 24);
                return half4(.65,.88,.95, .045 + rim*rim*.55 + glint*.65);
            }
            ENDHLSL
        }
    }
}
