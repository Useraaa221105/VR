Shader "Podz/Tavern/PrepSurface"
{
    Properties
    {
        _BaseMap ("Finished food", 2D) = "white" {}
        _BaseColor ("Fresh cut", Color) = (1,1,1,1)
        _Grain ("Vegetable, meat or jelly", Float) = 0
        _InitialTile ("Unfinished atlas offset", Vector) = (0,0,0,0)
        _Mode ("Brush, rinse, crack or sear", Float) = 0
        _Stage ("Progress", Float) = 1
        _Strike ("Shell contacts", Vector) = (0,0,0,0)
        _Grate ("Across grill bars", Vector) = (1,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST, _InitialTile, _Strike, _Grate, _BaseColor;
                float _Mode, _Stage, _Grain;
            CBUFFER_END
            struct Attributes
            {
                float3 p : POSITION;
                float3 n : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 p : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 local : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 view : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float dent(float2 d)
            {
                float h = saturate(1 - dot(d,d) / (.046 * .046));
                return h*h;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                if (_Mode == 2)
                {
                    // Each impact pushes in the top of the shell. Leave its resting face intact.
                    float d = dent(v.p.xz - _Strike.xy) + step(.99, _Stage) * dent(v.p.xz - _Strike.zw);
                    v.p.y -= .011 * d * smoothstep(.018,.05,v.p.y);
                }
                o.local = v.p;
                o.uv = v.uv;
                float3 world = TransformObjectToWorld(v.p);
                o.p = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(v.n);
                o.view = GetWorldSpaceNormalizeViewDir(world);
                return o;
            }

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half3 wet(half3 color, float2 uv, half3 normal, half3 eye)
            {
                // Sparse beads with a shaded lower rim and small specular pin lights.
                float2 grid = uv * float2(6,5);
                float k = hash(floor(grid));
                float2 d = frac(grid) - .5 + .45*(float2(k, frac(k*7.4))-.5);
                d /= .085 + .118*k;
                float rr = dot(d,d);
                half drop = smoothstep(.25,.35,k) * (1-smoothstep(.65,1.15,rr));
                float2 glint = d - float2(-.32,.28);
                half spot = 1-smoothstep(.02,.18,dot(glint,glint));
                half3 bead = color*(1.04-.67*saturate(rr)) + half3(.035,.18,.26) + .84*spot;
                half fresnel = 1-saturate(dot(eye,normal));
                half shine = pow(saturate(dot(reflect(-eye,normal),normalize(half3(-.4,.88,.23)))),22);
                return lerp(color,bead,drop) + half3(.35,.65,.82)*(.38*fresnel*fresnel+.54*shine);
            }

            float fracture(float2 d)
            {
                float kink = abs(frac(d.y*68 + .3)-.5);
                float seam = abs(d.x - d.y*.28 + .013*(kink-.25));
                float fork = abs(d.y + d.x*.64 + .009*(abs(frac(d.x*77)-.5)-.25));
                return min(seam, fork + .65*max(0,length(d)-.032)) + max(0,length(d)-.048);
            }

            half3 shell(float3 local, half3 enamel, half3 flesh)
            {
                float2 d = local.xz - _Strike.xy;
                float2 e = local.xz - _Strike.zw;
                float crack = fracture(d);
                float openArea = length(d) - .011;
                if (_Stage >= .99)
                {
                    // Damage is cumulative even if the second hammer aim is elsewhere.
                    crack = min(crack,fracture(float2(e.y,-e.x)));
                    openArea = min(openArea,min(length(e)-.037, length(local.xz*float2(.64,1))-.034));
                }
                half3 fractured = lerp(half3(.052,.009,.004), enamel, smoothstep(.001,.002,crack));
                fractured += half3(.46,.24,.055)*(1-smoothstep(0,.001,abs(crack-.0024)));
                float noise = abs(frac(d.y*68+.3)-.5);
                float edge = openArea + .009*(noise-.25) + .003*sin(local.x*401);
                half3 broken = lerp(flesh,fractured,smoothstep(-.001,.001,edge));
                return lerp(enamel,broken,smoothstep(.011,.025,local.y));
            }

            half3 sear(float3 local, half3 raw)
            {
                // Spacing in metres from the forged trivet in build_grill.py.
                float pitch = (dot(local,_Grate.xyz)+_Grate.w)/.0295;
                float x = abs(frac(pitch+.5)-.5) + .032*sin(local.z*335);
                half crust = smoothstep(.05,1,_Stage);
                half marks = (1-smoothstep(.094,.19,x))*smoothstep(.3,1,_Stage);
                half ash = smoothstep(1.14,2,_Stage);
                half3 roast = raw*half3(.66,.52,.29) + half3(.18,.065,.006);
                half3 color = lerp(raw,roast,crust)*(1-.87*marks);
                return lerp(color,half3(.029,.016,.012)*(1-.77*marks),ash);
            }

            // Planar cut-cap UV only; never apply grain to the exported Blender skin.
            half3 freshCut(float2 uv)
            {
                float2 p = uv - .5;
                float r = length(p * float2(.95,1.07));
                float ripples = sin(68*r + 1.1*sin(13*p.y));
                half3 base = _BaseColor.rgb;
                if (_Grain > 1.5) return base * (.99 + .055*ripples) + half3(.022,.033,.003)*(1-smoothstep(.03,.31,r));
                if (_Grain > .5)
                {
                    float fibre = sin(64*p.y + 4.2*sin(8*p.x + 1.8*p.y));
                    return lerp(base*.91, lerp(base,half3(1,.82,.56),.20), smoothstep(.24,.91,fibre));
                }
                return base * (.96 + .04*ripples) + half3(.018,.009,.002)*(1-smoothstep(.04,.27,r));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 n = normalize(i.normal);
                half3 eye = normalize(i.view);
                half3 color;
                if (_Mode > 3.5) color = freshCut(i.uv);
                else color = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,TRANSFORM_TEX(i.uv,_BaseMap)).rgb;
                if (_Mode == 3) color = sear(i.local,color);
                else if (_Mode < 2.5)
                {
                    half3 raw = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv*_BaseMap_ST.xy+_InitialTile.xy).rgb;
                    if (_Mode == 2) color = shell(i.local,raw,color);
                    else
                    {
                        float grit = hash(floor(i.uv * 30));
                        float sweep = _Mode == 0 ? 1-i.uv.x : length(i.uv-.5)*1.42;
                        float border = .07 + .83*sweep + .1*(grit-.5);
                        half mask = smoothstep(border-.04,border+.04,_Stage);
                        if (_Mode == 1) color = wet(color,i.uv+i.local.y*4,n,eye);
                        color = lerp(raw*lerp(.68,1,grit),color,mask);
                    }
                }
                Light key = GetMainLight();
                half3 ambient = max(SampleSH(n),half3(.36,.29,.24));
                half3 light = ambient + key.color*saturate(dot(n,key.direction)) + .34*saturate(n.y);
                return half4(color*min(light,1.55),1);
            }
            ENDHLSL
        }
    }
}
