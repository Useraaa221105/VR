Shader "Podz/Redesign Atmosphere" {
 Properties {
   _RockTex("Weathered rock (CC0)", 2D) = "gray" {}
   [NoScaleOffset] _GrottoWall("Grotto wall albedo", 2D) = "gray" {}
   [NoScaleOffset] _GrottoWallNormal("Grotto wall normal RGB", 2D) = "bump" {}
   [NoScaleOffset] _GrottoWallArm("Grotto wall AO/Roughness", 2D) = "white" {}
   [NoScaleOffset] _GrottoFloor("Grotto floor albedo", 2D) = "gray" {}
   [NoScaleOffset] _GrottoFloorNormal("Grotto floor normal RGB", 2D) = "bump" {}
   [NoScaleOffset] _GrottoFloorArm("Grotto floor AO/Roughness", 2D) = "white" {}
   [NoScaleOffset] _GrottoRock("Grotto mossy rock", 2D) = "gray" {}
   [HideInInspector] _GrottoShore("Grotto origin", Vector) = (0,0,0,0)
   [HideInInspector] _GrottoActive("Grotto use", Float) = 0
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

 TEXTURE2D(_GrottoWall); SAMPLER(sampler_GrottoWall);
 TEXTURE2D(_GrottoFloor); SAMPLER(sampler_GrottoFloor);
 TEXTURE2D(_GrottoWallNormal); SAMPLER(sampler_GrottoWallNormal);
 TEXTURE2D(_GrottoFloorNormal); SAMPLER(sampler_GrottoFloorNormal);
 TEXTURE2D(_GrottoWallArm); SAMPLER(sampler_GrottoWallArm);
 TEXTURE2D(_GrottoFloorArm); SAMPLER(sampler_GrottoFloorArm);
 TEXTURE2D(_GrottoRock); SAMPLER(sampler_GrottoRock);
 float4 _GrottoShore;
 float _GrottoActive;
 half3 GrottoHaze(half3 color, float3 p, float3 eye)
 {
     float3 ray=p-eye;
     float len=length(ray);
     half back=smoothstep(7.0,53.0,len);
     half shaft=exp2(-dot((p.xz-float2(-10,25))*float2(.036,.048),
                           (p.xz-float2(-10,25))*float2(.036,.048)));
     half vertical=lerp(.72h,1.0h,smoothstep(-1.2,16.0,p.y));
     half3 mist=lerp(half3(.010h,.024h,.019h),half3(.105h,.44h,.32h),shaft*vertical);
     return lerp(color,mist,back*(.26h+shaft*.30h));
 }
 half GrottoNoise(float2 uv)
 {
     float2 cell=floor(uv),f=frac(uv); f=f*f*(3-2*f);
     float4 a=frac(sin(float4(dot(cell,float2(37.21,71.7)),dot(cell+float2(1,0),float2(37.21,71.7)),
         dot(cell+float2(0,1),float2(37.21,71.7)),dot(cell+1,float2(37.21,71.7))))*4375.123);
     return lerp(lerp(a.x,a.y,f.x),lerp(a.z,a.w,f.x),f.y);
 }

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

    if(_GrottoActive > .5 && (role < .135h || (role>.70h && role<.805h) || (role>.922h && role<.947h)))
    {
      float3 p=i.world-_GrottoShore.xyz, eye=GetCameraPositionWS()-_GrottoShore.xyz;
      float3 v=normalize(eye-p);
      const half3 keyDir=half3(-.42h,.67h,.46h);
      half window=smoothstep(-11,-5,p.z)*(1-smoothstep(8,14,abs(p.x)));
      if(role>.922h)
      {
          half h=i.color.b;
          half gills=smoothstep(.40h,.68h,h)*(1.0h-smoothstep(.83h,.99h,h));
          half cap=smoothstep(.60h,.83h,h);
          half radial=atan2(n.x,n.z)*13.0h;
          half striation=.7h+.3h*cos(radial+p.y*.5);
          half speck=GrottoNoise(p.xz*15+p.y*.4);
          half3 stem=half3(.063h,.128h,.075h)*(.6h+.4h*saturate(dot(n,keyDir)));
          half3 cool=lerp(half3(.034h,.92h,.69h),half3(.34h,.89h,.44h),i.color.r);
          half3 c=lerp(stem,half3(.034h,.16h,.157h)*(.54h+speck*.52h),cap)
                    +cool*gills*i.color.g*striation*(.38h+.54h*saturate(-n.y))
                    +cool*cap*smoothstep(.82h,.98h,speck)*.18h;
          return half4(GrottoHaze(c,p,eye),1);
      }
      if(role>.75h)
      {
          float u=p.x, y=p.y, t=_Time.y;
          half streams=GrottoNoise(float2(u*7.2,y*.35+t*4.8));
          half turbulence=GrottoNoise(float2(u*2.5-p.y*.09,y*.86+t*6.6));
          half lace=smoothstep(.48h,.86h,streams*turbulence+.23h);
          half impact=(1-smoothstep(-1.25h,1.7h,y));
          half3 c=lerp(half3(.024h,.101h,.089h),half3(.61h,.88h,.74h),lace*.45h+impact*.42h);
          c+=half3(.14h,.29h,.23h)*smoothstep(.67h,.96h,streams)*.55h;
          return half4(GrottoHaze(c,p,eye),1);
      }
      if(role>.70h)
      {
          float t=_Time.y;
          float2 q=p.xz;
          float drift=GrottoNoise(q*.66)*3.1; float2 waves=float2(sin(dot(q,float2(2.6,1.15))-t*1.71+drift),sin(dot(q,float2(-1.8,3.2))+t*1.13-drift));
          float3 wn=normalize(float3(waves.x*.077+waves.y*.018,1,waves.y*.065));
          half fresnel=pow(1-saturate(dot(wn,v)),4);
          half shimmer=GrottoNoise(q*4.2+t*.45)*GrottoNoise(q*9.1-t*.63); half reflected=pow(saturate(dot(reflect(-v,wn),normalize(half3(.20h,.25h,.76h)))),16)*(.24h+shimmer*.76h);
          half2 wake=(q-float2(8.65,22.66))*half2(.38h,.75h);
          half contact=1-smoothstep(.19h,1.55h,length(wake));
          half wakeBands=GrottoNoise(q*3.1+t*.95)*(sin(length(wake)*29-t*4.0)*.24h+.76h);
          half3 shallows=half3(.011h,.066h,.035h);
          half3 depth=half3(.004h,.028h,.023h);
          half shore=1-smoothstep(.5,8.0,p.z);
          if(p.y>-.45)shore=.73h;
          half3 c=lerp(depth,shallows,shore)+fresnel*half3(.039h,.13h,.134h)
                    +reflected*half3(.188h,.41h,.37h)
                    +contact*smoothstep(.18h,.74h,wakeBands)*half3(.28h,.58h,.46h);
          return half4(GrottoHaze(c,p,eye),1);
      }
      half masonry=step(.126h,role);
      if(p.z>-10.20 || masonry>.5h)
      {
          half isFloor=step(.82h,abs(n.y))*(1-masonry)*step(-5.8,p.z)*step(p.z,1.0)*step(-.48,p.y)*step(p.y,.48);
          float2 axis=abs(n.x)>abs(n.z)?float2(-p.z,p.y):p.xy;
          float2 uv=isFloor>.5h?p.xz*.68:axis*.42;
          half3 albedo;half3 normalTex;half3 arm;
          if(isFloor>.5h)
          {
             albedo=SAMPLE_TEXTURE2D(_GrottoFloor,sampler_GrottoFloor,uv).rgb;
             normalTex=SAMPLE_TEXTURE2D(_GrottoFloorNormal,sampler_GrottoFloorNormal,uv).rgb;
             arm=SAMPLE_TEXTURE2D(_GrottoFloorArm,sampler_GrottoFloorArm,uv).rgb;
          }
          else if(masonry>.5h)
          {
             albedo=SAMPLE_TEXTURE2D(_GrottoWall,sampler_GrottoWall,uv).rgb;
             normalTex=SAMPLE_TEXTURE2D(_GrottoWallNormal,sampler_GrottoWallNormal,uv).rgb;
             arm=SAMPLE_TEXTURE2D(_GrottoWallArm,sampler_GrottoWallArm,uv).rgb;
             half mistMoss=saturate(.98h-p.y*.19h + (GrottoNoise(p.xz*.87+p.y*.28)-.50h)*1.49h);
             half3 mossRock=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,uv*.81).rgb;
             half colonized=mistMoss*smoothstep(.19h,.69h,mossRock.g*2.7h+arm.r*.077h);
             albedo=lerp(albedo,lerp(albedo*.37h,mossRock*half3(.88h,1.36h,.62h),.79h),colonized);
          }
          else
          {
             half3 nn=abs(n);
             float2 rockUV=nn.y>max(nn.x,nn.z)?p.xz*.66:axis*.66;
             albedo=SAMPLE_TEXTURE2D(_GrottoRock,sampler_GrottoRock,rockUV).rgb;
             normalTex=half3(.5h,.5h,1);arm=half3(.83h,.63h,0);
          }
          half3 t=normalize(abs(n.y)>.82h||abs(n.z)>abs(n.x)?cross(half3(0,1,.001h),n)+half3(.001h,0,0):cross(n,half3(0,1,0)));
          if(isFloor>.5h)t=normalize(half3(1,0,0)-dot(half3(1,0,0),n)*n);
          half3 b=normalize(cross(n,t));
          half3 bumped=normalize(n+(t*(normalTex.x*2-1)+b*(normalTex.y*2-1))*.62h);
          float3 key0=p-float3(-4.3,2.1,1.25);
          float3 key1=p-float3(5.1,2.1,2.75);
          half focus=rcp(1+dot(key0,key0)*.21)*1.19h+rcp(1+dot(key1,key1)*.15)*.84h;
          half key=.27h+.70h*saturate(dot(bumped,keyDir));
          half green=saturate((albedo.g-albedo.r*.82h)*10.6h);
          half3 baseColor=albedo*(.54h+.46h*arm.r)*lerp(half3(.91h,.99h,.69h),half3(.67h,1.39h,.56h),green);
          half wet=pow(saturate(dot(reflect(-v,bumped),keyDir)),lerp(34.0h,8.0h,arm.g));
          half3 tint=lerp(half3(.73h,.91h,.92h),half3(.49h,1.07h,1.02h),saturate(focus+.18h));
          half3 c=baseColor*key*tint*(.75h+focus*1.05h)
                  +half3(.06h,.21h,.18h)*wet*(.4h+focus)*lerp(.34h,.89h,isFloor);
          if(masonry>.5h)c*=i.color.rgb;
          if(masonry<.5h && isFloor<.5h){half flank=GrottoNoise(p.xz*.31+p.y*.33); c*=lerp(.48h,.91h,flank)*lerp(.18h,.91h,(1-smoothstep(7,38,p.y)));}
          return half4(GrottoHaze(c,p,eye),1);
      }
    }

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