Shader "GraduationProject/VIS005 Landing View"
{
    Properties { _MainTex ("Eighth floor from door sill", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };
            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 ray = input.positionWS - GetCameraPositionWS();
                // Square 140-degree capture, looking down world -Z.
                float2 uv = .5 + float2(-ray.x, ray.y) * (.181985 / max(.001, -ray.z));
                return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, saturate(uv));
            }
            ENDHLSL
        }
    }
}
