// Dudy Vector Tool — procedural neon-glow line shader
// VALIDATED: Built-in RP + URP (Unity 6 / URP 17, Unity 2020.3+).
// HDRP: the HDRP SubShader is a best-effort legacy-CG pass and is NOT a validated HDRP
// path (HDRP needs an HLSL/ShaderGraph shader). Use Built-in/URP, or author a ShaderGraph
// equivalent for HDRP — do not rely on the CG HDRP SubShader for shipping HDRP titles.
//
// Self-contained mobile glow: NO post-processing, NO HDR camera, NO bloom required.
// The halo is produced entirely inside the fragment stage from the LineRenderer's
// own quad, so it runs on the cheapest mobile GPUs.
//
//   • UV.x runs 0→1 along the whole line  (LineRenderer TextureMode.Stretch)  → dash pattern
//   • UV.y runs 0→1 across the line width  (always, regardless of texture mode) → glow profile
//
// Cross-line glow profile (the neon look):
//     d       = |UV.y − 0.5| · 2          // 0 at centreline → 1 at the two edges
//     profile = (1 − d) ^ GlowFalloff      // soft halo that fades to nothing at the edge
//     core    = (1 − d) ^ (GlowFalloff·6)  // tight white-hot centre
//     rgb     = (vertexColor·profile + core) · Intensity
//
// Output is PREMULTIPLIED ( rgb·coverage ) and blended ADDITIVELY (Blend One One)
// so overlapping/bright areas accumulate and read as light — exactly like a neon
// tube on a dark scene.  The edge fades smoothly into the background with no hard
// outline because coverage → 0 there.
//
// The line colour comes from the LineRenderer's per-vertex colour (the tool's
// Color / Gradient field), so glow hue is driven by the same control the user
// already sets — Intensity just decides how hot it burns.
//
// Three SubShaders in pipeline-preference order (URP → HDRP → Built-in), all using
// CGPROGRAM / UnityCG.cginc so the shader compiles everywhere with no package deps.

