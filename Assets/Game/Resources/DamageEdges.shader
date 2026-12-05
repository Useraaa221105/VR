Shader "Podz/DamageEdges"
{
    Properties { _Tint ("Tint", Color) = (1, 0, 0, 0) }
    SubShader
    {
        Tags { "Queue"="Transparent+250" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Input { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Output { float4 position : SV_POSITION; float4 screen : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            fixed4 _Tint;
            Output vert(Input input)
            {
                Output output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.position = UnityObjectToClipPos(input.vertex);
                output.screen = ComputeNonStereoScreenPos(output.position);
                return output;
            }
            fixed4 frag(Output input) : SV_Target
            {
                float2 edge = abs(input.screen.xy / input.screen.w * 2 - 1);
                fixed4 tint = _Tint;
                tint.a *= smoothstep(.57, .99, max(edge.x, edge.y));
                return tint;
            }
            ENDCG
        }
    }
}