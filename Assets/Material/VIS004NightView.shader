Shader "GraduationProject/Exterior Night View"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4 color : COLOR;
                float2 motion : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                half emission : TEXCOORD2;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 p = input.positionOS;
                // Vehicles wrap behind the outermost houses, well outside the side-facing view.
                float speed = input.motion.x, phase = input.motion.y;
                p.z += sign(speed) * (frac(phase + abs(speed) * _Time.y / 960.0) - phase) * 960.0;
                p.x += 3.1 * sin((p.z + 9.0) * 0.037) + 0.09 * clamp(p.z + 7.0, -120.0, 120.0);
                output.positionOS = p;
                output.positionCS = TransformObjectToHClip(p);
                // Infinite-far perspective for the vista only. The affine clip-space
                // depth preserves occlusion between long road strips and small windows.
                if (unity_OrthoParams.w < 0.5)
                    output.positionCS.z = UNITY_RAW_FAR_CLIP_VALUE * output.positionCS.w +
                        (UNITY_NEAR_CLIP_VALUE - UNITY_RAW_FAR_CLIP_VALUE) * _ProjectionParams.y;
                #if defined(UNITY_COLORSPACE_GAMMA)
                    output.color = input.color.rgb;
                #else
                    output.color = SRGBToLinear(input.color.rgb);
                #endif
                // Intensity is authored independently of colour temperature.
                // Alpha 255 belongs to the original mesh with no HDR lights.
                output.emission = input.color.a < 0.999 ? input.color.a : 0;
                output.color *= exp2(4.4 * output.emission);
                return output;
            }
            float Hash(float2 uv)
            {
                float3 q = frac(float3(uv.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Grain(float2 uv)
            {
                float2 f = frac(uv);
                f *= f * (3.0 - 2.0 * f);
                float2 a = floor(uv);
                return lerp(lerp(Hash(a), Hash(a + float2(1,0)), f.x),
                            lerp(Hash(a + float2(0,1)), Hash(a + 1), f.x), f.y);
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 p = input.positionOS;
                half3 color = input.color;
                if (input.emission < 0.01 && p.y < 0 && p.x > -400.0 && abs(p.z) < 465.0)
                {
                    float3 n = abs(normalize(cross(ddx(p), ddy(p))));
                    float2 uv = n.y > 0.35 ? p.xz : float2(n.x > n.z ? p.z : p.x, p.y);
                    float variation = Grain(uv * float2(0.47, 0.21)) - 0.5;
                    float detail = Grain(uv * float2(2.3, 1.38)) - 0.5;
                    float filter = saturate(1.0 - 1.3 * max(fwidth(uv.x), fwidth(uv.y)));
                    color *= 1.0 + 0.32 * variation + 0.22 * detail * filter;
                }
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
