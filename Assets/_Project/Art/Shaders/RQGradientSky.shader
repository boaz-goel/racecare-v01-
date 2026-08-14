// RQGradientSky — the sky the worlds were always supposed to have (URP, mobile).
//
// WHY (Boaz 2026-08-07: "the sky is grey and characterless and I don't see any effect"):
// the sky fix earlier that day was in the BLENDER look-sheet renderer. It never touched
// Unity, which draws its own skybox — so the game kept whatever Unity's Procedural sky
// gave it, and Procedural at atmosphereThickness 0.75 is a washed grey-blue with no
// controllable horizon. Nothing in the build could ever have changed.
//
// This is three flat colours and two positions. That is deliberate: TERRAIN §3.1 says
// depth in a stylized frame comes from VALUE, and a sky with a real zenith-to-horizon
// ramp is the single largest value gradient available in any outdoor frame. Procedural
// physics buys nothing here and costs instructions.
//
// Cheap by construction: no texture, no cubemap, no loops. One normalize and two lerps.
Shader "RaceQuest/GradientSky"
{
    Properties
    {
        _ZenithColor  ("Zenith", Color)  = (0.055, 0.42, 0.78, 1)
        _HorizonColor ("Horizon", Color) = (0.70, 0.88, 0.95, 1)
        _GroundColor  ("Below Horizon", Color) = (0.30, 0.34, 0.32, 1)

        // Where the horizon band sits and how tight it is. Height is in sin(elevation),
        // so 0 is dead level. Keeping the band NARROW is what reads as a real horizon
        // rather than a soft wash — the Blender sky failed for exactly the opposite
        // reason, its ramp completed above the top of the frame.
        _HorizonHeight ("Horizon Height", Range(-0.5, 0.5)) = 0.0
        _HorizonWidth  ("Horizon Softness", Range(0.01, 1.0)) = 0.22
        _ZenithFalloff ("Zenith Falloff", Range(0.2, 4.0)) = 1.1

        _SunColor     ("Sun Glow", Color) = (1, 0.96, 0.86, 1)
        _SunSize      ("Sun Glow Size", Range(0.0, 1.0)) = 0.0
        _Exposure     ("Exposure", Range(0.0, 4.0)) = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background"
               "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half  _HorizonHeight;
                half  _HorizonWidth;
                half  _ZenithFalloff;
                half4 _SunColor;
                half  _SunSize;
                half  _Exposure;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dirWS      : TEXCOORD0;
            };

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                OUT.positionCS = TransformObjectToHClip(IN.positionOS.xyz);
                // Skybox geometry is centred on the camera, so object space IS the
                // view direction — no matrix juggling and no per-pixel camera position.
                OUT.dirWS = IN.positionOS.xyz;
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dirWS);
                float h = d.y - _HorizonHeight;

                // above the horizon: horizon -> zenith, with a falloff that decides how
                // much of the frame the deep colour actually owns
                float up = saturate(h / max(1e-3, _HorizonWidth));
                up = pow(up, _ZenithFalloff);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, up);

                // below the horizon: fade to the ground tone over the same softness, so
                // terrain that stops short of the horizon still meets a matching value
                float down = saturate(-h / max(1e-3, _HorizonWidth));
                sky = lerp(sky, _GroundColor.rgb, down);

                // optional soft sun glow around the main light. Off by default (_SunSize 0)
                // because both of Boaz's references have a clean, empty sky.
                if (_SunSize > 0.001)
                {
                    float3 sunDir = normalize(-_MainLightPosition.xyz);
                    float sd = saturate(dot(d, sunDir));
                    float glow = pow(sd, lerp(512.0, 8.0, _SunSize));
                    sky += _SunColor.rgb * glow * _SunSize;
                }

                return half4(sky * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
