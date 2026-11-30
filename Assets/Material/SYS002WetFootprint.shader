Shader "GraduationProject/SYS002 Wet Footprint"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                return output;
            }

            float Oval(float2 p, float2 center, float2 size)
            {
                return 1.0 - length((p - center) / size);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv;
                float sole = Oval(p, float2(.5, .69), float2(.45, .285));
                float heel = Oval(p, float2(.47, .21), float2(.34, .19));
                float instep = Oval(p, float2(.36, .43), float2(.23, .21)) * .64;
                float edge = max(sole, max(heel, instep));
                float grain = frac(sin(dot(floor(p * 210), float2(91.7, 63.1))) * 19417.37);
                float mask = smoothstep(.0, .075, edge + (grain - .5) * .11);
                float tread = .44 + .56 * smoothstep(.18, .26, frac(p.y * 15 + abs(.48 - p.x) * .38));
                float3 view = normalize(_WorldSpaceCameraPos - input.positionWS);
                float grazing = pow(1.0 - saturate(view.y), 3.0);
                half3 wet = lerp(half3(.019, .023, .022), half3(.20, .24, .23), grazing);
                return half4(wet, mask * tread * (.52 + .26 * grain));
            }
            ENDHLSL
        }
    }
}
