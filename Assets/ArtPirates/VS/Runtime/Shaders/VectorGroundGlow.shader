// Dudy Vector Tool — ground-glow floor-light decal
// VALIDATED: Built-in RP + URP (Unity 6 / URP 17, Unity 2020.3+).
// HDRP: the HDRP SubShader is a best-effort legacy-CG pass and is NOT a validated HDRP
// path (HDRP needs an HLSL/ShaderGraph shader). Use Built-in/URP, or author a ShaderGraph
// equivalent for HDRP — do not rely on the CG HDRP SubShader for shipping HDRP titles.
//
// A dedicated shader for the "floor light spill": a flat additive disc laid on the
// ground that casts the ring colour onto the floor.  Split out from Dudy/VectorGlow
// because property-referenced render state (ZTest [_ZTest]) was NOT honoured in some
// URP setups — here ALL render state is HARDCODED so the decal reliably renders
// ON TOP of the floor regardless of pipeline quirks:
//     ZTest Always   → never occluded by uneven terrain it sits in
//     Blend One One  → additive (neon light accumulation on dark floors)
//     ZWrite Off, Cull Off, Queue Transparent-1 (draws just under the ring)
//
// The mesh bakes a radial BAND coordinate into UV.y:
//     t = 0 centroid · 0.5 ring radius (peak) · 1 outer fade edge
// and the colour comes from the per-vertex colour (the ring's Color/Gradient).

