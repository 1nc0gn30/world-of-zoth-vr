// World of Zoth - additive lattice line shader.
// Ports the web build's latMat(): per-vertex colour, distance fog, twinkle.
// Used with MeshTopology.Lines meshes; URP renders the UniversalForward pass.
Shader "Zoth/Lattice"
{
    Properties
    {
        _Tint("Tint", Color) = (1,1,1,1)
        _Intensity("Intensity", Float) = 1
        _FogNear("Fog Near", Float) = 8
        _FogFar("Fog Far", Float) = 70
        _Twinkle("Twinkle", Float) = 0.25
        _NearMin("Near Fade Start", Float) = 0.30
        _NearFull("Near Fade Full", Float) = 0.95
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            Name "ZothLattice"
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                fixed4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Tint;
            float _Intensity, _FogNear, _FogFar, _Twinkle, _NearMin, _NearFull;
            float4 _ZothPulse, _ZothPulse2;
            float _ZothMosh, _ZothSlowTime;
            float4 _ZothVelDir;

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 wpos = mul(unity_ObjectToWorld, v.vertex);
                float wt = _ZothSlowTime > 0.001 ? _ZothSlowTime : _Time.y;
                float d = length(UnityWorldSpaceViewDir(wpos.xyz));

                // Datamosh Sandevistan vertex smear & chromatic shift when sprinting/dashing
                float mosh = saturate(_ZothMosh);
                float h = frac(sin(dot(v.vertex.xyz, float3(12.9898, 78.233, 37.719))) * 43758.5453);
                if (mosh > 0.01)
                {
                    float farMask = smoothstep(2.4, 10.0, d);
                    float glitchGate = step(0.42, frac(h * 11.3 + floor(wt * 5.0) * 0.23));
                    wpos.xyz -= _ZothVelDir.xyz * (mosh * farMask * (0.28 + glitchGate * 1.35));
                    wpos.y += (h - 0.5) * mosh * farMask * glitchGate * 0.35;
                }
                o.pos = mul(UNITY_MATRIX_VP, wpos);

                float fog = 1.0 - saturate((d - _FogNear) / max(0.001, _FogFar - _FogNear));

                // Sonar pulse wave (matches web render.js lightAt)
                float pr1 = (_Time.y - _ZothPulse.w) * 16.0;
                if (pr1 > 0.0 && pr1 < 64.0)
                {
                    float r1 = length(wpos.xz - _ZothPulse.xz);
                    fog += exp(-pow((r1 - pr1) * 0.85, 2.0)) * 1.35 * (1.0 - pr1 / 64.0);
                }
                float pr2 = (_Time.y - _ZothPulse2.w) * 12.0;
                if (pr2 > 0.0 && pr2 < 44.0)
                {
                    float r2 = length(wpos.xz - _ZothPulse2.xz);
                    fog += exp(-pow((r2 - pr2) * 0.80, 2.0)) * 0.95 * (1.0 - pr2 / 44.0);
                }

                float near = saturate((d - _NearMin) / max(0.001, _NearFull - _NearMin));

                float tw = 1.0 - _Twinkle * 0.5 + (_Twinkle * 0.5) * sin(wt * 3.0 + h * 40.0);
                // Travelling energy current (visibly slows down during bullet-time dilation!)
                float flow = 1.0 + 0.28 * pow(0.5 + 0.5 * sin(wpos.y * 0.65 - wt * 2.6 + (wpos.x + wpos.z) * 0.12), 4.0);

                float3 baseCol = v.color.rgb * _Tint.rgb;
                if (mosh > 0.01)
                {
                    float3 moshTint = h > 0.5 ? float3(0.14, 0.92, 1.0) : float3(0.98, 0.28, 0.52);
                    baseCol = lerp(baseCol, moshTint, mosh * 0.55 * smoothstep(2.2, 10.0, d));
                }

                o.color = fixed4(baseCol * _Intensity * fog * tw * flow * near, 1.0);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return fixed4(i.color.rgb, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
