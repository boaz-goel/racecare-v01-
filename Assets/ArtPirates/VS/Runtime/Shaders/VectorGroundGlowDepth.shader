// Dudy Vector Tool — ground-glow floor-light decal (DEPTH-RESPECTING variant)
// VALIDATED: Built-in RP + URP (Unity 6 / URP 17, Unity 2020.3+).
// HDRP: the HDRP SubShader is a best-effort legacy-CG pass and is NOT a validated HDRP
// path (HDRP needs an HLSL/ShaderGraph shader). Use Built-in/URP, or author a ShaderGraph
// equivalent for HDRP — do not rely on the CG HDRP SubShader for shipping HDRP titles.
//
// Identical to Dudy/VectorGroundGlow EXCEPT the render state uses ZTest LEqual instead of
// ZTest Always, so the floor wash is OCCLUDED BY SCENE GEOMETRY (a character standing in
// the ring blocks it).  Used when "Render On Top" is OFF (best on a flat floor with
// objects).  Property-referenced render state is unreliable in this project, so the ZTest
// is hardcoded in a separate shader rather than toggled via a material property.
//     ZTest LEqual  → respects depth; characters/objects occlude the wash
//     Blend One One  → additive (neon light accumulation on dark floors)
//     ZWrite Off, Cull Off, Queue Transparent-1 (draws just under the ring)

Shader "Dudy/VectorGroundGlowDepth"
{
    Properties
    {
        _Color           ("Tint",              Color) = (1,1,1,1)
        _GroundIntensity ("Ground Intensity",  Float) = 2.0
        _GroundInnerSoft ("Ground Inner Soft", Float) = 2.0
        _GroundOuterSoft ("Ground Outer Soft", Float) = 1.5
        _GroundInnerFill ("Ground Inner Fill", Range(0,1)) = 0.08
    }

    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _Color;
    float  _GroundIntensity;
    float  _GroundInnerSoft;
    float  _GroundOuterSoft;
    float  _GroundInnerFill;

    struct appdata_t
    {
        float4 vertex : POSITION;
        fixed4 color  : COLOR;
        float2 uv     : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct v2f
    {
        float4 vertex : SV_POSITION;
        fixed4 color  : COLOR;
        float2 uv     : TEXCOORD0;   // y = radial band coord (0 centroid · 0.5 ring · 1 outer)
        UNITY_VERTEX_OUTPUT_STEREO
    };

    v2f vertGG(appdata_t IN)
    {
        v2f OUT;
        UNITY_SETUP_INSTANCE_ID(IN);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
        OUT.vertex = UnityObjectToClipPos(IN.vertex);
        OUT.color  = IN.color * _Color;
        OUT.uv     = IN.uv;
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
        return fixed4(IN.color.rgb * ga, saturate(ga));           // premultiplied additive
    }
    ENDCG

    // ── URP ──────────────────────────────────────────────────────────────
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-1" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "VectorGroundGlowDepth_URP"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend One One
            ZTest  LEqual
            Offset -1, -1   // decal bias: sit just in front of the surface it's on (no z-fight) while still being occluded by terrain genuinely in front
            ZWrite Off
            Cull   Off
            CGPROGRAM
            #pragma vertex   vertGG
            #pragma fragment fragGG
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    // ── HDRP ─────────────────────────────────────────────────────────────
    SubShader
    {
        Tags { "RenderPipeline"="HDRenderPipeline" "Queue"="Transparent-1" "RenderType"="Transparent" }
        Pass
        {
            Name "VectorGroundGlowDepth_HDRP"
            Tags { "LightMode" = "ForwardOnly" }
            Blend One One
            ZTest  LEqual
            Offset -1, -1   // decal bias: sit just in front of the surface it's on (no z-fight) while still being occluded by terrain genuinely in front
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
            ZTest    LEqual
            Offset   -1, -1   // decal bias (see SRPDefaultUnlit pass)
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
