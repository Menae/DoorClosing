Shader "GraduationProject/Showcase Spindrift"
{
    Properties
    {
        _Strength ("Brightness", Float) = 1
        _Escalation ("Snow front", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Strength, _Escalation;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 p : TEXCOORD1;
                half alpha : TEXCOORD2;
                half mist : TEXCOORD3;
            };
            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * .1031);
                q += dot(q,q.yzx + 33.33);
                return frac((q.x+q.y)*q.z);
            }
            float Noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f *= f*(3-2*f);
                return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),
                            lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
            }
            float SnowFront(float z)
            {
                // 805 first, then 803 and the other entrances, then the hall in front of the car.
                float lip = lerp(-13.2, 1.48, smoothstep(0,1,_Escalation));
                return saturate((lip-z)*.65) * saturate(_Escalation*12);
            }
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float id = round(v.uv.x), vertex = round(v.uv.y);
                o.uv = float2(fmod(vertex,2),floor(vertex*.5))*2-1;
                o.mist = id >= 800 ? 1 : 0;
                float roll = Hash(float2(id,11)), swing = Hash(float2(id,193));
                float phase = Hash(float2(id,51)), t = _Time.y;
                float3 p;
                float2 plane;
                if (o.mist > .5)
                {
                    // Five offset eddies per station. Each has a soft three-dimensional envelope;
                    // the billboards face the eye even when looking across the parapet.
                    p.z = -11.75 + (floor((id-800)/5) + phase)*.63 + .18*sin(t*.72+id);
                    p.x = lerp(-.84,.65,roll) + .16*sin(t*.83+id);
                    p.y = lerp(.22,2.15,swing) + .14*cos(t*.61+id);
                    plane = o.uv * float2(.63+.57*phase, .44+.48*roll);
                    plane.x += .19*plane.y;
                    float eyeDepth = -TransformWorldToView(TransformObjectToWorld(p)).z;
                    o.alpha = .43 * SnowFront(p.z) * smoothstep(.32,1.12,eyeDepth);
                }
                else
                {
                    // Position and wind phase come solely from the common ID of all four corners.
                    bool outside = id < 430;
                    float band = outside ? 4.6 : 2.25;
                    float nearZ = outside ? -14.0 : -11.88, span = outside ? 13.0 : 13.34;
                    float zPhase = frac(phase + t*(.42+roll*.88+_Escalation*1.72)/span);
                    p.z = nearZ + span*zPhase;
                    float gust = SnowFront(p.z);
                    float yPhase = frac(swing - t*(.28 + .43*roll + .28*gust)/band);
                    p.y = (outside ? -.6 : .055) + band*yPhase;
                    if (outside)
                        p.x = -7.5 + 6.6*frac(roll + t*(.38+.37*swing)/6.6);
                    else
                        p.x = lerp(-.62,.62,roll) + .095*sin(t*1.28+roll*31+p.z*.4);
                    p.x += .067*sin(t*2.1+swing*17+p.y*2.2);
                    float size = .007 + .014*roll*roll;
                    plane = size*o.uv*float2(1,1.3);
                    plane.x += plane.y*(.25+.50*gust);
                    float wrapFade = saturate(min(yPhase,1-yPhase)*15)*saturate(min(zPhase,1-zPhase)*55);
                    float calm = outside ? .58 : .10*(1-smoothstep(-2.9,-1.45,p.z));
                    o.alpha = (calm + (.85-calm)*gust) * wrapFade;
                }
                float3 ws = TransformObjectToWorld(p) + UNITY_MATRIX_I_V._m00_m10_m20*plane.x +
                    UNITY_MATRIX_I_V._m01_m11_m21*plane.y;
                o.positionCS = TransformWorldToHClip(ws);
                o.p = TransformWorldToObject(ws);
                return o;
            }
            half4 Frag(Varyings v) : SV_Target
            {
                half alpha = v.alpha;
                if (v.mist > .5)
                {
                    float2 flow = float2(v.p.x + .36*v.p.z, v.p.y + .13*v.p.z);
                    float t = _Time.y;
                    float billow = .64*Noise(flow*float2(1.07,1.38) + float2(-t*.42,t*.14)) +
                                   .36*Noise(flow*float2(3.1,2.4) + float2(-t*.68,t*.22));
                    float radius = dot(v.uv,v.uv);
                    float feather = 1-smoothstep(.07+.18*billow,.80+.16*billow,radius);
                    // Snow rolls away against the opaque floor, wall and underside of the slab.
                    float hall = smoothstep(-1.6,-1.42,v.p.z);
                    float wall = lerp(.725,1.60,hall);
                    float openSide = lerp(-.725,-2.1,smoothstep(1.04,1.50,v.p.y));
                    float clearance = min(min(v.p.y,2.43-v.p.y),min(wall-v.p.x,v.p.x-lerp(openSide,-1.60,hall)));
                    alpha *= feather * smoothstep(0,.35,clearance) * (.38+.62*smoothstep(.18,.80,billow));
                }
                else alpha *= saturate(1-dot(v.uv,v.uv));
                return half4(half3(.80,.86,.90)*_Strength,alpha);
            }
            ENDHLSL
        }
    }
}
