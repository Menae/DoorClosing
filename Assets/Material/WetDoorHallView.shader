Shader "GraduationProject/Wet Door Hall View"
{
    Properties
    {
        [NoScaleOffset] _HallFaces ("1階ホールの6方向", 2D) = "black" {}
        [NoScaleOffset] _HallMail ("夜ごとの集合郵便受け", 2D) = "black" {}
        [HideInInspector] _MailForward ("Mailbox view forward", Vector) = (0,0,0,0)
        [HideInInspector] _MailRight ("Mailbox view right", Vector) = (0,0,0,0)
        [HideInInspector] _MailUp ("Mailbox view up", Vector) = (0,0,0,0)
        [HideInInspector] _MailCount ("Mailbox tiers", Float) = 0
        [HideInInspector] _CaptureEye ("Capture eye", Vector) = (0,1.6,0,0)
        [HideInInspector] _RoomMin ("Hall interior minimum", Vector) = (-3,0,-6.7,0)
        [HideInInspector] _RoomMax ("Hall interior maximum", Vector) = (4,2.6,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_HallFaces); SAMPLER(sampler_HallFaces);
            TEXTURE2D(_HallMail); SAMPLER(sampler_HallMail);
            CBUFFER_START(UnityPerMaterial)
                float4x4 _WorldToDoor;
                float4 _RoomMin, _RoomMax, _CaptureEye, _HallFaces_TexelSize;
                float4 _MailForward, _MailRight, _MailUp;
                float _MailNight, _MailCount;
            CBUFFER_END

            struct Attributes { float3 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 doorPos : TEXCOORD0; };
            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(world);
                o.doorPos = mul(_WorldToDoor, float4(world,1)).xyz;
                return o;
            }

            // Same camera axes and face order as the six linear HDR captures.
            float3 HallColor(float3 d)
            {
                float3 a = abs(d);
                float face;
                float2 uv;
                if (a.x >= max(a.y,a.z))
                {
                    face = d.x > 0 ? 0 : 1;
                    uv = float2(d.x > 0 ? -d.z : d.z, d.y) / a.x;
                }
                else if (a.y >= a.z)
                {
                    face = d.y > 0 ? 2 : 3;
                    uv = float2(d.x, d.y > 0 ? -d.z : d.z) / a.y;
                }
                else
                {
                    face = d.z > 0 ? 4 : 5;
                    uv = float2(d.z > 0 ? d.x : -d.x, d.y) / a.z;
                }
                float edge = .5 * _HallFaces_TexelSize.y;
                uv = clamp(uv * .5 + .5, edge, 1-edge);
                uv.x = (face + uv.x) / 6;
                float3 hall = SAMPLE_TEXTURE2D_LOD(_HallFaces, sampler_HallFaces, uv, 0).rgb;
                float forward = dot(d, _MailForward.xyz);
                float2 mail = float2(dot(d, _MailRight.xyz), dot(d, _MailUp.xyz)) / max(forward,.0001);
                float border = 1 - max(abs(mail.x),abs(mail.y));
                if (forward > 0 && border > 0 && _MailCount > 0)
                {
                    float2 tile = mail * .5 + .5;
                    tile.y = (tile.y + clamp(_MailNight, 0, _MailCount-1)) / _MailCount;
                    hall = lerp(hall, SAMPLE_TEXTURE2D_LOD(_HallMail, sampler_HallMail, tile, 0).rgb, saturate(border * 32));
                }
                return hall;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 eye = mul(_WorldToDoor,float4(GetCameraPositionWS(),1)).xyz;
                float3 ray = normalize(i.doorPos-eye);
                clip(-ray.z-.0001);
                float3 gate = eye + ray * (max(eye.z,0) / max(-ray.z,.0001));
                clip(.44-abs(gate.x));
                clip(min(gate.y,2.04-gate.y));

                // Intersect the actual floor, ceiling and wall planes in doorway space.
                float3 farPlane = lerp(_RoomMin.xyz,_RoomMax.xyz,step(0,ray));
                float3 distances = abs(farPlane-gate) / max(abs(ray),.00001);
                float3 hit = gate + ray*min(distances.x,min(distances.y,distances.z));
                return half4(HallColor(hit-_CaptureEye.xyz),1);
            }
            ENDHLSL
        }
    }
}
