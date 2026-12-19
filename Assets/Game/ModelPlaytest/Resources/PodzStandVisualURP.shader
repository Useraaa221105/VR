Shader "Podz/Stand Visual URP"
{
    Properties
    {
        [NoScaleOffset] _Detail("Baked wear and grain", 2D) = "white" {}
        [MainColor] _BaseColor("Model tint", Color) = (1,1,1,1)
        _ReferenceStyle("Reference material (0 legacy / 1 dragon / 2 basilisk)", Float) = 0
        _FlashTint("Flash tint (alpha = strength)", Color) = (1,1,1,0)
        _EmissionColor("Hunt cue", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        LOD 180
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _FlashTint; half4 _EmissionColor;
            half _ReferenceStyle;
        CBUFFER_END
        TEXTURE2D(_Detail);
        SAMPLER(sampler_Detail);
        ENDHLSL

        Pass
        {
            Name "MonstersForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex StandVert
            #pragma fragment StandFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct StandInput
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 tex : TEXCOORD0;
                half2 gloss : TEXCOORD1;
                half2 profile : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct StandVarying
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 tex : TEXCOORD2;
                half4 tintProfile : TEXCOORD3;
                half2 gloss : TEXCOORD4;
                half4 fogVertexLight : TEXCOORD5;
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord : TEXCOORD6;
                #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            StandVarying StandVert(StandInput v)
            {
                StandVarying o = (StandVarying)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tex = v.tex;
                o.gloss = v.gloss;
                o.tintProfile = half4(v.color.rgb, v.profile.x);
                o.fogVertexLight.x = ComputeFogFactor(pos.positionCS.z);
                #if defined(_ADDITIONAL_LIGHTS_VERTEX) && !USE_CLUSTER_LIGHT_LOOP
                o.fogVertexLight.yzw = VertexLighting(pos.positionWS, o.normalWS);
                #endif
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                o.shadowCoord = GetShadowCoord(pos);
                #endif
                return o;
            }

            half3 StandDirect(Light light, half3 normalWS, half3 viewWS, half3 diffuse, half3 specColor, half smoothness)
            {
                half nl = saturate(dot(normalWS, light.direction));
                half3 halfVec = SafeNormalize(light.direction + viewWS);
                half nh = saturate(dot(normalWS, halfVec));
                // One cheap adjustable Blinn lobe; no reflection texture or extra wear sample.
                half shape = pow(max(nh, .001h), lerp(6.0h, 52.0h, smoothness));
                half3 lobes = diffuse + specColor * shape * lerp(.35h, 1.65h, smoothness);
                return lobes * light.color * (half)(light.distanceAttenuation * light.shadowAttenuation) * nl;
            }

            half4 StandFrag(StandVarying i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                const half4 wear = SAMPLE_TEXTURE2D(_Detail, sampler_Detail, i.tex);
                const half profile = i.tintProfile.a;
                half3 tint = i.tintProfile.rgb * _BaseColor.rgb;
                half3 albedo = tint * lerp(.68h, 1.08h, wear.r);
                half smoothness = i.gloss.y * lerp(.54h, 1.0h, wear.r);
                half metal = i.gloss.x;
                half ao = lerp(.83h, 1.0h, wear.r);
                if (profile > .6h && profile < 1.4h)
                {
                    albedo = tint * lerp(.39h, 1.21h, wear.g);
                    smoothness = lerp(.085h, .164h, wear.g);
                    ao = lerp(.61h, .97h, wear.g);
                }
                else if (profile > 1.6h && profile < 2.4h)
                {
                    half rust = smoothstep(.53h, .84h, wear.b);
                    albedo = lerp(albedo, albedo * half3(1.43h, .78h, .54h), rust * .56h);
                    smoothness *= 1.0h - rust * .59h;
                    metal *= 1.0h - rust * .48h;
                }
                else if (profile > 2.6h)
                {
                    half groove = wear.a * .62h + wear.r * .38h;
                    albedo *= lerp(.77h, 1.07h, groove);
                    ao *= lerp(.75h, 1.0h, groove);
                }
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                half3 normalWS = NormalizeNormalPerPixel(i.normalWS);
                half3 viewWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 diffuse = albedo * lerp(1.0h, .58h, metal);
                half3 specColor = lerp(half3(.048h,.048h,.048h), max(albedo, half3(.08h,.08h,.08h)), metal);
                half3 ambient = max(SampleSH(normalWS), half3(.035h,.035h,.035h));
                half3 color = diffuse * ao * (ambient + i.fogVertexLight.yzw);

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord = i.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #else
                float4 shadowCoord = 0;
                #endif
                const half4 shadowMask = half4(1,1,1,1);
                if (_ReferenceStyle > .5h)
                {
                    // The approved stand was rendered in Gamma/Built-in. Palette values and
                    // procedural wear are baked as display colors there; light them in linear URP.
                    half3 pigment = SRGBToLinear(saturate(albedo));
                    inputData.positionCS = i.positionCS;
                    inputData.normalWS = normalWS;
                    inputData.viewDirectionWS = viewWS;
                    inputData.shadowCoord = shadowCoord;
                    inputData.shadowMask = shadowMask;
                    inputData.fogCoord = i.fogVertexLight.x;
                    inputData.vertexLighting = i.fogVertexLight.yzw;
                    // Soft reference bounce local to this material. Direct light and shadows
                    // still come from the room and this adds no lights to the scene.
                    const half3 fillVector = half3(-.48h, .83h, .29h);
                    half fill = saturate(dot(normalWS, fillVector) * .5h + .5h);
                    half3 fillTint = _ReferenceStyle > 1.5h ? half3(1.05h, 1.0h, .9h) : half3(1.05h, .94h, .92h);
                    half floor = _ReferenceStyle > 1.5h ? lerp(.28h, .80h, fill) : lerp(.21h, .54h, fill);
                    inputData.bakedGI = max(SampleSH(normalWS), floor * fillTint);
                    SurfaceData surface = (SurfaceData)0;
                    surface.albedo = pigment;
                    surface.metallic = metal;
                    surface.smoothness = smoothness;
                    surface.normalTS = half3(0,0,1);
                    surface.occlusion = ao;
                    surface.alpha = 1.0h;
                    half3 referenceLit = UniversalFragmentPBR(inputData, surface).rgb;
                    referenceLit = lerp(referenceLit, referenceLit * _FlashTint.rgb + .19h * _FlashTint.rgb, saturate(_FlashTint.a));
                    return half4(MixFog(referenceLit + _EmissionColor.rgb * .26h, i.fogVertexLight.x), 1.0h);
                }
                Light mainLight = GetMainLight(shadowCoord, i.positionWS, shadowMask);
                color += StandDirect(mainLight, normalWS, viewWS, diffuse, specColor, smoothness);
                #if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
                {
                    CLUSTER_LIGHT_LOOP_SUBTRACTIVE_LIGHT_CHECK
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                    color += StandDirect(light, normalWS, viewWS, diffuse, specColor, smoothness);
                }
                #endif
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light light = GetAdditionalLight(lightIndex, i.positionWS, shadowMask);
                    color += StandDirect(light, normalWS, viewWS, diffuse, specColor, smoothness);
                LIGHT_LOOP_END
                #endif
                color = lerp(color, color * _FlashTint.rgb + .19h * _FlashTint.rgb, saturate(_FlashTint.a));
                return half4(MixFog(color + _EmissionColor.rgb * .26h, i.fogVertexLight.x), 1.0h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "StandShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct ShadowIn
            {
                float4 positionOS:POSITION;
                float3 normalOS:NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct ShadowOut
            {
                float4 positionCS:SV_POSITION;
            };
            ShadowOut ShadowVertex(ShadowIn v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 direction = normalize(_LightPosition - positionWS);
                #else
                float3 direction = _LightDirection;
                #endif
                ShadowOut o;
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, direction)));
                return o;
            }
            half4 ShadowFragment(ShadowOut i):SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "StandDepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing
            struct DepthIn
            {
                float4 positionOS:POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct DepthOut
            {
                float4 positionCS:SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            DepthOut DepthVertex(DepthIn v)
            {
                DepthOut o = (DepthOut)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }
            half4 DepthFragment(DepthOut i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }
}
