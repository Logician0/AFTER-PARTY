// Trees, rocks, logs and roofs of the snow mountain (D-154): a photographed surface with snow lying on whatever faces
// up. The snow edge is broken by noise and by the surface's own relief, so it collects in cracks and on ledges the way
// it falls in nature. With _Foliage the surface is cut out, two sided and lets light through.
Shader "Game/SnowCovered"
{
    Properties
    {
        _BaseMap ("Colour", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _Grey ("Take colour out", Range(0, 1)) = 0
        _SnowColor ("Snow", Color) = (0.86, 0.9, 0.96, 1)
        _SnowAmount ("Snow amount", Range(0, 1)) = 0.6
        _SnowSoft ("Snow edge", Range(0.02, 0.6)) = 0.2
        _SnowScale ("Snow patches per metre", Float) = 1.2
        _Sparkle ("Glitter", Range(0, 1)) = 0.35
        [Toggle(_FOLIAGE)] _Foliage ("Foliage (cut out)", Float) = 0
        _Cutoff ("Cut out", Range(0, 1)) = 0.4
        _WindStrength ("Wind sway (m at 10 m)", Float) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _SnowColor;
        half _Grey;
        half _SnowAmount;
        half _SnowSoft;
        float _SnowScale;
        half _Sparkle;
        half _Foliage;
        half _Cutoff;
        float _WindStrength;
        float _Cull;
    CBUFFER_END
    TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
    TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

    struct Attributes
    {
        float4 positionOS : POSITION;
        float3 normalOS : NORMAL;
        float4 tangentOS : TANGENT;
        float2 uv : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct Varyings
    {
        float4 positionCS : SV_POSITION;
        float2 uv : TEXCOORD0;
        float3 positionWS : TEXCOORD1;
        float3 normalWS : TEXCOORD2;
        float4 tangentWS : TEXCOORD3;
        float fog : TEXCOORD4;
    };

    float Hash3(float3 p) { p = frac(p * 0.3183099 + 0.1); p *= 17; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }

    float Noise3(float3 x)
    {
        float3 i = floor(x), f = frac(x);
        f = f * f * (3 - 2 * f);
        return lerp(lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y),
                    lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + 1), f.x), f.y), f.z);
    }

    float3 Place(Attributes v)
    {
        float3 world = TransformObjectToWorld(v.positionOS.xyz);
        float3 origin = TransformObjectToWorld(float3(0, 0, 0));
        float high = max(0, world.y - origin.y) * 0.1;
        float t = _Time.y;
        world.x += _WindStrength * high * high * (sin(t * 0.9 + origin.x * 0.21 + origin.z * 0.13) + 0.35 * sin(t * 2.3 + world.y + origin.z));
        world.z += _WindStrength * high * high * 0.6 * sin(t * 0.7 + origin.z * 0.17);
        return world;
    }

    Varyings Vert(Attributes v)
    {
        UNITY_SETUP_INSTANCE_ID(v);
        Varyings o;
        o.positionWS = Place(v);
        o.positionCS = TransformWorldToHClip(o.positionWS);
        o.normalWS = TransformObjectToWorldNormal(v.normalOS);
        o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz, false), v.tangentOS.w * GetOddNegativeScale());
        o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
        o.fog = ComputeFogFactor(o.positionCS.z);
        return o;
    }

    half4 Cut(float2 uv)
    {
        half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv);
        #if defined(_FOLIAGE)
        clip(c.a - _Cutoff);
        #endif
        return c;
    }

    float3 Normal(Varyings i)
    {
        float3 tn = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv));
        float3 n = normalize(i.normalWS);
        if (dot(i.tangentWS.xyz, i.tangentWS.xyz) < 0.01) return n; // a mesh without tangents
        float3 t = normalize(i.tangentWS.xyz);
        return normalize(tn.x * t + tn.y * i.tangentWS.w * cross(n, t) + tn.z * n);
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull [_Cull]

        Pass
        {
            Name "ForwardSnow"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local_fragment _FOLIAGE

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 tex = Cut(i.uv);
                half3 col = lerp(tex.rgb, dot(tex.rgb, half3(0.3, 0.55, 0.15)).xxx, _Grey) * _BaseColor.rgb;
                float3 flat = normalize(i.normalWS), n = Normal(i);
                #if defined(_FOLIAGE)
                n = normalize(lerp(n, flat, 0.4));
                #else
                if (!front) { n = -n; flat = -flat; }
                #endif

                // Snow lies where the surface faces up; noise and fine relief break its edge.
                float patches = Noise3(i.positionWS * _SnowScale) * 0.65 + Noise3(i.positionWS * _SnowScale * 4.1) * 0.35;
                float up = lerp(flat.y, n.y, 0.55);
                #if defined(_FOLIAGE)
                up = flat.y * (front ? 1 : 0.35) + (dot(tex.rgb, 0.333) - 0.12) * 0.8; // it sits on top of the boughs
                #endif
                float lies = up + (patches - 0.5) * 0.75 - (1 - _SnowAmount);
                half snow = smoothstep(-_SnowSoft * 0.5, _SnowSoft, lies);
                n = normalize(lerp(n, flat, snow * 0.65));
                col = lerp(col, _SnowColor.rgb * lerp(0.93, 1.04, patches), snow);

                float3 view = normalize(GetCameraPositionWS() - i.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = sun.shadowAttenuation * sun.distanceAttenuation;
                half d = dot(n, sun.direction);
                #if defined(_FOLIAGE)
                half wrap = saturate((d + 0.35) / 1.35) + pow(saturate(dot(view, -sun.direction)), 4) * 0.25 * (1 - snow);
                #else
                half wrap = saturate(lerp(d, (d + 0.2) / 1.2, snow)); // light spreads inside snow
                #endif
                half3 light = sun.color * wrap * shadow + SampleSH(n);
                half3 c = col * light;
                half3 h = normalize(sun.direction + view);
                half gloss = pow(saturate(dot(n, h)), lerp(24, 60, snow)) * lerp(0.05, 0.1, snow);
                float glint = step(0.985, Hash3(floor(i.positionWS * 90))) * pow(saturate(dot(n, h)), 6) * saturate(1 - distance(GetCameraPositionWS(), i.positionWS) / 14);
                c += sun.color * shadow * (gloss + glint * _Sparkle * snow);
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _FOLIAGE
            float3 _LightDirection;

            Varyings ShadowVert(Attributes v)
            {
                Varyings o = Vert(v);
                o.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(o.positionWS, o.normalWS, _LightDirection)));
                return o;
            }

            half4 ShadowFrag(Varyings i) : SV_Target { Cut(i.uv); return 0; }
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
            #pragma shader_feature_local_fragment _FOLIAGE
            half4 Frag(Varyings i) : SV_Target { Cut(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma shader_feature_local_fragment _FOLIAGE
            half4 Frag(Varyings i) : SV_Target { Cut(i.uv); return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
}