Shader "Dudy/VectorGlow"
{
    Properties
    {
        _Color        ("Tint",            Color) = (1,1,1,1)   // stays white; kept for parity
        _GlowIntensity("Glow Intensity",  Float) = 2.5
        _GlowFalloff  ("Edge Softness",   Float) = 2.0
        _CoreBoost    ("White-Hot Core",  Range(0,1)) = 0.5

        // 0 = flat ribbon (glow profile across UV.y).  1 = 3D tube (glow profile from
        // fresnel — the surface facing the camera glows, softening at the silhouette).
        _TubeMode     ("Tube Mode",       Float) = 0.0

        // Blend factors — driven from C# so the same material can be additive
        // (One,One — neon on dark scenes) or premultiplied-alpha (One,OneMinusSrcAlpha
        // — behaves on bright backgrounds).  Output is premultiplied either way.
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 1   // One
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1   // One

        // Depth test — LessEqual (4) respects scene depth (the ring); Always (8) renders
        // on top so the GROUND-GLOW floor decal is never buried by uneven terrain.
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4

        // Dash support — lets a glowing line ALSO be dashed (the reference look).
        _DashOn       ("Dash On",         Float) = 0.0
        _DashLength   ("Dash Length",     Float) = 0.5
        _DashGap      ("Gap Length",      Float) = 0.5
        _DashDensity  ("Density",         Float) = 1.0
        _DashScroll   ("Dash Scroll",     Float) = 0.0
        // Soft capsule caps for the dash ends (0 = hard rectangle, 0.5 = fully rounded).
        _DashSoftCap  ("Dash Soft Cap",   Range(0,0.5)) = 0.15

        // Ground-glow mode — floor light spill: a radial band whose UV.y encodes
        // 0 = centroid, 0.5 = ring radius (peak), 1 = outer fade edge.
        _GroundMode      ("Ground Mode",       Float) = 0.0
        _GroundIntensity ("Ground Intensity",  Float) = 2.0
        _GroundInnerSoft ("Ground Inner Soft", Float) = 2.0
        _GroundOuterSoft ("Ground Outer Soft", Float) = 1.5
        _GroundInnerFill ("Ground Inner Fill", Range(0,1)) = 0.08
        // Independent brightness for the OUTER half of the band (t > 0.5) — the part that bleeds past the
        // fill's edge.  Without it the outward glow is stuck at the interior's brightness, so it can never
        // read as a halo radiating outward.  1 = unchanged.
        _GroundOuterBoost ("Ground Outer Boost", Range(0,4)) = 1.0

        // Wide outer halo — a SECOND, gentler lobe added to the line's profile.
        // The main profile is pow(1-d, falloff), which reaches exactly 0 at the ribbon edge, so one curve
        // cannot be both a tight white core and a broad soft bleed (raising falloff sharpens the core but
        // starves the halo; lowering it fattens the core).  A gaussian tail supplies the bleed independently.
        // Strength 0 = OFF and the output is bit-identical to before.
        _HaloStrength ("Halo Strength", Range(0,2))    = 0.0
        _HaloWidth    ("Halo Width",    Range(0.05,1)) = 0.35
    }

    // Shared fragment logic for all three pipelines.
    CGINCLUDE
    #include "UnityCG.cginc"

    fixed4 _Color;
    float  _GlowIntensity;
    float  _GlowFalloff;
    float  _CoreBoost;
    float  _HaloStrength;
    float  _HaloWidth;
    float  _TubeMode;
    float  _DashOn;
    float  _DashLength;
    float  _DashGap;
    float  _DashDensity;
    float  _DashScroll;
    float  _DashSoftCap;
    float  _GroundMode;
    float  _GroundIntensity;
    float  _GroundInnerSoft;
    float  _GroundOuterSoft;
    float  _GroundInnerFill;
    float  _GroundOuterBoost;

    struct appdata_t
    {
        float4 vertex : POSITION;
        float3 normal : NORMAL;
        fixed4 color  : COLOR;
        float2 uv     : TEXCOORD0;
        UNITY_VERTEX_INPUT_INSTANCE_ID
    };

    struct v2f
    {
        float4 vertex      : SV_POSITION;
        fixed4 color       : COLOR;
        float2 uv          : TEXCOORD0;   // x = along line, y = across width
        float3 worldNormal : TEXCOORD1;   // tube mode: radial surface normal
        float3 worldPos    : TEXCOORD2;   // tube mode: for view direction
        UNITY_VERTEX_OUTPUT_STEREO
    };

    v2f vertGlow(appdata_t IN)
    {
        v2f OUT;
        UNITY_SETUP_INSTANCE_ID(IN);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
        OUT.vertex      = UnityObjectToClipPos(IN.vertex);
        OUT.color       = IN.color * _Color;
        OUT.uv          = IN.uv;
        OUT.worldNormal = UnityObjectToWorldNormal(IN.normal);
        OUT.worldPos    = mul(unity_ObjectToWorld, IN.vertex).xyz;
        return OUT;
    }

    fixed4 fragGlow(v2f IN) : SV_Target
    {
        fixed4 vcol = IN.color;   // mutable local copy (dash caps fade it)

        // ── Ground-glow floor spill ──────────────────────────────────────
        // The ground disc bakes a radial BAND coordinate into UV.y:
        //   t = 0 centroid · 0.5 ring radius (peak) · 1 outer fade edge.
        // A dual-sided triangular peak (tighter inward, longer bleed outward)
        // plus a constant interior wash = "ring colour cast onto the floor".
        // Returns early so the disc never runs the dash / tube / line paths.
        if (_GroundMode > 0.5)
        {
            float t    = IN.uv.y;
            float band = saturate(1.0 - abs(t - 0.5) * 2.0);   // 1 at the ring, 0 at both ends
            float soft = (t < 0.5) ? _GroundInnerSoft : _GroundOuterSoft;
            float g    = pow(band, max(0.01, soft));
            if (t < 0.5) g += _GroundInnerFill * (1.0 - t * 2.0); // lit stone under the feet
            else         g *= _GroundOuterBoost;                  // outward halo, independently scalable
            g *= _GroundIntensity;
            float ga = g * vcol.a;                              // can exceed 1 (Intensity>1)
            // Premultiplied rgb keeps the unclamped value (additive wants it); the BLEND
            // alpha is saturated so Alpha-Blended mode's (1-srcA) can't go negative and
            // darken the floor at the bright band.
            return fixed4(vcol.rgb * ga, saturate(ga));
        }

        // ── Dash gap clip + soft capsule caps ────────────────────────────
        if (_DashOn > 0.5)
        {
            float total      = max(0.0001, _DashLength + _DashGap);
            float dashFrac   = _DashLength / total;
            float posInCycle = frac(IN.uv.x * _DashDensity - _DashScroll); // _DashScroll animates flow
            clip(posInCycle < dashFrac ? 1.0 : -1.0);          // hard-clip the GAP
            // Longitudinal capsule cap: fade the lit dash in/out over its ends so each
            // dash reads as a rounded glowing pill instead of a hard rectangle.
            float p   = posInCycle / max(1e-5, dashFrac);      // 0..1 across the lit dash
            float cap = _DashSoftCap > 0.001
                ? saturate(min(p, 1.0 - p) / _DashSoftCap)
                : 1.0;
            vcol.a   *= cap;
            vcol.rgb *= cap;
        }

        // ── Neon profile ─────────────────────────────────────────────────
        // Flat ribbon: profile falls off across the line width (UV.y).
        // 3D tube:     profile is the fresnel term — the part of the tube facing
        //              the camera glows brightest and softens toward the silhouette,
        //              so the lit surface always faces you and never disappears.
        float profile, core;
        if (_TubeMode > 0.5)
        {
            float3 nrm  = normalize(IN.worldNormal);
            float3 vdir = normalize(UnityWorldSpaceViewDir(IN.worldPos));
            float  ndv  = saturate(dot(nrm, vdir));        // 1 facing camera → 0 at silhouette
            // Floor at 0.6 so the tube NEVER fades to nothing — a pure fresnel term
            // drops to 0 where the surface faces away from the camera, which at low/odd
            // angles produced dark bands that read as a "gap".  With the floor the tube
            // is always visible (≥60% lit) from every angle, brighter where it faces you.
            profile = lerp(0.6, 1.0, pow(ndv, max(0.01, _GlowFalloff)));
            core    = pow(ndv, max(0.01, _GlowFalloff) * 6.0) * _CoreBoost;
        }
        else
        {
            float d = abs(IN.uv.y - 0.5) * 2.0;            // 0 centre → 1 edge
            profile = pow(saturate(1.0 - d), max(0.01, _GlowFalloff));
            core    = pow(saturate(1.0 - d), max(0.01, _GlowFalloff) * 6.0) * _CoreBoost;
            // Second lobe: a gaussian that still carries energy out at the ribbon edge, so the colour
            // bleeds well past the core instead of stopping dead where the power curve hits zero.
            profile += exp(-(d * d) / max(1e-4, _HaloWidth * _HaloWidth)) * _HaloStrength;
        }

        float3 col = (vcol.rgb * profile + core) * _GlowIntensity;
        float  a   = profile * vcol.a;

        // Premultiplied output: works with additive (Blend One One) — the alpha
        // channel is ignored there but kept valid for alpha-blend fallbacks.
        return fixed4(col * a, a);
    }
    ENDCG

    // ── Universal Render Pipeline (URP 10.x+ … 17.x) ─────────────────────
    SubShader
    {
        Tags
        {
            "RenderPipeline"  = "UniversalPipeline"
            "Queue"           = "Transparent"
            "RenderType"      = "Transparent"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "VectorGlow_URP"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            // Render state lives in the Pass so the Blend-mode property reference
            // ([_SrcBlend]/[_DstBlend]) responds to material SetFloat.
            Blend [_SrcBlend] [_DstBlend]
            ZTest  [_ZTest]
            Offset -1, -1   // decal bias: sit just in front of the conformed surface (no z-fight / no sinking) while still hidden behind genuine terrain in front
            ZWrite Off
            Cull   Off

            CGPROGRAM
            #pragma vertex   vertGlow
            #pragma fragment fragGlow
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    // ── High Definition Render Pipeline (HDRP 10.x+) ─────────────────────
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "HDRenderPipeline"
            "Queue"          = "Transparent"
            "RenderType"     = "Transparent"
        }

        Pass
        {
            Name "VectorGlow_HDRP"
            Tags { "LightMode" = "ForwardOnly" }

            Blend [_SrcBlend] [_DstBlend]
            ZTest  [_ZTest]
            Offset -1, -1   // decal bias: sit just in front of the conformed surface (no z-fight / no sinking) while still hidden behind genuine terrain in front
            ZWrite Off
            Cull   Off

            CGPROGRAM
            #pragma vertex   vertGlow
            #pragma fragment fragGlow
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    // ── Built-in Render Pipeline (legacy CG) ─────────────────────────────
    SubShader
    {
        Tags
        {
            "Queue"           = "Transparent"
            "RenderType"      = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType"     = "Plane"
        }

        Pass
        {
            Blend [_SrcBlend] [_DstBlend]
            ZTest  [_ZTest]
            Offset   -1, -1   // decal bias (see SRPDefaultUnlit pass)
            ZWrite Off
            Cull     Off
            Lighting Off

            CGPROGRAM
            #pragma vertex   vertGlow
            #pragma fragment fragGlow
            #pragma multi_compile_instancing
            ENDCG
        }
    }

    Fallback "Unlit/Color"
}
