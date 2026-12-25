// World of Zoth v4.0 - Stereo-Safe PBR Shader for CC0 3D Props & Poly Haven ORM Surfaces.
// Samples baked albedo (_MainTex) + packed linear ORM (_OrmTex: R=AO, G=Roughness, B=Metallic)
// + optional tangent normal (_BumpMap), lit with World of Zoth's dual-hemisphere cyber lighting,
// Fresnel rim, pulsing neon emission, sonar wave (_ZothPulse), and distance fog.
Shader "Zoth/PropPBR"
{
    Properties
    {
        _MainTex("Albedo (sRGB)", 2D) = "white" {}
        _OrmTex("ORM (Linear: R=AO G=Rough B=Metal)", 2D) = "white" {}
        _NormalTex("Normal (Linear RGB)", 2D) = "bump" {}
        _HasOrm("Has ORM Map", Float) = 0
        _HasNormal("Has Normal Map", Float) = 0
        _Color("Base Tint", Color) = (0.85, 0.88, 0.94, 1)
        _Accent("Accent Gold/Theme", Color) = (0.96, 0.72, 0.18, 1)
        _Cyan("Cyan Rim", Color) = (0.14, 0.88, 0.98, 1)
        _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionPulse("Emission Pulse", Float) = 0
        _Roughness("Fallback Roughness", Range(0.08, 1.0)) = 0.42
        _Metallic("Fallback Metallic", Range(0.0, 1.0)) = 0.55
        _FogNear("Fog Near", Float) = 14
        _FogFar("Fog Far", Float) = 115
        _UvScale("UV Tiling", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Back
        ZWrite On
        Pass
        {
            Name "ZothPropPBR"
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
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv  : TEXCOORD0;
                float3 w   : TEXCOORD1;
                float3 n   : TEXCOORD2;
                float  d   : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex, _OrmTex, _NormalTex;
            float _HasOrm, _HasNormal, _Roughness, _Metallic, _FogNear, _FogFar, _UvScale, _EmissionPulse;
            fixed4 _Color, _Accent, _Cyan, _EmissionColor;

            float4 _ZothPulse;
            float4 _ZothPulse2;
            fixed4 _ZothPulseCol;
            float  _ZothMosh;
            float  _ZothSlowTime;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 wpos = mul(unity_ObjectToWorld, v.vertex);
                o.w = wpos.xyz;
                o.n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                o.uv = v.uv * _UvScale;
                o.pos = mul(UNITY_MATRIX_VP, wpos);
                o.d = length(UnityWorldSpaceViewDir(wpos.xyz));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float fog = 1.0 - saturate((i.d - _FogNear) / max(0.001, _FogFar - _FogNear));
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.w);
                float3 N = normalize(i.n);
                if (dot(N, V) < 0.0) N = -N;

                fixed3 alb = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                float ao = 1.0;
                float rough = _Roughness;
                float metal = _Metallic;

                if (_HasOrm > 0.5)
                {
                    fixed3 orm = tex2D(_OrmTex, i.uv).rgb;
                    ao = lerp(0.45, 1.0, orm.r);
                    rough = clamp(orm.g, 0.08, 0.96);
                    metal = saturate(orm.b);
                }

                if (_HasNormal > 0.5)
                {
                    float3 tn = tex2D(_NormalTex, i.uv).xyz * 2.0 - 1.0;
                    float3 upRef = abs(N.y) < 0.95 ? float3(0, 1, 0) : float3(1, 0, 0);
                    float3 T = normalize(cross(upRef, N));
                    float3 B = cross(N, T);
                    N = normalize(N + (T * tn.x + B * tn.y) * 0.55);
                }

                float wt = _ZothSlowTime > 0.001 ? _ZothSlowTime : _Time.y;
                float mosh = saturate(_ZothMosh);

                // Dual-hemisphere cyber key + cyan rim fill
                float3 L1 = normalize(float3(0.55, 0.78, 0.42));
                float3 L2 = normalize(float3(-0.62, 0.42, -0.56));
                float ndl1 = saturate(dot(N, L1) * 0.5 + 0.5);
                float ndl2 = saturate(dot(N, L2) * 0.5 + 0.5);

                // Metallic-roughness Blinn-Phong approximation tuned for Quest 3S dark cyber-city
                float3 H1 = normalize(L1 + V);
                float3 H2 = normalize(L2 + V);
                float specPow = lerp(72.0, 10.0, rough);
                float spec1 = pow(saturate(dot(N, H1)), specPow);
                float spec2 = pow(saturate(dot(N, H2)), specPow * 0.75);

                float3 diffColor = alb * (1.0 - metal * 0.65);
                float3 specTint = lerp(float3(0.12, 0.12, 0.14), alb + _Accent.rgb * 0.35, metal);

                float3 col = diffColor * (0.28 + 0.72 * ndl1) * ao;
                col += diffColor * _Cyan.rgb * (0.18 * ndl2) * ao;
                col += specTint * (_Accent.rgb * spec1 * 0.75 + _Cyan.rgb * spec2 * 0.45) * (1.15 - rough * 0.75);

                // Cyber Fresnel silhouette edge catch
                float fresnel = pow(1.0 - saturate(dot(N, V)), 2.8);
                col += lerp(_Accent.rgb, _Cyan.rgb, 0.42 + mosh * 0.45) * (fresnel * (0.24 + metal * 0.18));

                // Emissive accents (console displays, pylon emitters, drone optics)
                float pulse = _EmissionPulse > 0.01 ? (0.72 + 0.28 * sin(wt * _EmissionPulse + i.w.x * 0.4 + i.w.z * 0.4)) : 1.0;
                col += _EmissionColor.rgb * pulse;

                // World sonar pulse wave integration (matches Zoth/Solid)
                float pulseHit = 0.0;
                float pr1 = (_Time.y - _ZothPulse.w) * 16.0;
                if (pr1 > 0.0 && pr1 < 64.0)
                {
                    float r1 = length(i.w.xz - _ZothPulse.xz);
                    pulseHit += exp(-pow((r1 - pr1) * 0.85, 2.0)) * (1.0 - pr1 / 64.0);
                }
                float pr2 = (_Time.y - _ZothPulse2.w) * 12.0;
                if (pr2 > 0.0 && pr2 < 44.0)
                {
                    float r2 = length(i.w.xz - _ZothPulse2.xz);
                    pulseHit += exp(-pow((r2 - pr2) * 0.80, 2.0)) * 0.75 * (1.0 - pr2 / 44.0);
                }
                float3 pTint = _ZothPulseCol.a > 0.01 ? _ZothPulseCol.rgb : _Accent.rgb;
                col += pTint * (pulseHit * 0.32);

                float3 fogCol = lerp(_Accent.rgb * 0.014 + float3(0.005, 0.004, 0.007),
                                     _Cyan.rgb * 0.028 + float3(0.004, 0.008, 0.016), mosh);
                float3 outCol = lerp(fogCol, col, fog);
                return fixed4(outCol, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
