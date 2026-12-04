Shader "GraduationProject/Abandoned Entrance"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 position : POSITION; half4 color : COLOR; };
            struct Varyings { float4 clip : SV_POSITION; float3 local : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(v.position.xyz);
                o.local = v.position.xyz;
                o.color = v.color;
                return o;
            }
            float hash(float3 p) { return frac(sin(dot(p, float3(37.1, 83.7, 17.9))) * 4376.181); }
            float noise2(float2 p)
            {
                float2 cell = floor(p), f = frac(p);
                f = f*f*(3-2*f);
                return lerp(lerp(hash(float3(cell,0)), hash(float3(cell+float2(1,0),0)), f.x),
                    lerp(hash(float3(cell+float2(0,1),0)), hash(float3(cell+1,0)), f.x), f.y);
            }
            float patches(float2 p)
            {
                return .55*noise2(p)+.29*noise2(p*2.83+9)+.16*noise2(p*7.17-4);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.local;
                float grain = hash(floor(p * 290));
                float kind = i.color.a;
                half3 surface = i.color.rgb * (.87 + .16 * grain);
                if (kind < .42) // Plaster and ceiling share water paths at their joint.
                {
                    float2 uv = kind > .2 ? p.xz : float2(p.z+p.x*.9, p.y);
                    float water = patches(uv*2.7) + .18*noise2(uv*float2(19,1.7));
                    float rim = smoothstep(.40,.62,water);
                    float mould = smoothstep(.53,.77,water + .065*grain);
                    surface *= lerp(half3(1,.98,.89),half3(.52,.46,.36),rim);
                    surface *= lerp(half3(1,1,1),half3(.24,.29,.26),mould);
                }
                else if (kind < .62) // Silt in floor joints, darker damp islands below the leak.
                {
                    float grit = patches(p.xz*4.3);
                    float joint = smoothstep(.015,.038,abs(frac(p.x*5.2)-.5));
                    surface *= (.30+.70*joint)*lerp(1.23,.26,smoothstep(.41,.66,grit));
                }
                else if (kind < .75) // Fibres on the exposed backing and hanging paper.
                    surface *= .64+.5*patches(p.zy*float2(23,5));
                float depth = lerp(.31,1.06,smoothstep(-3.45,-.45,p.z));
                return half4(surface * depth, 1);
            }
            ENDHLSL
        }
    }
}
