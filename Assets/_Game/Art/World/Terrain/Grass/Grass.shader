// Island grass blades (D-141), drawn by GrassField from the meshes of NatureAssets.BladePatch.
// The approach follows published open-world grass techniques: many thin geometric blades in clumps; colour from a
// dark root that matches the ground to a lighter tip, varied per blade and in large world-space patches; normals bent
// toward up so the grass is lit like the terrain under it; light through backlit blades; travelling wind gusts;
// blades widen with distance (fewer, wider blades keep the field full) and sink into the ground before the detail
// distance so nothing pops.
// Mesh data: uv0 = (side -1..1 across the blade, t 0 root..1 tip, random 0..1, blade height m);
//            uv1 = (blade side direction x, z, half width m at this vertex, column of the blade photographs + the blade's number 0..1).
// Every blade carries a photographed one (T_Blades, D-155); far off some blades drop out and the rest grow wider.
Shader "Game/Grass"
{
    Properties
    {
        [NoScaleOffset] _BladeMap ("Blade photographs (linear, 0.5 = no change)", 2D) = "grey" {}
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
    CBUFFER_END

    TEXTURE2D(_BladeMap); SAMPLER(sampler_BladeMap);

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 uv0 : TEXCOORD0;
        float4 uv1 : TEXCOORD1;
        uint id : SV_InstanceID;
    };

    struct Patch { float4 placeYaw; float4 scaleLean; float4 tone; }; // GrassField.Patch
    StructuredBuffer<Patch> _Patches;
    uint _First;
    half4 _GrassSky, _GrassSide; // ambient light from above and from around

    float3 Turn(float3 p, float s, float c) { return float3(p.x * c + p.z * s, p.y, p.z * c - p.x * s); }

    float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

    float Noise(float2 p)
    {
        float2 i = floor(p), f = frac(p);
        float2 u = f * f * (3 - 2 * f);
        return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), u.x), u.y);
    }

    // Blade position in world space after widening, distance fade and wind.
    float3 BladeWorld(Attributes v, out float3 origin, out float3 normal, out float3 side, out float3 ground, out float calm)
    {
        Patch patch = _Patches[_First + v.id];
        origin = patch.placeYaw.xyz;
        float s, c;
        sincos(patch.placeYaw.w, s, c);
        float dist = distance(origin, GetCameraPositionWS());
        float fade = saturate((_FadeEnd - dist) / _FadeLength);
        // Far blades drop out one after the other and the rest grow wider, so the field stays closed (GrassField draws
        // meshes without the dropped ones, GrassField.k_From).
        float keep = saturate(pow(9 / max(dist, 1), 1.25));
        float widen = min(pow(keep, -0.72), 7) * smoothstep(0, 0.07, keep + 0.07 * step(0.999, keep) - frac(v.uv1.w) / 0.98);

        // A blade thinner than a pixel lands on it in one frame and misses it in the next: seen as glitter (D-157). Blades are
        // drawn at least about a pixel wide, and the thinner one really is, the calmer its colour (see Frag).
        float pixel = 2 * dist / (abs(UNITY_MATRIX_P._m11) * _ScreenParams.y);
        float wide = 0.0075 * widen * patch.scaleLean.x;
        calm = 1 - saturate(wide / (pixel * 2.2) - 0.25);
        float thicker = clamp(pixel * 0.9 / max(wide, 1e-5), 1, 2.2);
        widen *= thicker;

        float3 p = v.positionOS.xyz;
        p.xz += v.uv1.xy * v.uv0.x * v.uv1.z * (widen - 1); // widen about the blade's centre line
        p.y *= fade;                                         // sink into the ground near the end of the field
        p *= patch.scaleLean.x;
        float3 world = origin + Turn(p, s, c);
        normal = Turn(v.normalOS, s, c);
        side = Turn(float3(v.uv1.x, 0, v.uv1.y), s, c);
        ground = float3(patch.scaleLean.y, sqrt(saturate(1 - dot(patch.scaleLean.yz, patch.scaleLean.yz))), patch.scaleLean.z);

        float t = v.uv0.y;
        float h = v.uv0.w * patch.scaleLean.x;
        if (t < 0.001) return world; // roots stand still
        float2 dir = normalize(_WindDir.xz);
        float phase = dot(origin.xz, dir) * 0.08 - _Time.y * _WindSpeed;
        float gust = Noise(origin.xz * 0.025 + dir * _Time.y * 0.12) * 1.4;
        float sway = (sin(phase + v.uv0.z * 1.5) * 0.6 + 0.4) * gust + sin(_Time.y * 2.1 + v.uv0.z * 40) * 0.08 * (1 - calm);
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
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 blade : TEXCOORD2; // t, random, patch noise, dry noise
                half4 skin : TEXCOORD3;  // across the blade, photograph column, fog, distance
                half3 sideWS : TEXCOORD4;
                half4 groundWS : TEXCOORD5; // ground normal, how calm
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 origin, normal, side, ground;
                float calm;
                float3 world = BladeWorld(v, origin, normal, side, ground, calm);
                o.normalWS = normal;
                o.sideWS = side;
                o.groundWS = half4(ground, calm);
                o.positionWS = world;
                o.positionCS = TransformWorldToHClip(world);
                o.blade = float4(v.uv0.y, v.uv0.z, _Patches[_First + v.id].tone.xy);
                o.skin = float4(v.uv0.x, floor(v.uv1.w), ComputeFogFactor(o.positionCS.z), distance(origin, GetCameraPositionWS()));
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                // Far blades share a pixel with many others: each takes on the field's mean look, so nothing flickers as they move.
                half calm = i.groundWS.w;
                float t = lerp(i.blade.x, 0.66, calm * 0.85);
                float rnd = lerp(i.blade.y, 0.5, calm * 0.8);
                // Colour: root to tip, each blade a little different, large patches lighter or drier.
                half3 col = t < 0.4 ? lerp(_RootColor.rgb, _MidColor.rgb, t / 0.4) : lerp(_MidColor.rgb, _TipColor.rgb, (t - 0.4) / 0.6);
                half dry = saturate((i.blade.w - (1 - _DryAmount)) * 3) * smoothstep(0.3, 1, t) + step(0.93, rnd) * t * 0.7;
                col = lerp(col, _DryColor.rgb, saturate(dry));
                col *= lerp(0.74, 1.16, rnd) * lerp(0.88, 1.1, i.blade.z);
                half near = saturate(1 - i.skin.w / 40);
                half3 photo = SAMPLE_TEXTURE2D(_BladeMap, sampler_BladeMap, float2((floor(i.skin.y + 0.5) + 0.5 + i.skin.x * 0.44) / 8, t)).rgb * 2;
                half grey = dot(photo, half3(0.3, 0.6, 0.1));
                col *= lerp(half3(1, 1, 1), lerp(grey.xxx, photo, 0.6), lerp(0.5, 1, near));
                col *= 1 - 0.16 * near * smoothstep(0.35, 0, abs(i.skin.x)); // the fold down the middle

                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                float3 up = normalize(lerp(n, i.groundWS.xyz, lerp(0.72, 1, calm)));
                n = normalize(up + normalize(i.sideWS) * i.skin.x * 0.55 * near); // rounded across the blade
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = sun.shadowAttenuation;
                half wrap = saturate((dot(n, sun.direction) + 0.3) / 1.3);
                float3 viewDir = normalize(GetCameraPositionWS() - i.positionWS);
                half back = (pow(saturate(dot(viewDir, -sun.direction)), 3) * 0.6 + 0.1) * smoothstep(0.1, 0.8, t) * (1 - 0.55 * calm);
                half ao = lerp(0.42, 1, smoothstep(0, 0.7, t));
                half3 through = col * half3(1.25, 1.15, 0.45) * back; // sunlight shining through a blade turns warm
                half3 c = (col * wrap + through) * sun.color * shadow * ao + col * lerp(_GrassSide.rgb, _GrassSky.rgb, saturate(n.y * 0.6 + 0.4)) * lerp(0.62, 1.15, smoothstep(0, 0.6, t));
                half spec = pow(saturate(dot(n, normalize(sun.direction + viewDir))), 28) * 0.045 * t * shadow * near * (1 - calm);
                c += spec * sun.color;
                // Torches, lamps and fires.
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint lights = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(lights)
                    Light lamp = GetAdditionalLight(lightIndex, i.positionWS);
                    c += col * lamp.color * (lamp.distanceAttenuation * lamp.shadowAttenuation * ao * saturate(dot(n, lamp.direction) * 0.6 + 0.4));
                LIGHT_LOOP_END
                c *= min(1, 0.95 / max(max(c.r, c.g), 1e-3)); // never bright enough to bloom
                return half4(MixFog(c, i.skin.z), 1);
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

            float4 Vert(Attributes v) : SV_POSITION
            {
                float3 origin, normal, side, ground;
                float calm;
                return TransformWorldToHClip(BladeWorld(v, origin, normal, side, ground, calm));
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
