// World of Zoth - agent pixel-art billboard.
// The web build draws every NPC as a camera-facing quad sliced out of a per-agent
// 768x576 atlas (8 cols x 6 rows of 96x96 cells) with an unlit, alpha-cutout
// fragment shader that adds a per-texel fabric weave and a silhouette rim light.
// This is that shader: same atlas rect maths, same alpha threshold (0.5), same
// weave/rim constants, no lighting, depth-writing cutout so stereo sorting is stable.
Shader "Zoth/Agent"
{
    Properties
    {
        _MainTex("Atlas", 2D) = "white" {}
        _Rect("Atlas Rect (xy = cell offset, zw = cell size)", Vector) = (0,0,1,1)
        _RedMode("Crimson Clone Mode (03ng0cn1)", Float) = 0
        _AccentCol("Agent Aura Color", Color) = (0.96,0.78,0.32,1)
        _Proximity("Player Proximity 0..1", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite On
        Pass
        {
            Name "ZothAgent"
            Tags { "LightMode" = "UniversalForward" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Rect;
            float _RedMode;
            fixed4 _AccentCol;
            float _Proximity;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            // sprites.js hh(): per-texel white noise, used for the fabric weave
            float hh(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 t = _Rect.xy + i.uv * _Rect.zw;
                fixed4 c = tex2D(_MainTex, t);
                if (c.a < 0.5) discard;

                float2 tsz = _MainTex_TexelSize.zw;          // atlas size in texels
                float2 cell = floor(t * tsz);
                float weave = (hh(cell) - 0.5) * 0.08;
                float topEdge  = 1.0 - step(0.5, tex2D(_MainTex, t + float2(0.0, 1.0 / tsz.y)).a);
                float sideEdge = 1.0 - step(0.5, tex2D(_MainTex, t + float2(1.0 / tsz.x, 0.0)).a);
                float rim = max(topEdge, sideEdge * 0.7);

                float3 rgb = c.rgb;
                if (_RedMode > 0.5)
                {
                    // Exact 03ng0cn1 4-stop crimson palette from src/sprites.js:62
                    float l = max(rgb.r, max(rgb.g, rgb.b));
                    rgb = l < 0.12 ? float3(0.051, 0.012, 0.012)
                        : l < 0.35 ? float3(0.275, 0.055, 0.039)
                        : l < 0.60 ? float3(0.549, 0.118, 0.078)
                                   : float3(0.863, 0.196, 0.157);
                }

                float3 rimTint = _RedMode > 0.5 ? float3(0.95, 0.22, 0.16) : _AccentCol.rgb;
                // Subtle holographic scanline shimmer & proximity-reactive energy rim
                float scan = 0.96 + 0.04 * sin(i.uv.y * 140.0 - _Time.y * 5.5);
                float proxBoost = 1.0 + _Proximity * 1.45;
                float pulse = 0.85 + 0.15 * sin(_Time.y * 3.8);
                float3 col = saturate(rgb * (1.0 + weave) * scan
                                    + rgb * rim * (0.28 * proxBoost)
                                    + rimTint * rim * (0.20 * proxBoost * pulse)
                                    + rimTint * (_Proximity * 0.06));
                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
