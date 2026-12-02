Shader "Custom/URP_TronTrailVFX"
{
    Properties
    {
        [HDR] _BaseColor ("Primary Neon Color", Color) = (0.0, 0.95, 1.0, 1.0)
        [HDR] _CoreColor ("Hot Core Color", Color) = (0.88, 0.99, 1.0, 1.0)
        _Mode ("Mode (0=Wall, 1=CoreCrest, 2=FloorGlow)", Float) = 0.0
        _EmissionStrength ("Emission Strength", Range(0.5, 12.0)) = 3.4
        _WallOpacity ("Wall Core Opacity", Range(0.05, 0.95)) = 0.44
        _PulseSpeed ("Kinetic Pulse Speed", Range(0.0, 20.0)) = 7.5
        _GridDensity ("World Grid Density", Range(0.2, 4.0)) = 0.95
        _Fade ("Lifetime Fade / Dissolve (1=Solid, 0=Gone)", Range(0.0, 1.0)) = 1.0
        _Boosted ("Trail Boost Power-Up", Range(0.0, 1.0)) = 0.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 10
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+15"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "TronTrailForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float3 normalOS    : TEXCOORD2;
                float3 localPos    : TEXCOORD3;
                float2 uv          : TEXCOORD4;
                float4 color       : COLOR;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _CoreColor;
                half _Mode;
                half _EmissionStrength;
                half _WallOpacity;
                half _PulseSpeed;
                half _GridDensity;
                half _Fade;
                half _Boosted;
                half _SrcBlend;
                half _DstBlend;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);
                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normInputs.normalWS;
                OUT.normalOS = IN.normalOS;
                OUT.localPos = IN.positionOS.xyz;
                OUT.uv = IN.uv;
                OUT.color = IN.color;
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                half fade = saturate(_Fade);
                if (fade <= 0.005h) discard;

                float t = _Time.y;
                float speedMult = lerp(1.0, 1.85, _Boosted);
                half3 neon = _BaseColor.rgb * IN.color.rgb;
                half3 hotCore = lerp(neon, _CoreColor.rgb, 0.78h);

                // Seamless world-space flow coordinate across adjacent segments
                float worldCoord = IN.positionWS.x + IN.positionWS.z;

                // =============================================================
                // MODE 2: FLOOR REFLECTION GLOW (Additive ground light pool)
                // =============================================================
                if (_Mode > 1.5h)
                {
                    // Quad UV: x = sideways across trail width, y = along trail length
                    float across = abs(IN.uv.x - 0.5) * 2.0;
                    float radialFalloff = pow(saturate(1.0 - across), 2.1);
                    float centerHot = pow(saturate(1.0 - across), 6.0);

                    // Subtle kinetic shimmer along length
                    float shimmer = 0.85 + 0.15 * sin(worldCoord * 2.8 - t * _PulseSpeed * speedMult);
                    float boostMul = lerp(1.0, 1.45, _Boosted);

                    half3 col = lerp(neon, hotCore, centerHot * 0.65h) * (_EmissionStrength * 0.55h * boostMul * shimmer);
                    half alpha = saturate(radialFalloff * 0.58h * fade * IN.color.a * _BaseColor.a);
                    return half4(col, alpha);
                }

                // =============================================================
                // MODE 1: RAZOR-SHARP CORE LASER CREST (Additive inner blade)
                // =============================================================
                if (_Mode > 0.5h)
                {
                    // Discard internal cube Z end-caps so adjacent segments form one seamless ribbon
                    if (abs(IN.normalOS.z) > 0.55 || IN.normalOS.y < -0.55) discard;

                    float h = saturate(IN.localPos.y + 0.5);
                    float upperBlade = smoothstep(0.72, 0.99, h);
                    float lowerBlade = smoothstep(0.20, 0.01, h) * 0.65;
                    float spine = saturate(upperBlade + lowerBlade + 0.08);

                    // Fast energy pulse streaking through the inner core
                    float surge = 0.78 + 0.22 * pow(0.5 + 0.5 * sin(worldCoord * 2.4 - t * _PulseSpeed * 1.4 * speedMult), 2.0);
                    float boostMul = lerp(1.0, 1.4, _Boosted);

                    // Pixel digital flicker during final fade
                    float cell = Hash21(float2(floor(worldCoord * 6.0), floor(h * 5.0)));
                    float dissolveMask = smoothstep(1.0 - fade - 0.12, 1.0 - fade + 0.04, cell);
                    float finalMask = lerp(dissolveMask, 1.0, smoothstep(0.85, 1.0, fade));

                    half3 col = lerp(neon, hotCore, upperBlade * 0.55h) * (_EmissionStrength * 0.52h * surge * boostMul);
                    half alpha = saturate(spine * 0.55h * fade * finalMask * IN.color.a * _BaseColor.a);
                    return half4(col, alpha);
                }

                // =============================================================
                // MODE 0: TRON HARD-LIGHT RIBBON WALL (Translucent glass + HDR rails)
                // =============================================================
                // Discard internal Z end-caps & bottom cap for 100% seamless continuous ribbon
                if (abs(IN.normalOS.z) > 0.55 || IN.normalOS.y < -0.55) discard;

                float h = saturate(IN.localPos.y + 0.5);
                float isTopCap = step(0.55, IN.normalOS.y);

                // Digital Tron pixel dissolve in final lifetime tail
                float2 pixelCell = float2(floor(worldCoord * 5.5), floor(h * 6.0));
                float cellNoise = Hash21(pixelCell) * 0.72 + (1.0 - h) * 0.28;
                float dissolveEdge = 0.0;
                if (fade < 0.995h)
                {
                    float threshold = 1.0 - fade;
                    if (cellNoise < threshold) discard;
                    dissolveEdge = 1.0 - smoothstep(threshold, threshold + 0.14, cellNoise);
                }

                // View Fresnel for glass hard-light edge shimmer
                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));
                float fresnel = pow(1.0 - saturate(abs(dot(N, V))), 2.4);

                // Crisp Blazing Top & Bottom Tron Rails
                float topRail = smoothstep(0.88, 0.99, h);
                float bottomRail = smoothstep(0.12, 0.01, h);
                float midTrackTop = exp(-pow((h - 0.74) * 32.0, 2.0)) * 0.35;
                float midTrackBot = exp(-pow((h - 0.25) * 32.0, 2.0)) * 0.30;

                // Seamless world-space vertical cyber grid ribs
                float gridPos = abs(frac(worldCoord * _GridDensity) - 0.5) * 2.0;
                float verticalRib = smoothstep(0.88, 0.99, gridPos);

                // Horizontal cyber scanlines + flowing kinetic data wave
                float scanline = 0.86 + 0.14 * sin(h * 56.0 - t * 5.0 * speedMult);
                float dataWave = pow(0.5 + 0.5 * sin(worldCoord * 1.85 - t * _PulseSpeed * speedMult + h * 1.5), 4.0);
                float fastStreak = pow(0.5 + 0.5 * sin(worldCoord * 4.5 - t * _PulseSpeed * 1.9 * speedMult), 8.0)
                                 * exp(-pow((h - 0.52) * 5.5, 2.0));

                // Combine side wall energy layers (keep neon deeply saturated; only top edge hits hot white)
                float railMask = saturate(topRail + bottomRail * 0.85);
                float circuitMask = saturate(verticalRib * 0.38 + midTrackTop + midTrackBot + dataWave * 0.30 + fastStreak * 0.75);
                float boostMul = lerp(1.0, 1.38, _Boosted);

                half3 glassBody = neon * (0.48h * scanline + fresnel * 0.45h);
                half3 circuitGlow = lerp(neon, hotCore, 0.22h) * (circuitMask * _EmissionStrength * 0.38h * boostMul);
                half3 railGlow = lerp(neon, hotCore, topRail * 0.52h + 0.15h) * (railMask * _EmissionStrength * 0.78h * boostMul);
                half3 dissolveSpark = lerp(neon, hotCore, 0.70h) * (dissolveEdge * _EmissionStrength * 1.25h);

                half3 sideColor = glassBody + circuitGlow + railGlow + dissolveSpark;
                half sideAlpha = saturate(_WallOpacity + railMask * 0.50h + circuitMask * 0.20h + fresnel * 0.18h + dissolveEdge * 0.45h);

                // Top cap: razor-sharp saturated neon laser crest with white-hot core
                half3 topColor = lerp(neon, hotCore, 0.48h) * (_EmissionStrength * (0.85h + dataWave * 0.25h) * boostMul) + dissolveSpark;
                half topAlpha = saturate(0.88h + dissolveEdge * 0.12h);

                half3 finalColor = lerp(sideColor, topColor, isTopCap);
                half finalAlpha = lerp(sideAlpha, topAlpha, isTopCap) * saturate(fade * 1.35h) * IN.color.a * _BaseColor.a;

                return half4(finalColor, finalAlpha);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
