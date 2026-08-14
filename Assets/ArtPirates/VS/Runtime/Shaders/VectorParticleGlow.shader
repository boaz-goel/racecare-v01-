// Dudy Vector Tool — additive glow material for baked-mesh particles
// VALIDATED: Built-in RP + URP (Unity 6 / URP 17, Unity 2020.3+).
// HDRP: the HDRP SubShader is a best-effort legacy-CG pass and is NOT a validated HDRP
// path (HDRP needs an HLSL/ShaderGraph shader). Use Built-in/URP, or author a ShaderGraph
// equivalent for HDRP — do not rely on the CG HDRP SubShader for shipping HDRP titles.
//
// A tiny self-contained ADDITIVE unlit shader for the Particle output's baked mesh.
// Why a custom shader instead of "Particles/Standard Unlit": that one is a BUILT-IN
// pipeline shader and renders INVISIBLE in URP/HDRP.  This shader carries SubShaders
// for all three pipelines (like the tool's other shaders), so the "Additive Glow"
// toggle is guaranteed pipeline-correct with no manual shader picking.
//
//   colour = particleColor.rgb * _Color * _GlowIntensity   (premultiplied by alpha)
//   blend  = One One                                        (additive light accumulation)
//
// The hue comes from the Particle System's Start Color (the baked mesh's own vertex
// colours are white, so the particle colour drives it).  Reads as neon on dark scenes.

Shader "Dudy/VectorParticleGlow"
{
    Properties
    {
        _Color         ("Tint",           Color) = (1,1,1,1)
        _GlowIntensity ("Glow Intensity", Float) = 2.0
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _Color;
    float  _GlowIntensity;

    struct appdata_t
    {
        float4 vertex : POSITION;
        fixed4 color  : COLOR;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct v2f
    {
        float4 vertex : SV_POSITION;
        fixed4 color  : COLOR;
        UNITY_VERTEX_OUTPUT_STEREO
    };

    v2f vertPG(appdata_t IN)
    {
        v2f OUT;
        UNITY_SETUP_INSTANCE_ID(IN);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
        OUT.vertex = UnityObjectToClipPos(IN.vertex);
        OUT.color  = IN.color * _Color;
        return OUT;
    }

    fixed4 fragPG(v2f IN) : SV_Target
    {
        float  a = IN.color.a;
        float3 c = IN.color.rgb * _GlowIntensity;
        return fixed4(c * a, a);          // premultiplied → additive (Blend One One)
    }
    ENDCG

    // ── URP ──────────────────────────────────────────────────────────────
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "VectorParticleGlow_URP"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZWrite Off
            Cull   Off
            CGPROGRAM
            #pragma vertex   vertPG
            #pragma fragment fragPG
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    // ── HDRP ─────────────────────────────────────────────────────────────
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Name "VectorParticleGlow_HDRP"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One One
            ZWrite Off
            Cull   Off
            CGPROGRAM
            #pragma vertex   vertPG
            #pragma fragment fragPG
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    // ── Built-in RP ──────────────────────────────────────────────────────
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Pass
        {
            Blend One One
            ZWrite   Off
            Cull     Off
            Lighting Off
            CGPROGRAM
            #pragma vertex   vertPG
            #pragma fragment fragPG
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    Fallback Off
}
