Shader "Podz/Redesign Atmosphere" {
 Properties {
   _RockTex("Weathered rock (CC0)", 2D) = "gray" {}
   _SoilTex("Rock and gravel (CC0)", 2D) = "gray" {}
 }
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
 TEXTURE2D(_RockTex); SAMPLER(sampler_RockTex);
 TEXTURE2D(_SoilTex); SAMPLER(sampler_SoilTex);
 struct Attributes { float4 positionOS:POSITION; half3 normalOS:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct Varyings {
    float4 positionHCS:SV_POSITION; half3 normalWS:TEXCOORD0; half4 color:COLOR; half fog:TEXCOORD1;
    float3 world:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO
 };
 Varyings vert(Attributes i) {
    Varyings o=(Varyings)0; UNITY_SETUP_INSTANCE_ID(i); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.world=TransformObjectToWorld(i.positionOS.xyz);
    o.positionHCS=TransformWorldToHClip(o.world); o.normalWS=TransformObjectToWorldNormal(i.normalOS);
    o.color=i.color; o.fog=ComputeFogFactor(o.positionHCS.z); return o;
 }
 half4 frag(Varyings i, FRONT_FACE_TYPE side:FRONT_FACE_SEMANTIC):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 n=normalize(i.normalWS)*IS_FRONT_VFACE(side,1,-1);
    half3 nn=abs(n);
    half light=.51h+.45h*saturate(dot(n,normalize(half3(-.43h,.84h,-.36h))))+.13h*saturate(n.y);
    float2 uv=nn.y>max(nn.x,nn.z)?i.world.xz:(nn.x>nn.z?i.world.zy:i.world.xy);
    half3 color=i.color.rgb;
    if(i.color.a < .57h) {
       // Dominant-axis projection needs one texture fetch, with a lower contrast at distance.
       half3 grain;
       if(i.color.a < .30h) grain=SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,uv*.52).rgb;
       else grain=SAMPLE_TEXTURE2D(_SoilTex,sampler_SoilTex,uv*.64).rgb;
       half value=dot(grain,half3(.25h,.50h,.25h));
       half strength=lerp(.93h,.45h,saturate(distance(i.world,GetCameraPositionWS())*.011h));
       color*=lerp(.88h,.64h+value*1.32h,strength);
       // Low ambient bounce over ledges; damp recesses and faces have less diffuse lift.
       light*=lerp(.81h,1.04h,saturate(n.y*.7h+.26h));
    } else if(i.color.a < .81h) {
       float w=sin(i.world.x*2.9 + i.world.z*1.7 + i.world.y*1.6 + _Time.y*.7);
       float k=sin(i.world.z*3.15 - i.world.x*.92 - _Time.y*.47);
       half foam=smoothstep(.70h,.99h,w*k);
       color*=.83h+.12h*(.5h+w*.5h)+foam*.18h;
       light=max(light,.72h);
    } else {
       half grain=.94h+.06h*sin(i.world.x*.63+i.world.y*.88)*sin(i.world.z*.86-i.world.y*.35);
       color*=grain;
    }
    return half4(MixFog(color*light,i.fog),1);
 }
 ENDHLSL
 }
 }
}