Shader "Dudy/VectorGroundGlow"
{
    Properties
    {
        _Color           ("Tint",              Color) = (1,1,1,1)
        _GroundIntensity ("Ground Intensity",  Float) = 2.0
        _GroundInnerSoft ("Ground Inner Soft", Float) = 2.0
        _GroundOuterSoft ("Ground Outer Soft", Float) = 1.5
        _GroundInnerFill ("Ground Inner Fill", Range(0,1)) = 0.08
        _DepthFade       ("Depth Fade",        Float) = 0.0
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _Color;
    float  _GroundIntensity;
    float  _GroundInnerSoft;
    float  _GroundOuterSoft;
    float  _GroundInnerFill;
    float  _DepthFade;            // 0 = always visible; >0 = soft-occlude behind the scene over this eye-depth distance
    sampler2D _CameraDepthTexture;

    struct appdata_t
    {
        float4 vertex : POSITION;
        fixed4 color  : COLOR;
        float2 uv     : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct v2f
    {
        float4 vertex    : SV_POSITION;
        fixed4 color     : COLOR;
        float2 uv        : TEXCOORD0;   // y = radial band coord (0 centroid · 0.5 ring · 1 outer)
        float4 screenPos : TEXCOORD1;   // for the soft depth-fade
        UNITY_VERTEX_OUTPUT_STEREO
    };

    v2f vertGG(appdata_t IN)
    {
        v2f OUT;
        UNITY_SETUP_INSTANCE_ID(IN);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
        OUT.vertex    = UnityObjectToClipPos(IN.vertex);
        OUT.color     = IN.color * _Color;
        OUT.uv        = IN.uv;
        OUT.screenPos = ComputeScreenPos(OUT.vertex);
        return OUT;
    }

    fixed4 fragGG(v2f IN) : SV_Target
    {
        float t    = IN.uv.y;
        float band = saturate(1.0 - abs(t - 0.5) * 2.0);          // 1 at the ring, 0 at both ends
        float soft = (t < 0.5) ? _GroundInnerSoft : _GroundOuterSoft;
        float g    = pow(band, max(0.01, soft));
        if (t < 0.5) g += _GroundInnerFill * (1.0 - t * 2.0);     // lit stone under the feet
        g *= _GroundIntensity;
        float ga = g * IN.color.a;

        // Soft depth occlusion (Render On Top OFF): the wash sits ON the surface (no lift → no gap)
        // but FADES OUT where it's genuinely behind scene geometry (a hill in front), while ignoring
        // its own micro-bumps within _DepthFade — so no hard speckle either.  Needs the camera depth
        // texture (URP "Depth Texture" on).  _DepthFade = 0 → always visible (Render On Top).
        if (_DepthFade > 0.0)
        {
            float sceneEye = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(IN.screenPos)));
            float fragEye  = IN.screenPos.w;
            ga *= saturate((sceneEye - fragEye) / _DepthFade + 1.0);  // 1 in front/coincident → 0 when _DepthFade behind
        }

        return fixed4(IN.color.rgb * ga, saturate(ga));           // premultiplied additive
    }
    ENDCG

    // ── URP ──────────────────────────────────────────────────────────────
    // Authored in native URP HLSL (NOT the shared CGINCLUDE) because the legacy
    // CG depth sampling (sampler2D _CameraDepthTexture + SAMPLE_DEPTH_TEXTURE_PROJ)
    // does NOT bind URP's depth texture in an SRPDefaultUnlit pass — sceneEye read
    // "far" and the wash never occluded.  Here we use URP's SampleSceneDepth /
    // LinearEyeDepth(_ZBufferParams), which read the depth texture correctly.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "VectorGroundGlow_URP"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZTest  Always
            ZWrite Off
            Cull   Off
            HLSLPROGRAM
            #pragma vertex   vertGGURP
            #pragma fragment fragGGURP
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float  _GroundIntensity;
                float  _GroundInnerSoft;
                float  _GroundOuterSoft;
                float  _GroundInnerFill;
                float  _DepthFade;
            CBUFFER_END

            struct AttributesURP
            {
                float4 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct VaryingsURP
            {
                float4 positionCS : SV_POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
                float4 screenPos  : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            VaryingsURP vertGGURP(AttributesURP IN)
            {
                VaryingsURP OUT = (VaryingsURP)0;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                VertexPositionInputs vpi = GetVertexPositionInputs(IN.positionOS.xyz);
                OUT.positionCS = vpi.positionCS;
                OUT.color      = IN.color * _Color;
                OUT.uv         = IN.uv;
                OUT.screenPos  = vpi.positionNDC;   // ComputeScreenPos equivalent
                return OUT;
            }

            half4 fragGGURP(VaryingsURP IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float t    = IN.uv.y;
                float band = saturate(1.0 - abs(t - 0.5) * 2.0);
                float soft = (t < 0.5) ? _GroundInnerSoft : _GroundOuterSoft;
                float g    = pow(band, max(0.01, soft));
                if (t < 0.5) g += _GroundInnerFill * (1.0 - t * 2.0);
                g *= _GroundIntensity;
                float ga = g * IN.color.a;

                // Soft depth occlusion: wash sits ON the surface (no lift → no gap) but FADES
                // OUT where genuinely behind scene geometry, ignoring its own micro-bumps within
                // _DepthFade (no hard speckle).  _DepthFade = 0 → always visible (Render On Top).
                if (_DepthFade > 0.0)
                {
                    float2 screenUV = IN.screenPos.xy / max(IN.screenPos.w, 1e-5);
                    float  rawDepth = SampleSceneDepth(screenUV);
                    float  sceneEye = LinearEyeDepth(rawDepth, _ZBufferParams);
                    float  fragEye  = IN.screenPos.w;
                    ga *= saturate((sceneEye - fragEye) / _DepthFade + 1.0);
                }

                return half4(IN.color.rgb * ga, saturate(ga));   // premultiplied additive
            }
            ENDHLSL
        }
    }

    // ── HDRP ─────────────────────────────────────────────────────────────
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-1" "RenderType"="Transparent" }
        Pass
        {
            Name "VectorGroundGlow_HDRP"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One One
            ZTest  Always
            ZWrite Off
            Cull   Off
            CGPROGRAM
            #pragma vertex   vertGG
            #pragma fragment fragGG
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    // ── Built-in RP ──────────────────────────────────────────────────────
    SubShader
    {
        Tags { "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend One One
            ZTest    Always
            ZWrite   Off
            Cull     Off
            Lighting Off
            CGPROGRAM
            #pragma vertex   vertGG
            #pragma fragment fragGG
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    Fallback Off
}
