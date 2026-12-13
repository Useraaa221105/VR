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

    // Only FloodedCave emits these codes. The other three floors keep their original shading paths.
    half role=i.color.a;
    if(role < .135h || (role > .700h && role < .805h) || (role > .85h && role < .91h))
    {
       float3 eye=GetCameraPositionWS();
       float3 view=normalize(eye-i.world);
       float distanceToEye=distance(eye,i.world);
       half3 result;
       if(role < .135h) {
          half3 weights=pow(max(abs(n),.0001h),4);
          weights/=max(.0001h,dot(weights,half3(1,1,1)));
          half3 rock=(SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,i.world.zy*.61).rgb*weights.x+
                      SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,i.world.xz*.61).rgb*weights.y+
                      SAMPLE_TEXTURE2D(_RockTex,sampler_RockTex,i.world.xy*.61).rgb*weights.z);
          half stone=dot(rock,half3(.25h,.55h,.20h));
          half key=.33h+.61h*saturate(dot(n,normalize(half3(-.38h,.56h,-.58h))));
          half vein=.972h+.028h*sin(i.world.y*1.7+i.world.x*.32+i.world.z*.31+stone*3.1h);
          half lithology=lerp(.42h+stone*2.12h,.94h,saturate(distanceToEye*.004));
          result=i.color.rgb*key*lithology*vein*half3(.98h,1.04h,.68h);
          result+=half3(.016h,.024h,.006h)*saturate(n.y*.4h+.4h);
       } else if(role > .85h) {
          result=i.color.rgb*.78h+half3(.027h,.041h,.023h);
       } else if(role > .75h) {
          float y=i.world.y;
          float time=_Time.y;
          half filaments=.69h+.31h*sin(i.world.x*36+y*-.74+sin(y*.8+time*.4)*.77);
          half sheets=.78h+.22h*sin(i.world.x*13+y*-.81-time*2.45);
          half bubbles=smoothstep(.64h,.96h,sin(y*1.57+time*3.4)*sin(i.world.x*8.3+time*.54));
          result=i.color.rgb*(.72h+.32h*filaments*sheets)+half3(.072h,.087h,.078h)*bubbles;
       } else {
          float2 q=i.world.xz;
          float t=_Time.y;
          float dx=.028*sin(q.x*1.71+q.y*.85-t*1.18)+.018*sin(q.y*3.4+t*.93);
          float dz=.029*sin(q.y*1.29-q.x*.61+t*1.05)+.013*sin(q.x*5.0-q.y*.7+t*1.49);
          float ndv=saturate(dot(normalize(float3(dx,1,dz)),view));
          half sheen=pow(1-ndv,4);
          half glint=pow(saturate(sin(q.x*.86+q.y*1.78-t*.86)*sin(q.y*1.2-q.x*.87+t*.49)),4);
          result=lerp(i.color.rgb*.55h,i.color.rgb*.92h+half3(.019h,.038h,.027h),sheen)
            +half3(.035h,.073h,.057h)*glint*(.34h+.66h*sheen);
       }
       half haze=(1.0h-exp2(-max(0.0,distanceToEye-11)*.0128))*.82h;
       return half4(lerp(result*half3(1.18h,1.08h,.73h),half3(.032h,.078h,.049h),haze),1);
    }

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