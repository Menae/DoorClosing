Shader "GraduationProject/VIS005WiredGlass"
{
    Properties
    {
        _GlassTint ("Glass tint", Color) = (0.44, 0.51, 0.48, 1)
        _WireColor ("Galvanized wire", Color) = (0.42, 0.44, 0.43, 1)
        _Opacity ("Glass opacity", Range(0, 0.2)) = 0.023
        _Dirt ("Surface dirt", Range(0, 1)) = 0.34
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlassTint;
                half4 _WireColor;
                half _Opacity;
                half _Dirt;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            float HashCell(float2 cell)
            {
                float3 q = frac(cell.xyx * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Smudge(float2 uv)
            {
                float2 cell = floor(uv);
                float2 t = smoothstep(0.0, 1.0, frac(uv));
                return lerp(lerp(HashCell(cell), HashCell(cell + float2(1, 0)), t.x),
                            lerp(HashCell(cell + float2(0, 1)), HashCell(cell + 1.0), t.x), t.y);
            }

            // Integrate over the pixel footprint. At a distance the two panes
            // retain the wire's average coverage without a flashing moire pattern.
            float2 StripeIntegral(float2 phase, float duty)
            {
                return floor(phase) * duty + min(frac(phase), duty);
            }

            half WireCoverage(float2 metres)
            {
                const float pitch = 0.0175;
                const float duty = 0.00065 / pitch;
                float2 phase = float2(metres.x + metres.y, metres.y - metres.x)
                             * (0.70710678 / pitch) + duty * 0.5;
                float2 span = max(fwidth(phase), 0.0002);
                float2 wire = saturate((StripeIntegral(phase + span * 0.5, duty)
                                      - StripeIntegral(phase - span * 0.5, duty)) / span);
                return 1.0 - (1.0 - wire.x) * (1.0 - wire.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                const float2 size = float2(0.11, 0.74);
                float2 metres = input.uv * size;
                float2 edge = min(input.uv, 1.0 - input.uv) * size;
                half rim = 1.0 - smoothstep(0.001, 0.013, min(edge.x, edge.y));
                half wipe = Smudge(metres * float2(19.0, 7.0) + float2(2.7, 6.1));
                half streak = Smudge(metres * float2(175.0, 12.0));
                half dirt = _Dirt * (0.045 * wipe * streak + 0.15 * rim * (0.4 + 0.6 * streak));

                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 n = normalize(input.normalWS);
                if (dot(n, view) < 0)
                    n = -n;
                half cosTheta = saturate(dot(n, view));
                half fresnel = 0.028 + 0.24 * Pow4(1.0h - cosTheta) * (1.0h - cosTheta);
                half3 reflected = GlossyEnvironmentReflection(reflect(-view, n), input.positionWS,
                    0.10h + 0.8h * dirt, 1.0h, GetNormalizedScreenSpaceUV(input.positionCS));
                half3 ambient = max(SampleSH(n), 0.0h);
                half soil = saturate(_Opacity + dirt);
                half alpha = fresnel + (1.0h - fresnel) * soil;
                half3 glass = reflected * fresnel + _GlassTint.rgb * (ambient + 0.045h)
                            * soil * (1.0h - fresnel);

                half wire = 0.87h * WireCoverage(metres);
                half3 steel = _WireColor.rgb * (ambient + 0.08h) + 0.10h * reflected;
                return half4(lerp(glass, steel, wire), lerp(alpha, 1.0h, wire));
            }
            ENDHLSL
        }
    }
}
