Shader "Custom/URP_TronShieldVFX"
{
    Properties
    {
        [HDR] _BaseColor ("Primary Shield Color", Color) = (1.0, 0.86, 0.12, 1.0)
        [HDR] _SecondaryColor ("Secondary Accent Color", Color) = (0.0, 0.95, 1.0, 1.0)
        _EmissionStrength ("HDR Glow Intensity", Range(0.5, 12.0)) = 3.2
        _CoreOpacity ("Center Fill Opacity", Range(0.0, 0.5)) = 0.08
        _BackfaceOpacity ("Backface Lattice Opacity", Range(0.0, 0.5)) = 0.24

        [Header(Fresnel Energy Barrier)]
        _FresnelPower ("Fresnel Sharpness", Range(0.5, 8.0)) = 2.8
        _FresnelIntensity ("Fresnel Rim Strength", Range(0.0, 5.0)) = 2.2

        [Header(Hexagonal Lattice)]
        _HexScale ("Hex Grid Density", Range(3.0, 30.0)) = 10.5
        _HexLineWidth ("Hex Border Thickness", Range(0.02, 0.25)) = 0.075
        _HexIntensity ("Hex Grid Brightness", Range(0.0, 3.0)) = 1.35

        [Header(Protective Scan and Pulse)]
        _ScanSpeed ("Scan Wave Speed", Range(-10.0, 10.0)) = 2.2
        _ScanIntensity ("Scan Wave Strength", Range(0.0, 3.0)) = 1.15

        [Header(Runtime States)]
        _DeployProgress ("Deploy Unfold (0-1)", Range(0.0, 1.0)) = 1.0
        _HitFlash ("Impact Block Flash (0-1)", Range(0.0, 1.0)) = 0.0
        _WarningPulse ("Low-Timer Warning (0-1)", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _SecondaryColor;
            half  _EmissionStrength;
            half  _CoreOpacity;
            half  _BackfaceOpacity;
            half  _FresnelPower;
            half  _FresnelIntensity;
            float _HexScale;
            float _HexLineWidth;
            half  _HexIntensity;
            float _ScanSpeed;
            half  _ScanIntensity;
            float _DeployProgress;
            half  _HitFlash;
            half  _WarningPulse;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 positionOS : TEXCOORD1;
            float3 normalWS   : TEXCOORD2;
            float2 uv         : TEXCOORD3;
        };

        float Hash21(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        // Returns: x = edge distance (0 at hex border), y = cell random id
        float2 HexGrid(float2 p)
        {
            const float2 s = float2(1.0, 1.7320508);
            float4 hC = floor(float4(p, p - float2(0.5, 1.0)) / s.xyxy) + 0.5;
            float4 h = float4(p - hC.xy * s, p - (hC.zw + 0.5) * s);
            float2 rel = dot(h.xy, h.xy) < dot(h.zw, h.zw) ? h.xy : h.zw;
            float2 id = dot(h.xy, h.xy) < dot(h.zw, h.zw) ? hC.xy : hC.zw + 0.5;

            float2 a = abs(rel);
            float hexDist = max(dot(a, s * 0.5), a.x); // 0 at center, 0.5 at border
            float edge = 0.5 - hexDist;
            return float2(edge, Hash21(id));
        }

        Varyings VertShield(Attributes input)
        {
            Varyings output;
            float3 posOS = input.positionOS.xyz;

            // Subtle high-frequency kinetic ripple during block impact flash
            if (_HitFlash > 0.001h)
            {
                float ripple = sin(posOS.z * 28.0 - _Time.y * 45.0) * 0.025 * _HitFlash;
                posOS += input.normalOS * ripple;
            }

            VertexPositionInputs vertexInput = GetVertexPositionInputs(posOS);
            VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

            output.positionCS = vertexInput.positionCS;
            output.positionWS = vertexInput.positionWS;
            output.positionOS = posOS;
            output.normalWS = normalInput.normalWS;
            output.uv = input.uv;
            return output;
        }

        half4 EvalShield(Varyings input, bool isBackface)
        {
            // Clip smoothly below ground level of dome (-0.42 in unit sphere space)
            float floorMask = smoothstep(-0.32, -0.14, input.positionOS.y);
            if (floorMask <= 0.001) discard;

            // Activation unfold wipe from bottom (-0.35) to top (+0.52)
            float deployEdge = lerp(-0.38, 0.56, _DeployProgress);
            float deployMask = 1.0 - smoothstep(deployEdge - 0.06, deployEdge + 0.02, input.positionOS.y);
            float deployLeadingGlow = exp(-pow((input.positionOS.y - deployEdge) * 18.0, 2.0)) * step(0.01, _DeployProgress) * step(_DeployProgress, 0.99);

            float3 normalWS = normalize(input.normalWS);
            if (isBackface) normalWS = -normalWS;
            float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

            // 1. Fresnel Force-Field Silhouette
            half ndotv = saturate(dot(normalWS, viewDirWS));
            half fresnel = pow(1.0h - ndotv, _FresnelPower) * _FresnelIntensity;

            // 2. Seamless Spherical / Cylindrical Hexagonal Lattice
            float3 nOS = normalize(input.positionOS + float3(0.0, 0.0001, 0.0));
            float az = atan2(nOS.z, nOS.x) / (2.0 * 3.14159265) + 0.5;
            float elev = asin(clamp(nOS.y, -1.0, 1.0)) / 3.14159265 + 0.5;
            float2 hexUV = float2(az * _HexScale * 2.2, elev * _HexScale * 1.15);
            float2 hex = HexGrid(hexUV);

            half hexBorder = (1.0h - (half)smoothstep(0.0, _HexLineWidth, hex.x)) * _HexIntensity;
            // Subtle breathing hex cells shimmer
            half cellPulse = (half)(sin(_Time.y * 3.5 + hex.y * 25.0) * 0.5 + 0.5) * 0.25h;

            // 3. Sweeping kinetic protective scan wave (front-to-back along Z)
            float scanPhase = frac(input.positionOS.z * 0.8 - _Time.y * _ScanSpeed);
            half scanWave = (half)exp(-pow(scanPhase - 0.5, 2.0) * 42.0) * _ScanIntensity;

            // 4. Glowing ground-contact seam around the bottom edge of the shield
            half baseContactRing = (half)exp(-pow((input.positionOS.y + 0.20) * 14.0, 2.0)) * 1.15h;

            // 5. Low-timer warning strobe
            half warnFlicker = 1.0h;
            if (_WarningPulse > 0.01h)
            {
                half strobe = (half)(sin(_Time.y * 28.0) * 0.5 + 0.5);
                warnFlicker = lerp(1.0h, 0.35h + strobe * 0.95h, _WarningPulse);
            }

            // Combine colors: primary gold/yellow shield + secondary cyan hex shimmer + white-hot block flash
            half accentMix = saturate(hexBorder * 0.35h + scanWave * 0.45h);
            half3 shieldTint = lerp(_BaseColor.rgb, _SecondaryColor.rgb, accentMix * 0.45h);

            // Warning shifts slightly hotter orange-red
            if (_WarningPulse > 0.01h)
            {
                shieldTint = lerp(shieldTint, half3(1.0h, 0.22h, 0.05h), _WarningPulse * 0.55h);
            }

            half latticeMask = hexBorder * (0.35h + fresnel * 0.55h + scanWave * 0.5h + _HitFlash * 0.9h);
            half energy = _CoreOpacity + cellPulse * 0.35h + fresnel + latticeMask + scanWave * 0.45h + baseContactRing + (half)deployLeadingGlow * 1.8h + _HitFlash * 1.2h;

            half3 hotWhite = half3(1.0h, 1.0h, 1.0h) * (pow(fresnel, 2.0h) * 0.35h + _HitFlash * 1.1h + (half)deployLeadingGlow * 0.85h);
            half3 col = (shieldTint * energy + hotWhite) * _EmissionStrength * warnFlicker;
            half alpha = saturate((energy * 0.62h) * (half)floorMask * (half)deployMask * _BaseColor.a * warnFlicker);

            if (isBackface)
            {
                col *= _BackfaceOpacity;
                alpha *= _BackfaceOpacity;
            }

            return half4(col, alpha);
        }
        ENDHLSL

        // Pass 1: Inner backface hex lattice for volumetric depth
        Pass
        {
            Name "ShieldBack"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex VertShield
            #pragma fragment FragBack

            half4 FragBack(Varyings input) : SV_Target
            {
                return EvalShield(input, true);
            }
            ENDHLSL
        }

        // Pass 2: Outer frontface energy shield barrier
        Pass
        {
            Name "ShieldFront"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend SrcAlpha One

            HLSLPROGRAM
            #pragma vertex VertShield
            #pragma fragment FragFront

            half4 FragFront(Varyings input) : SV_Target
            {
                return EvalShield(input, false);
            }
            ENDHLSL
        }
    }
}
