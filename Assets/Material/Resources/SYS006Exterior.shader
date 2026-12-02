Shader "GraduationProject/Showcase Exterior"
{
    Properties
    {
        _World ("World", Float) = 2
        _Strength ("Brightness", Float) = 1
        _Escalation ("Escalation", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _World, _Strength, _Escalation;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 color : COLOR;
                float2 motion : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 p : TEXCOORD0;
                half4 paint : TEXCOORD1;
                float type : TEXCOORD2;
                float3 normal : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS;
                o.p = p;
                o.paint = v.color;
                o.normal = v.normalOS;
                o.type = 0;
                if (_World < 3.5)
                {
                    // The night mesh stores its sky and hill on two separate concentric rings.
                    float radius = length(p.xz + float2(0,7));
                    if (abs(radius - 1100) < 0.15 && abs(p.y + 20.8) > 0.15) o.type = 2;
                    if (abs(radius - 1001) < 0.15 && abs(p.y + 20.8) > 0.15) o.type = 1;
                    if (v.motion.x != 0 || (radius > 485 && v.color.a > 0 && v.color.a < 0.999))
                        o.type = -1;
                    p.x += 3.1 * sin((p.z + 9) * .037) + .09 * clamp(p.z + 7, -120, 120);
                }
                o.positionCS = TransformObjectToHClip(p);
                if (_World < 3.5 && unity_OrthoParams.w < .5)
                    o.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * o.positionCS.w +
                        (UNITY_NEAR_CLIP_VALUE - UNITY_RAW_FAR_CLIP_VALUE) * _ProjectionParams.y;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * .1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f *= f * (3 - 2*f);
                return lerp(lerp(Hash(i),Hash(i + float2(1,0)),f.x),
                            lerp(Hash(i + float2(0,1)),Hash(i + 1),f.x),f.y);
            }

            half3 PackedSnow(float3 p, float3 n)
            {
                // Saltation ridges in the same direction as the fluted banks in the mesh.
                float swell = Noise(p.xz * float2(4.8,1.4));
                float ripple = sin(28*p.x + 6*p.z + 5*swell) * .5 + .5;
                float detailFade = saturate(1 - 32 * max(fwidth(p.x),fwidth(p.z)));
                float crystals = (Noise(p.xz*154) - .5) * .045 * detailFade;
                float light = saturate(dot(n,normalize(float3(-.78,.88,-.21))));
                half3 powder = lerp(half3(.59,.69,.76), half3(.96,.97,.96), .29 + .71*light);
                float openSide = 1-smoothstep(-.7,.72,p.x);
                float hallShade = smoothstep(-1.1,1.75,p.z);
                if (p.y < .30)
                {
                    // As the bank thins, irregular islands and grains of snow expose the real floor.
                    float grains = (.52*Noise(p.xz*9.7) + .31*Noise(p.xz*27.6) + .17*Noise(p.xz*83)) - .5;
                    float thickness = p.y + .068*grains;
                    clip(thickness - .027);
                    powder *= lerp(half3(.70,.76,.78),half3(1,1,1),smoothstep(.023,.091,thickness));
                }
                return powder * (.88 + .092*swell + .029*ripple + crystals + .028*openSide - .12*hallShade);
            }

            half3 Sky(float3 p, bool snow)
            {
                float height = saturate(p.y / (640 + max(0,p.y)*.54));
                float2 field = float2(p.z + .33*p.x, p.y + .09*p.z);
                float cloud = .56*Noise(field * float2(.004,.012)) +
                              .29*Noise(field * float2(.009,.026)) + .15*Noise(field*.041);
                if (snow)
                    return lerp(half3(.83,.86,.88), half3(.62,.69,.75), height) +
                        (cloud-.45)*.075;
                half3 blue = lerp(half3(.85,.89,.89),half3(.35,.62,.83),sqrt(height));
                return lerp(blue,half3(.93,.94,.93),smoothstep(.40,.74,cloud)*(.23+.51*height));
            }

            half3 Neighbourhood(Varyings v, bool snow)
            {
                float3 p = v.p;
                float3 n = normalize(cross(ddx(p), ddy(p)));
                float3 viewOS = TransformWorldToObject(_WorldSpaceCameraPos) - p;
                n *= dot(n,viewOS) < 0 ? -1 : 1;
                float radial = length(p.xz + float2(0,7));
                half3 paint = v.paint.rgb;
                half lum = dot(paint,half3(.25,.58,.17));
                bool road = abs(p.x+22)<2.02 || abs(p.x+49)<2.02 || abs(p.x+91)<4.55;
                half3 color;
                if (n.y > .40 && p.y < -18.30)
                {
                    // Daylight removes the triangular baked lamp pools on the asphalt.
                    float seams = Noise(p.xz * .36);
                    color = road ? half3(.46,.47,.47) : half3(.49,.52,.44) + .12*(seams-.5);
                    bool median = abs(p.x+91)<.10 || abs(abs(p.x+91)-4.22)<.10;
                    if (road && median && lum>.29) color = half3(.81,.80,.69);
                }
                else if ((v.paint.a>.001 && v.paint.a<.999) ||
                         (abs(n.y)<.18 && lum<.15 && paint.b>paint.r+.014))
                {
                    // No lit rooms, headlights or little orange islands in the windows.
                    color = lerp(half3(.19,.27,.30),half3(.44,.54,.57),saturate(lum+.14*n.z));
                }
                else if (n.y > .42 && paint.g>paint.r+.016 && paint.g>paint.b+.007)
                    color = half3(.31,.42,.31) * (.77+lum);
                else if (n.y > .4)
                    color = half3(.36,.37,.38) + 1.45*(paint-lum) + .77*(lum-.14);
                else
                    color = half3(.63,.62,.58) + 1.4*(paint-lum) + 1.25*(lum-.16);

                float sun = saturate(dot(n,normalize(float3(.64,.73,-.48))));
                float floorBounce = saturate((p.y+20.8)*.49);
                half3 daylight = color * (.73 + .32*sun + .055*floorBounce);
                if (snow)
                {
                    float cap = smoothstep(.30,.74,n.y);
                    float lay = .5 + .5*Noise(p.xz*.42);
                    daylight = lerp(color*half3(.72,.80,.85),
                        lerp(half3(.71,.78,.82),half3(.93,.94,.94),lay*.55+sun*.4), cap);
                }
                half3 haze = snow ? half3(.81,.85,.87) : half3(.77,.83,.84);
                float distanceFog = 1-exp(-radial * (snow ? .0064 : .0029));
                return lerp(daylight,haze,distanceFog);
            }

            half3 MoonlitSilhouette(Varyings v)
            {
                float3 p = v.p;
                float height = saturate(p.y / 650);
                if (v.type > 1.5)
                    return lerp(half3(.208,.254,.312), half3(.123,.164,.224), height);
                if (v.type > .5) return half3(.164,.201,.252);

                float3 n = normalize(cross(ddx(p), ddy(p)));
                n *= dot(n, TransformWorldToObject(_WorldSpaceCameraPos) - p) < 0 ? -1 : 1;
                float facing = saturate(dot(n, normalize(float3(.47,.84,-.26))));
                bool road = p.y < -18.30 &&
                    (abs(p.x+22)<2.02 || abs(p.x+49)<2.02 || abs(p.x+91)<4.55);
                half3 surface = road ? half3(.088,.103,.131) : half3(.098,.122,.156);
                surface += facing * half3(.024,.029,.035);
                float fog = 1-exp(-length(p.xz + float2(0,7)) * .0031);
                return lerp(surface, half3(.175,.213,.265), fog);
            }

            half4 Frag(Varyings v) : SV_Target
            {
                clip(v.type + .5);
                half3 color;
                bool blackout = _World < 1.5;
                bool snow = _World > 2.5;
                if (blackout) color = MoonlitSilhouette(v);
                else if (_World > 3.5) color = PackedSnow(v.p, normalize(v.normal));
                else if (v.type > 1.5) color = Sky(v.p,snow);
                else if (v.type > .5) color = snow ? half3(.77,.80,.82) : half3(.61,.70,.71);
                else color = Neighbourhood(v,snow);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    color = SRGBToLinear(saturate(color));
                #endif
                float drop = snow || blackout ? 1 : lerp(1,.016,smoothstep(.12,.62,_Escalation));
                return half4(color * (blackout ? 1 : _Strength) * drop,1);
            }
            ENDHLSL
        }
    }
}
