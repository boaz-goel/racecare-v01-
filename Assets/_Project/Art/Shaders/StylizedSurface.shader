// StylizedSurface — the one surface shader for generated worlds (URP, mobile).
//
// WHY NOT A NORMAL-MAPPED PBR MATERIAL (Boaz asked for one, 2026-08-06):
// the generator builds terrain, road and props procedurally with NO UVs at all, so
// there is nothing to map a normal or detail texture onto — and ART_DIRECTION §1
// forbids photo texture in the style lock regardless. Everything below is therefore
// derived from geometry and vertex data: world height, world normal, vertex colour.
// Zero textures, zero UVs, one material, and it works on every mesh the generator
// emits today without touching the export.
//
// What it buys, in the order Boaz asked for it:
//   · a controlled specular highlight so asphalt stops reading as grey plastic (§3.1)
//   · a vertical gradient — darker low, lighter high — that grounds every object and
//     gives terrain internal depth for free (§3.2)
//   · a cavity/contact darkening driven by normal-vs-up, which fakes the AO at the
//     base of trees and rocks that SSAO gives on device and the editor preview lacks
//   · a cool rim so silhouettes separate from the sky at distance
//
// Uses Blinn-Phong (SimpleLit) rather than full PBR: cheaper on a tile GPU and a better
// match for flat stylized colour, which has no microsurface story to tell anyway.
Shader "RaceQuest/StylizedSurface"
{
    Properties
    {
        _BaseColor        ("Base Color", Color) = (1,1,1,1)
        [Toggle(_VERTEXCOLOR_ON)] _UseVertexColor ("Use Vertex Color", Float) = 0

        [Header(Specular)]
        _SpecColor        ("Specular Color", Color) = (0.35,0.38,0.45,1)
        _Smoothness       ("Smoothness", Range(0,1)) = 0.25
        // How much runtime distance fog applies. 1 = normal scenery. Backdrop layers
        // (the horizon silhouette rings) set this near 0: they carry aerial perspective
        // BAKED into their albedo, and full fog at 2+ km erased them entirely — the
        // "there are no depth layers" report of 2026-08-10.
        _FogStrength      ("Fog Strength", Range(0,1)) = 1

        [Header(Vertical Gradient)]
        _GradLow          ("Gradient Low Color", Color) = (0.55,0.58,0.55,1)
        _GradStartY       ("Gradient Start (world Y)", Float) = -8
        _GradEndY         ("Gradient End (world Y)", Float) = 12
        _GradStrength     ("Gradient Strength", Range(0,1)) = 0.35

        [Header(Contact and Rim)]
        _CavityStrength   ("Cavity / Contact Darkening", Range(0,1)) = 0.30
        _RimColor         ("Rim Color", Color) = (0.62,0.83,0.95,1)
        _RimPower         ("Rim Power", Range(0.5,8)) = 3.5
        _RimStrength      ("Rim Strength", Range(0,1)) = 0.18
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #pragma shader_feature_local _VERTEXCOLOR_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _SpecColor;
                float  _Smoothness;
                float4 _GradLow;
                float  _GradStartY;
                float  _GradEndY;
                float  _GradStrength;
                float  _CavityStrength;
                float4 _RimColor;
                float  _RimPower;
                float  _RimStrength;
                float  _FogStrength;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 color      : COLOR;
                float  fogCoord   : TEXCOORD2;
            };

            Varyings vert (Attributes IN)
            {
                Varyings OUT;
                VertexPositionInputs pos = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs nrm  = GetVertexNormalInputs(IN.normalOS);
                OUT.positionCS = pos.positionCS;
                OUT.positionWS = pos.positionWS;
                OUT.normalWS   = nrm.normalWS;
                OUT.color      = IN.color;
                OUT.fogCoord   = ComputeFogFactor(pos.positionCS.z);
                return OUT;
            }

            half4 frag (Varyings IN) : SV_Target
            {
                half3 albedo = _BaseColor.rgb;
                #ifdef _VERTEXCOLOR_ON
                    // The generator can bake its per-face material colour into vertex colour,
                    // which collapses a 12-material Flora mesh to ONE material and one draw
                    // call. Measured 2026-08-06: the world uses 46 of the 150 draw-call
                    // budget, so this is headroom banked for the car, bots and VFX.
                    albedo *= IN.color.rgb;
                #endif

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                // ── vertical gradient: darker low, lighter high ────────────────────
                // TERRAIN §3.1 — depth in a stylized frame is built from VALUE, not from
                // distance. One lerp does more for perceived depth than any texture.
                float h = saturate((IN.positionWS.y - _GradStartY) / max(0.001, _GradEndY - _GradStartY));
                albedo = lerp(albedo * _GradLow.rgb, albedo, lerp(1.0 - _GradStrength, 1.0, h));

                // ── cavity / contact darkening ────────────────────────────────────
                // Faces turned away from up sit in their own shadow. This is what stops a
                // tree from looking pasted onto the grass when SSAO is off (editor, or a
                // low-end device where the feature is stripped).
                float upness = saturate(N.y * 0.5 + 0.5);
                albedo *= lerp(1.0 - _CavityStrength, 1.0, upness);

                // ── lighting ──────────────────────────────────────────────────────
                float4 shadowCoord = TransformWorldToShadowCoord(IN.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half3 lit = LightingLambert(mainLight.color * mainLight.shadowAttenuation,
                                            mainLight.direction, N) * albedo;
                half3 spec = LightingSpecular(mainLight.color * mainLight.shadowAttenuation,
                                              mainLight.direction, N, V,
                                              _SpecColor, _Smoothness * 128.0);

                half3 ambient = SampleSH(N) * albedo;

                // ── rim: separates silhouettes from the sky ───────────────────────
                float rim = pow(1.0 - saturate(dot(N, V)), _RimPower) * _RimStrength;

                half3 col = lit + spec + ambient + _RimColor.rgb * rim;
                col = lerp(col, MixFog(col, IN.fogCoord), _FogStrength);
                return half4(col, 1.0);
            }
            ENDHLSL
        }

        // Shadow casting — without this every object using the shader stops casting, and
        // the shadows are half the depth the whole exercise is chasing.
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }

    Fallback "Universal Render Pipeline/Simple Lit"
}
