// Island grass blades (D-141), drawn by the terrain as GPU-instanced detail meshes (NatureAssets.BladePatch).
// The approach follows published open-world grass techniques: many thin geometric blades in clumps; colour from a
// dark root that matches the ground to a lighter tip, varied per blade and in large world-space patches; normals bent
// toward up so the grass is lit like the terrain under it; light through backlit blades; travelling wind gusts;
// blades widen with distance (fewer, wider blades keep the field full) and sink into the ground before the detail
// distance so nothing pops.
// Mesh data: uv0 = (side -1..1 across the blade, t 0 root..1 tip, random 0..1, blade height m);
//            uv1 = (blade side direction x, z, half width m at this vertex, unused).
Shader "Game/Grass"
{
    Properties
    {
        _RootColor ("Root colour", Color) = (0.2, 0.27, 0.09, 1)
        _MidColor ("Blade colour", Color) = (0.35, 0.48, 0.15, 1)
        _TipColor ("Tip colour", Color) = (0.55, 0.62, 0.27, 1)
        _DryColor ("Dry tip colour", Color) = (0.72, 0.64, 0.38, 1)
        _DryAmount ("Dry patches", Range(0, 1)) = 0.35
        _WindDir ("Wind direction (xz)", Vector) = (0.8, 0, 0.6, 0)
        _WindStrength ("Wind strength", Range(0, 1)) = 0.25
        _WindSpeed ("Wind speed", Float) = 1.6
        _FadeEnd ("Blades gone at (m)", Float) = 95
        _FadeLength ("Fade length (m)", Float) = 25
        _WidenStart ("Widen from (m)", Float) = 12
        _WidenMax ("Width at the far end (times)", Float) = 3
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

    CBUFFER_START(UnityPerMaterial)
        half4 _RootColor;
        half4 _MidColor;
        half4 _TipColor;
        half4 _DryColor;
        half _DryAmount;
        float4 _WindDir;
        half _WindStrength;
        float _WindSpeed;
        float _FadeEnd;
        float _FadeLength;
        float _WidenStart;
        float _WidenMax;
    CBUFFER_END

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 uv0 : TEXCOORD0;
        float4 uv1 : TEXCOORD1;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

    float Noise(float2 p)
    {
        float2 i = floor(p), f = frac(p);
        float2 u = f * f * (3 - 2 * f);
        return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
    }

    // Blade position in world space after widening, distance fade and wind.
    float3 BladeWorld(Attributes v, out float fade)
    {
        float3 origin = TransformObjectToWorld(float3(0, 0, 0));
        float dist = distance(origin, GetCameraPositionWS());
        fade = saturate((_FadeEnd - dist) / _FadeLength);
        float widen = lerp(1, _WidenMax, saturate((dist - _WidenStart) / max(_FadeEnd - _WidenStart, 1)));

        float3 p = v.positionOS.xyz;
        float2 side = v.uv1.xy;
        p.xz += side * v.uv0.x * v.uv1.z * (widen - 1); // widen about the blade's centre line
        p.y *= fade;                                     // sink into the ground near the detail distance
        float3 world = TransformObjectToWorld(p);

        float t = v.uv0.y;
        float h = v.uv0.w * length(float3(UNITY_MATRIX_M[0].y, UNITY_MATRIX_M[1].y, UNITY_MATRIX_M[2].y));
        float2 dir = normalize(_WindDir.xz);
        float phase = dot(origin.xz, dir) * 0.08 - _Time.y * _WindSpeed;
        float gust = Noise(origin.xz * 0.025 + dir * _Time.y * 0.12) * 1.4;
        float sway = (sin(phase + v.uv0.z * 1.5) * 0.6 + 0.4) * gust + sin(_Time.y * 3.1 + v.uv0.z * 40) * 0.12;
        float bend = sway * _WindStrength * t * t * h;
        world.xz += dir * bend;
        world.y -= abs(bend) * 0.35 * t; // a bent blade gets shorter
        return world;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off

        Pass
        {
            Name "ForwardGrass"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 blade : TEXCOORD2; // t, random, patch noise, dry noise
                float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float fade;
                float3 world = BladeWorld(v, fade);
                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float3 origin = TransformObjectToWorld(float3(0, 0, 0));
                o.blade = float4(v.uv0.y, v.uv0.z, Noise(origin.xz * 0.06), Noise(origin.xz * 0.013 + 17.3));
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float t = i.blade.x;
                float rnd = i.blade.y;
                // Colour: root to tip, each blade a little different, large patches lighter or drier.
                half3 col = t < 0.4 ? lerp(_RootColor.rgb, _MidColor.rgb, t / 0.4) : lerp(_MidColor.rgb, _TipColor.rgb, (t - 0.4) / 0.6);
                half dry = saturate((i.blade.w - (1 - _DryAmount)) * 3) * smoothstep(0.3, 1, t) + step(0.93, rnd) * t * 0.7;
                col = lerp(col, _DryColor.rgb, saturate(dry));
                col *= lerp(0.82, 1.12, rnd) * lerp(0.9, 1.08, i.blade.z);

                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                n = normalize(lerp(n, float3(0, 1, 0), 0.75));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = sun.shadowAttenuation;
                half wrap = saturate((dot(n, sun.direction) + 0.3) / 1.3);
                float3 viewDir = normalize(GetCameraPositionWS() - i.positionWS);
                half back = pow(saturate(dot(viewDir, -sun.direction)), 4) * 0.5 * t;
                half ao = lerp(0.42, 1, smoothstep(0, 0.7, t));
                half3 light = sun.color * (wrap + back) * shadow + SampleSH(n);
                half3 c = col * light * ao;
                half spec = pow(saturate(dot(n, normalize(sun.direction + viewDir))), 48) * 0.06 * t * shadow;
                c += spec * sun.color;
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            float4 Vert(Attributes v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float fade;
                return TransformWorldToHClip(BladeWorld(v, fade));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
