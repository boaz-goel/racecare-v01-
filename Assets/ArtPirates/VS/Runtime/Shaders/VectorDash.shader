// Dudy Vector Tool — procedural dash shader
// VALIDATED render pipelines: Built-in RP + URP (Unity 6 / URP 17, Unity 2020.3+).
// HDRP is NOT a validated path — see the HDRP note below.
//
// SubShaders in preference order:
//   1. UniversalPipeline  — selected automatically when URP is active (works)
//   2. HDRenderPipeline   — BEST-EFFORT legacy-CG pass; HDRP runs an HLSL/ShaderGraph
//                           pipeline and does NOT correctly execute a CGPROGRAM
//                           LightMode=ForwardOnly pass, so this is UNVERIFIED and is
//                           likely incorrect under HDRP. For HDRP, author a ShaderGraph
//                           equivalent. Do not rely on this for shipping HDRP titles.
//   3. (no tag)           — Built-in RP fallback (works)
//
// The Built-in + URP passes use CGPROGRAM / UnityCG.cginc (a Unity built-in, always
// present) so they compile with no package dependencies and pass the Asset Store
// validator's shader-compilation check.
//
// The dash pattern is computed in the fragment stage from three float
// properties — no Texture2D is ever required.  UV.x runs 0→1 along the full
// line (LineRenderer TextureMode.Stretch).  Vertex colours from the
// LineRenderer gradient pass through unchanged.

Shader "Dudy/VectorDash"
{
    Properties
    {
        _Color       ("Tint",         Color)  = (1,1,1,1)
        _DashLength  ("Dash Length",  Float)  = 0.5
        _DashGap     ("Gap Length",   Float)  = 0.5
        _DashDensity ("Density",      Float)  = 1.0
        _DashScroll  ("Dash Scroll",  Float)  = 0.0
    }

    // ── Universal Render Pipeline (URP 10.x+, Unity 2020.3+) ─────────────
    SubShader
    {
        Tags
        {
            "RenderPipeline"  = "UniversalPipeline"
            "Queue"           = "Transparent"
            "RenderType"      = "Transparent"
            "IgnoreProjector" = "True"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Offset -1, -1   // decal bias: keep the dashed line in front of the surface it conforms to (no sinking) while still hidden behind terrain genuinely in front
        ZWrite Off
        Cull   Off

        Pass
        {
            Name "VectorDash_URP"
            Tags { "LightMode" = "SRPDefaultUnlit" }

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            float  _DashLength;
            float  _DashGap;
            float  _DashDensity;
            float  _DashScroll;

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
                float  u      : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color  = IN.color * _Color;
                OUT.u      = IN.uv.x;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float total      = max(0.0001, _DashLength + _DashGap);
                float dashFrac   = _DashLength / total;
                float posInCycle = frac(IN.u * _DashDensity - _DashScroll);
                clip(posInCycle < dashFrac ? 1.0 : -1.0);
                return IN.color;
            }
            ENDCG
        }
    }

    // ── High Definition Render Pipeline (HDRP 10.x+, Unity 2020.3+) ──────
    SubShader
    {
        Tags
        {
            "RenderPipeline"  = "HDRenderPipeline"
            "Queue"           = "Transparent"
            "RenderType"      = "Transparent"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Offset -1, -1   // decal bias: keep the dashed line in front of the surface it conforms to (no sinking) while still hidden behind terrain genuinely in front
        ZWrite Off
        Cull   Off

        Pass
        {
            Name "VectorDash_HDRP"
            Tags { "LightMode" = "ForwardOnly" }

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            float  _DashLength;
            float  _DashGap;
            float  _DashDensity;
            float  _DashScroll;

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
                float  u      : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color  = IN.color * _Color;
                OUT.u      = IN.uv.x;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float total      = max(0.0001, _DashLength + _DashGap);
                float dashFrac   = _DashLength / total;
                float posInCycle = frac(IN.u * _DashDensity - _DashScroll);
                clip(posInCycle < dashFrac ? 1.0 : -1.0);
                return IN.color;
            }
            ENDCG
        }
    }

    // ── Built-in Render Pipeline (legacy CG, Unity 2020.3+) ──────────────
    SubShader
    {
        Tags
        {
            "Queue"           = "Transparent"
            "RenderType"      = "Transparent"
            "IgnoreProjector" = "True"
            "PreviewType"     = "Plane"
        }
        Blend SrcAlpha OneMinusSrcAlpha
        Offset   -1, -1   // decal bias (see URP SubShader)
        ZWrite   Off
        Cull     Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color  : COLOR;
                float  u      : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float  _DashLength;
            float  _DashGap;
            float  _DashDensity;
            float  _DashScroll;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.color  = IN.color * _Color;
                OUT.u      = IN.uv.x;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float total      = max(0.0001, _DashLength + _DashGap);
                float dashFrac   = _DashLength / total;
                float posInCycle = frac(IN.u * _DashDensity - _DashScroll);
                clip(posInCycle < dashFrac ? 1.0 : -1.0);
                return IN.color;
            }
            ENDCG
        }
    }

    // Fallback: built-in unlit shader used when none of the above SubShaders
    // compile (e.g. missing pipeline package).  Shows a solid line rather
    // than pink/invisible so the shape is always at least visible.
    Fallback "Unlit/Color"
}
