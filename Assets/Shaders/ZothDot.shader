// World of Zoth - additive billboard dot shader.
// Brave new quads: each dot is 4 verts sharing one world position (UV0 = corner,
// UV1.x = size in metres, UV1.y = twinkle seed). The quad is expanded in view space,
// so no gl_PointSize and therefore no Vulkan/GLES point-size portability risk.
Shader "Zoth/Dot"
{
    Properties
    {
        _Intensity("Intensity", Float) = 1
        _FogNear("Fog Near", Float) = 6
        _FogFar("Fog Far", Float) = 60
        _Twinkle("Twinkle", Float) = 0.3
        _Softness("Softness", Float) = 0.55
        _NearMin("Near Fade Start", Float) = 0.30
        _NearFull("Near Fade Full", Float) = 0.95
        _SizeCap("Max Size / Depth", Float) = 0.12
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ZothDot"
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
                fixed4 color  : COLOR;
                float2 uv     : TEXCOORD0;
                float2 uv2    : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv    : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float _Intensity, _FogNear, _FogFar, _Twinkle, _Softness, _NearMin, _NearFull, _SizeCap;
            float4 _ZothPulse, _ZothPulse2;
            float _ZothMosh, _ZothSlowTime;
            float4 _ZothVelDir;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float wt = _ZothSlowTime > 0.001 ? _ZothSlowTime : _Time.y;
                float mosh = saturate(_ZothMosh);
                float3 wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                if (mosh > 0.01)
                {
                    float distCam = length(_WorldSpaceCameraPos.xyz - wpos);
                    float farMask = smoothstep(2.2, 9.0, distCam);
                    wpos -= _ZothVelDir.xyz * (mosh * farMask * (0.45 + v.uv2.y * 1.4));
                }
                float3 vpos = mul(UNITY_MATRIX_V, float4(wpos, 1.0)).xyz;
                float d = -vpos.z;

                float spr = v.uv2.x * (d * 0.0035 + 0.025);
                if (d > 0.001) spr = min(spr, _SizeCap * d);
                // Stretch photon dots into cybernetic speed streaks during datamosh
                vpos.xy += v.uv * float2(spr * (1.0 + mosh * 1.15), spr * (1.0 - mosh * 0.22));
                o.pos = mul(UNITY_MATRIX_P, float4(vpos, 1.0));

                float fog = 1.0 - saturate((d - _FogNear) / max(0.001, _FogFar - _FogNear));
                float pr1 = (_Time.y - _ZothPulse.w) * 16.0;
                if (pr1 > 0.0 && pr1 < 64.0)
                {
                    float r1 = length(wpos.xz - _ZothPulse.xz);
                    fog += exp(-pow((r1 - pr1) * 0.85, 2.0)) * 1.15 * (1.0 - pr1 / 64.0);
                }
                float pr2 = (_Time.y - _ZothPulse2.w) * 12.0;
                if (pr2 > 0.0 && pr2 < 44.0)
                {
                    float r2 = length(wpos.xz - _ZothPulse2.xz);
                    fog += exp(-pow((r2 - pr2) * 0.80, 2.0)) * 0.80 * (1.0 - pr2 / 44.0);
                }
                float tw = 1.0 - _Twinkle * 0.5 + (_Twinkle * 0.5) * sin(wt * 2.5 + v.uv2.y * 90.0);

                float near = saturate((d - _NearMin) / max(0.001, _NearFull - _NearMin));

                float3 dotCol = v.color.rgb;
                if (mosh > 0.01)
                {
                    float3 mTint = v.uv2.y > 0.5 ? float3(0.16, 0.94, 1.0) : float3(0.98, 0.34, 0.55);
                    dotCol = lerp(dotCol, mTint, mosh * 0.52 * smoothstep(2.0, 9.0, d));
                }

                o.color = fixed4(dotCol * _Intensity * fog * tw * near, 1.0);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float r = length(i.uv);
                // Dual-layer optical photon: crisp hot core + soft radial bloom halo
                float halo = 1.0 - smoothstep(_Softness * 0.35, 1.0, r);
                float core = 1.0 - smoothstep(0.0, 0.42, r);
                float3 rgb = i.color.rgb * (halo * 0.75 + core * 0.55) + float3(0.18, 0.16, 0.12) * core * core * length(i.color.rgb);
                return fixed4(rgb, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
