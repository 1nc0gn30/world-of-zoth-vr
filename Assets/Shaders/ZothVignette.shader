// World of Zoth - comfort vignette / teleport flash layer.
// A single quad parented to the head camera. Alpha ramps with locomotion speed
// (motion-sickness comfort, standard for smooth locomotion) and flashes on zone jumps.
// Renders in the Overlay queue: always on top, never depth-tested.
Shader "Zoth/Vignette"
{
    Properties
    {
        _Color("Color", Color) = (0,0,0,1)
        _Amount("Amount", Range(0,1)) = 0
        _InnerRadius("Inner Radius", Range(0,1)) = 0.42
        _OuterRadius("Outer Radius", Range(0,1)) = 1.05
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Overlay" "RenderPipeline" = "UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZTest Always
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ZothVignette"
            Tags { "LightMode" = "UniversalForward" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float _Amount, _InnerRadius, _OuterRadius;
            float _ZothMosh, _ZothSlowTime;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float vhash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 c = (i.uv - 0.5) * 2.0;
                float r = length(c);
                float baseA = smoothstep(_InnerRadius, _OuterRadius, r) * _Amount;
                float3 rgb = _Color.rgb;

                // Peripheral Sandevistan datamosh speed-lines & macroblock glitch rim while sprinting/dashing.
                // Strictly outer peripheral (r > 0.58) so center vision stays 100% clear & VR-comfortable.
                float mosh = saturate(_ZothMosh);
                if (mosh > 0.01 && _InnerRadius > 0.1)
                {
                    float edge = smoothstep(0.58, 1.15, r);
                    float ang = atan2(c.y, c.x);
                    // Radial cyber speed streaks shooting outward
                    float spoke = floor(ang * 24.0);
                    float sh = vhash(float2(spoke, floor(_Time.y * 14.0)));
                    float streak = smoothstep(0.55, 0.98, sh) * edge;

                    // Quantized datamosh horizontal glitch blocks along outer rim
                    float2 bCell = floor(float2(i.uv.x * 18.0, i.uv.y * 28.0));
                    float bh = vhash(bCell + floor(_Time.y * 9.0));
                    float block = step(0.84, bh) * edge;

                    float fxA = saturate((streak * 0.42 + block * 0.35) * mosh);
                    float3 fxCol = lerp(float3(0.12, 0.92, 1.0), float3(0.98, 0.68, 0.18), step(0.5, sh));
                    if (block > 0.5) fxCol = lerp(fxCol, float3(0.98, 0.18, 0.48), 0.55);

                    float outA = saturate(baseA + fxA * 0.55);
                    rgb = lerp(rgb, fxCol, saturate(fxA / max(0.001, outA)));
                    return fixed4(rgb, outA);
                }

                return fixed4(rgb, baseA);
            }
            ENDCG
        }
    }
    Fallback Off
}
