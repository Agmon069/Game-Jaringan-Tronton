Shader "Custom/URP_TronEMPBombVFX"
{
    Properties
    {
        [HDR] _BaseColor ("Primary Neon Color", Color) = (0.95, 0.18, 0.90, 1.0)
        [HDR] _SecondaryColor ("Secondary Neon Color", Color) = (0.0, 0.95, 1.0, 1.0)
        _EmissionStrength ("Emission Strength", Range(0.5, 15.0)) = 4.2
        _Progress ("Normalized Blast Progress (0-1)", Range(0.0, 1.0)) = 0.0
        _GridDensity ("EMP Circuit Grid Density", Float) = 18.0
        _Mode ("Mode (0=Dome, 1=GroundShockwave, 2=PlasmaSpire, 3=IonParticle)", Float) = 0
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

        Blend SrcAlpha One
        ZWrite Off
        Cull Off

        Pass
        {
            Name "TronEMPBombVFXForward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color      : COLOR;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SecondaryColor;
                half  _EmissionStrength;
                float _Progress;
                float _GridDensity;
                half  _Mode;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS);

                output.positionCS = vertexInput.positionCS;
                output.positionWS = vertexInput.positionWS;
                output.normalWS = normalInput.normalWS;
                output.positionOS = input.positionOS.xyz;
                output.color = input.color;
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 primary = _BaseColor * input.color;
                half3 secondary = _SecondaryColor.rgb * input.color.rgb;
                half3 finalRgb = half3(0, 0, 0);
                half finalAlpha = 0.0h;

                if (_Mode < 0.5h)
                {
                    // Mode 0: Expanding 3D EMP Digital Force-Field Dome
                    // Clip below ground hemisphere center slightly so it arches cleanly over the floor
                    float yHeight = input.positionOS.y;
                    float hemiMask = smoothstep(-0.08, 0.04, yHeight);

                    float3 normalWS = normalize(input.normalWS);
                    float3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    float ndotv = abs(dot(normalWS, viewDirWS));
                    float fresnel = pow(saturate(1.0 - ndotv), 2.4);

                    // Spherical cyber grid (latitude + longitude circuit lines)
                    float3 nOS = normalize(input.positionOS + float3(0.0, 0.0001, 0.0));
                    float az = atan2(nOS.z, nOS.x) / (2.0 * 3.14159265) + 0.5;
                    float elev = asin(clamp(nOS.y, -1.0, 1.0)) / 3.14159265 + 0.5;

                    float2 gridUV = float2(az * _GridDensity * 2.0, elev * _GridDensity);
                    float2 gDist = abs(frac(gridUV - 0.5) - 0.5);
                    float gridLine = 1.0 - smoothstep(0.0, 0.055, min(gDist.x, gDist.y));

                    // High-frequency horizontal EMP scan pulse racing up the dome
                    float scanBand = pow(sin(elev * 40.0 - _Time.y * 22.0) * 0.5 + 0.5, 4.0);
                    float rimBase = exp(-abs(yHeight) * 18.0); // glowing contact ring at floor edge

                    float energy = saturate(fresnel * 1.15 + gridLine * (0.35 + fresnel * 0.85) + scanBand * 0.25 + rimBase * 0.95);
                    half3 domeTint = lerp(primary.rgb, secondary, (half)(gridLine * 0.45 + scanBand * 0.35));
                    half3 whiteCore = half3(1.0h, 1.0h, 1.0h) * (half)(pow(fresnel, 3.0) * 0.65 + rimBase * 0.55);

                    finalRgb = (domeTint * (half)energy + whiteCore) * _EmissionStrength;
                    finalAlpha = (half)(energy * hemiMask) * primary.a;
                }
                else if (_Mode < 1.5h)
                {
                    // Mode 1: Multi-Ring Cyber Ground Shockwave Disc
                    float2 c = input.uv * 2.0 - 1.0;
                    float r = length(c);
                    float angle = atan2(c.y, c.x);

                    // Leading razor-sharp EMP shockwave edge
                    float outerRing = smoothstep(0.84, 0.94, r) * (1.0 - smoothstep(0.955, 1.0, r));
                    // Rotating segmented digital telemetry ring
                    float midBand = smoothstep(0.66, 0.72, r) * (1.0 - smoothstep(0.74, 0.80, r));
                    float segments = step(0.10, sin(angle * 32.0 + _Time.y * 9.0));
                    float techRing = midBand * segments * 0.95;
                    // Trailing secondary plasma echo ring
                    float innerRing = smoothstep(0.42, 0.48, r) * (1.0 - smoothstep(0.50, 0.56, r)) * 0.65;
                    // Polar radial circuit lines sweeping inside the shockwave
                    float radialSpokes = step(0.92, abs(sin(angle * 16.0 - _Time.y * 4.0))) * smoothstep(0.35, 0.92, r) * (1.0 - smoothstep(0.92, 0.98, r)) * 0.5;
                    // Soft trailing plasma wake behind the leading front
                    float wake = smoothstep(0.45, 0.94, r) * (1.0 - smoothstep(0.94, 1.0, r)) * 0.28;

                    float mask = saturate(outerRing * 1.2 + techRing + innerRing + radialSpokes + wake);
                    half3 ringColor = lerp(primary.rgb, secondary, (half)saturate(techRing + radialSpokes * 0.8));
                    half3 hotLeading = half3(1.0h, 1.0h, 1.0h) * (half)(pow(outerRing, 2.0) * 0.95);

                    finalRgb = (ringColor * (half)mask + hotLeading) * _EmissionStrength;
                    finalAlpha = (half)mask * primary.a;
                }
                else if (_Mode < 2.5h)
                {
                    // Mode 2: Vertical EMP Detonation Plasma Spire
                    float horiz = pow(saturate(1.0 - abs(input.uv.x * 2.0 - 1.0)), 2.4);
                    float vertFade = saturate(1.0 - input.uv.y);
                    float scan = 0.65 + 0.35 * sin(input.uv.y * 75.0 - _Time.y * 34.0);
                    float ringPulse = exp(-pow(frac(input.uv.y * 2.0 - _Time.y * 3.5) - 0.5, 2.0) * 45.0) * 0.65;
                    float beamMask = horiz * vertFade * (scan + ringPulse);

                    half3 spireTint = lerp(primary.rgb, secondary, (half)saturate(input.uv.y * 0.8 + ringPulse * 0.5));
                    half3 whiteCore = half3(1.0h, 1.0h, 1.0h) * (half)(pow(horiz, 5.0) * vertFade * 0.85);

                    finalRgb = (spireTint * (half)beamMask + whiteCore) * _EmissionStrength;
                    finalAlpha = (half)saturate(beamMask) * primary.a;
                }
                else
                {
                    // Mode 3: Ion Spark / Electric Arc Trail Particle
                    float2 c = input.uv * 2.0 - 1.0;
                    float r = length(c);
                    float glow = pow(saturate(1.0 - r), 1.7);
                    float core = pow(saturate(1.0 - r), 5.5);

                    half3 sparkTint = lerp(primary.rgb, secondary, (half)(1.0 - glow) * 0.5h);
                    finalRgb = (sparkTint * (half)glow + half3(1.0h, 1.0h, 1.0h) * (half)core * 0.95h) * _EmissionStrength;
                    finalAlpha = (half)glow * primary.a;
                }

                return half4(finalRgb, finalAlpha);
            }
            ENDHLSL
        }
    }
}
