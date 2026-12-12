// Falling water (D-152). URP forward, transparent, two sided.
// Sheet (_Pool 0): uv is metres across and metres fallen; the streak noise runs on the fall time sqrt(2y/g), so strands
// speed up and stretch on the way down like real water. Edges fray, the sheet whitens as it breaks up.
// Pool foam (_Pool 1): uv is metres from the point of impact; broken rings drift outward and thin out.
Shader "Game/Waterfall"
{
    Properties
    {
        _Deep ("Water colour", Color) = (0.36, 0.6, 0.62, 1)
        _White ("Foam colour", Color) = (0.95, 0.98, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _Seed ("Pattern offset", Float) = 0
        _Width ("Sheet width (m)", Float) = 9
        _Drop ("Drop (m)", Float) = 20
        _Pool ("Pool foam instead of a sheet", Float) = 0
        _Reach ("Pool foam radius (m)", Float) = 12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardFall"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Deep;
                half4 _White;
                half _Opacity;
                float _Seed;
                float _Width;
                float _Drop;
                float _Pool;
                float _Reach;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                if (_Pool < 0.5)
                {
                    float t = sqrt(max(v.uv.y, 0) * 0.204);
                    ws += n * (Noise(float2(v.uv.x * 0.9 + _Seed, (t - _Time.y) * 3.0)) - 0.5) * 0.5 * saturate(v.uv.y * 0.4); // the sheet billows
                }
                o.positionWS = ws;
                o.normalWS = n;
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half white, alpha;
                if (_Pool > 0.5)
                {
                    float r = length(i.uv) / _Reach, a = atan2(i.uv.y, i.uv.x);
                    float2 p = i.uv * 0.8;
                    float flow = Noise(p * 1.6 - normalize(i.uv + 1e-3) * _Time.y * 1.4 + _Seed);
                    float fine = Noise(p * 5.5 - normalize(i.uv + 1e-3) * _Time.y * 2.6 + _Seed * 2);
                    float ring = 0.5 + 0.5 * sin(r * 26 - _Time.y * 3.2 + flow * 5 + a);
                    half near = saturate(1.25 - r * 1.5);
                    alpha = saturate(near * near * 1.4 * (0.45 + flow) * (0.5 + fine) + ring * fine * 0.35 * saturate(1 - r)) * saturate((1 - r) * 4);
                    white = 1;
                }
                else
                {
                    float y = max(i.uv.y, 0), t = sqrt(y * 0.204), fall = y / _Drop;
                    float run = t - _Time.y;
                    float strands = Noise(float2(i.uv.x * 2.6 + _Seed, run * 2.2));
                    float threads = Noise(float2(i.uv.x * 9.0 + _Seed * 3, run * 3.6));
                    float spray = Noise(float2(i.uv.x * 22.0 + _Seed * 7, run * 9.0));
                    float body = strands * 0.5 + threads * 0.32 + spray * 0.18;
                    float edge = (_Width * 0.5 - abs(i.uv.x)) / 1.4; // frayed sides
                    edge = saturate(edge + (strands - 0.55) * 1.6);
                    float gaps = smoothstep(0.2 + fall * 0.2, 0.5 + fall * 0.14, body);
                    alpha = edge * lerp(1, gaps, saturate(0.25 + fall * 0.9)) * saturate(y * 3 + 0.55);
                    white = saturate(smoothstep(0.34, 0.66, body) * (0.45 + fall * 0.75) + fall * 0.35);
                }
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 n = normalize(i.normalWS);
                half wrap = 0.55 + 0.45 * abs(dot(n, sun.direction)); // light passes through thin water
                half3 light = sun.color * wrap * lerp(0.35, 1, sun.shadowAttenuation) * 0.62 + SampleSH(float3(0, 1, 0)) * 0.75;
                half3 c = lerp(_Deep.rgb, _White.rgb, white) * light;
                c = MixFog(c, i.fog);
                return half4(c, saturate(alpha) * _Opacity);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
