// Island sea and rivers (D-140). URP forward, transparent.
// Vertex: a swell of four travelling waves (world space, phase from _Time) moves the surface up and down.
// Fragment: two ripple normal maps scrolling in different directions, colour and opacity from the depth colour map,
// Fresnel sky reflection (reflection probe or skybox), sun glint, animated foam in the shallows, scene fog.
// Seen from below (underwater) the surface is a bright, wavy, mostly opaque ceiling with total internal reflection.
Shader "Game/Water"
{
    Properties
    {
        _BaseMap ("Colour (rgb) and opacity (a) by depth", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Ripples ("Ripple normals", 2D) = "bump" {}
        _RippleTiling ("Ripple repeats across the UV range", Float) = 500
        _RippleStrength ("Ripple strength", Range(0, 2)) = 0.6
        _FlowA ("Ripple flow A (xy, UV per second)", Vector) = (0.012, 0.007, 0, 0)
        _FlowB ("Ripple flow B (xy, UV per second)", Vector) = (-0.008, 0.011, 0, 0)
        _SwellHeight ("Swell height (m)", Float) = 0.35
        _SwellLength ("Swell wavelength (m)", Float) = 38
        _SwellSpeed ("Swell speed (m/s)", Float) = 4.5
        _Foam ("Shore foam", Range(0, 1)) = 1
        _UnderColor ("Underside colour", Color) = (0.12, 0.42, 0.46, 1)
        _MapSize ("Map size (xy); when set the colour map UV comes from world xz", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardWater"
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

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Ripples); SAMPLER(sampler_Ripples);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                float _RippleTiling;
                half _RippleStrength;
                float4 _FlowA;
                float4 _FlowB;
                float _SwellHeight;
                float _SwellLength;
                float _SwellSpeed;
                half _Foam;
                half4 _UnderColor;
                float4 _MapSize;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 swellNormal : TEXCOORD2;
                half fog : TEXCOORD3;
            };

            // Four sine waves in different directions; returns height and its x/z slope.
            float3 Swell(float2 p, float t)
            {
                const float2 dirs[4] = { float2(0.8, 0.6), float2(-0.45, 0.89), float2(0.95, -0.31), float2(-0.7, -0.71) };
                const float scales[4] = { 1.0, 0.62, 0.41, 0.27 };
                float3 r = 0;
                [unroll] for (int i = 0; i < 4; i++)
                {
                    float k = 6.2831853 / (_SwellLength * scales[i]);
                    float a = _SwellHeight * scales[i];
                    float phase = k * (dot(dirs[i], p) - _SwellSpeed * sqrt(scales[i]) * t);
                    r.x += a * sin(phase);
                    r.yz += a * k * cos(phase) * dirs[i];
                }
                return r;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                if (_MapSize.x > 0) v.uv = ws.xz / _MapSize.xy;
                // Waves die out in the last metres of shallow water so the shoreline stays put.
                half depthFade = saturate(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, v.uv, 0).a * 1.6 - 0.45);
                float3 s = Swell(ws.xz, _Time.y) * depthFade;
                ws.y += s.x;
                o.positionWS = ws;
                o.swellNormal = normalize(float3(-s.y, 1, -s.z));
                o.positionCS = TransformWorldToHClip(ws);
                o.uv = v.uv;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half4 depthColour = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv) * _BaseColor;
                if (_MapSize.x > 0) clip(depthColour.a - 0.02); // no sea under the land: it would cut through metro stations
                float2 rippleUV = i.uv * _RippleTiling;
                half3 na = UnpackNormal(SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, rippleUV + _FlowA.xy * _Time.y));
                half3 nb = UnpackNormal(SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, rippleUV * 1.7 + _FlowB.xy * _Time.y));
                half3 ripple = normalize(half3((na.xy + nb.xy) * _RippleStrength, 1));
                float3 n = normalize(float3(i.swellNormal.x + ripple.x, i.swellNormal.y, i.swellNormal.z + ripple.y));
                float3 view = normalize(GetWorldSpaceViewDir(i.positionWS));

                if (!front)
                {
                    // Looking up from under the water: bright where the sky shows through, dark where it reflects.
                    float3 down = -n;
                    half facing = saturate(dot(view, down));
                    half window = smoothstep(0.55, 0.9, facing);
                    half3 sky = GlossyEnvironmentReflection(refract(-view, down, 1.33), 0.05, 1) * 0.9;
                    half3 c = lerp(_UnderColor.rgb * 0.6, sky + _UnderColor.rgb * 0.3, window);
                    c = MixFog(c, i.fog);
                    return half4(c, lerp(0.95, 0.75, window));
                }

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half fresnel = 0.02 + 0.98 * pow(1 - saturate(dot(n, view)), 5);
                half3 reflection = GlossyEnvironmentReflection(reflect(-view, n), 0.03, 1);
                float3 h = normalize(sun.direction + view);
                half glint = pow(saturate(dot(n, h)), 600) * 6 * sun.shadowAttenuation;
                half3 body = depthColour.rgb * (sun.color * (0.35 + 0.45 * saturate(dot(n, sun.direction))) + SampleSH(n) * 0.6);
                half3 c = lerp(body, reflection, fresnel) + sun.color * glint;

                // Foam: broken, drifting bands where the water is very shallow (low opacity in the colour map).
                half shallow = 1 - saturate((depthColour.a - 0.3) / 0.12);
                half wash = SAMPLE_TEXTURE2D(_Ripples, sampler_Ripples, rippleUV * 0.35 - _FlowA.xy * _Time.y * 2).r;
                half band = saturate(sin(shallow * 18 - _Time.y * 1.6) * 0.5 + 0.5);
                half foam = saturate(shallow * (0.4 + band) * smoothstep(0.35, 0.7, wash + shallow * 0.3)) * _Foam;
                c = lerp(c, half3(0.92, 0.96, 0.96) * (sun.color * 0.8 + 0.25), foam);

                half alpha = saturate(max(depthColour.a, fresnel * 0.9) + foam);
                c = MixFog(c, i.fog);
                return half4(c, alpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
