// World of Zoth - cyberscape solid surface.
// Ports solidMat()/terrainMat() from the web build: procedural world-space
// cyber-concrete + wet paver tiles, hemisphere lighting, distance fog.
// Written two-sided-ish on purpose: lighting uses dot*0.5+0.5 and class branches
// use abs(normal.y) so inverted windings never read as black holes.
Shader "Zoth/Solid"
{
    Properties
    {
        _Color("Base", Color) = (0.045,0.038,0.028,1)
        _Accent("Accent", Color) = (0.96,0.72,0.18,1)
        _Cyan("Cyan", Color) = (0.13,0.83,0.93,1)
        _FogNear("Fog Near", Float) = 12
        _FogFar("Fog Far", Float) = 88
        _Bump("Bump", Float) = 1
        _Wet("Wet", Float) = 1
        _Win("Win", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite On
        Pass
        {
            Name "ZothSolid"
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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 w   : TEXCOORD0;
                float3 n   : TEXCOORD1;
                float  d   : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color, _Accent, _Cyan;
            float _FogNear, _FogFar, _Bump, _Wet, _Win;
            sampler2D _ZothBasaltTex, _ZothBasaltNorm, _ZothBasaltOrm;
            float _ZothHasBasalt;
            float4 _ZothPulse;      // xyz = world origin, w = trigger time
            float4 _ZothPulse2;     // secondary pulse
            fixed4 _ZothPulseCol;   // rgb = pulse tint (gold or crimson)
            float  _ZothMosh;       // 0..1 datamosh intensity during sprint/dash
            float  _ZothSlowTime;   // dilated world clock (slows down during sprint/dash)
            float4 _ZothVelDir;     // xyz = player velocity direction, w = speed factor

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float4 wpos = mul(unity_ObjectToWorld, v.vertex);
                // Subtle macroblock shear on distant monoliths during datamosh sprint/dash
                if (_ZothMosh > 0.01)
                {
                    float distCam = length(_WorldSpaceCameraPos.xyz - wpos.xyz);
                    float farMask = smoothstep(4.5, 18.0, distCam);
                    float band = floor(wpos.y * 0.75 + floor(_ZothSlowTime * 6.0) * 0.5);
                    float j = frac(sin(band * 91.7 + floor(wpos.x * 0.25) * 17.3) * 43758.5453) - 0.5;
                    wpos.xyz -= _ZothVelDir.xyz * (_ZothMosh * farMask * (0.35 + abs(j) * 0.85));
                }
                o.w = wpos.xyz;
                o.n = normalize(mul((float3x3)unity_ObjectToWorld, v.normal));
                o.pos = mul(UNITY_MATRIX_VP, wpos);
                o.d = length(UnityWorldSpaceViewDir(wpos.xyz));
                return o;
            }

            float h2(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            float n2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(h2(i), h2(i + float2(1, 0)), f.x),
                            lerp(h2(i + float2(0, 1)), h2(i + float2(1, 1)), f.x), f.y);
            }

            float fbm(float2 p) { return n2(p) * 0.65 + n2(p * 2.13) * 0.35; }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float fog = 1.0 - saturate((i.d - _FogNear) / max(0.001, _FogFar - _FogNear));
                float3 V = normalize(_WorldSpaceCameraPos.xyz - i.w);

                // Rich obsidian cyber-basalt base with subtle depth lift so architecture reads in stereo
                float3 base = clamp(_Color.rgb, float3(0.009, 0.008, 0.007), float3(0.022, 0.018, 0.014));
                float3 N = normalize(i.n);
                // Ensure normal faces viewer on two-sided quads for accurate Fresnel & specular
                if (dot(N, V) < 0.0) N = -N;

                float wt = _ZothSlowTime > 0.001 ? _ZothSlowTime : _Time.y;
                float mosh = saturate(_ZothMosh);

                // Datamosh macroblock coordinate freeze-smear when sprinting/dashing
                float3 wp = i.w;
                float moshBlock = 0.0;
                if (mosh > 0.01)
                {
                    float distM = smoothstep(3.0, 14.0, i.d);
                    float3 qBlock = floor(wp * lerp(1.6, 0.85, mosh));
                    float bh = h2(qBlock.xz + qBlock.y * 13.7);
                    moshBlock = step(1.0 - mosh * 0.42 * distM, bh);
                    wp = lerp(wp, qBlock / lerp(1.6, 0.85, mosh) - _ZothVelDir.xyz * (mosh * 1.6), moshBlock * 0.82);
                }

                float b0 = fbm(wp.xz * 2.2 + wp.xy * 1.6);
                float bx = fbm(wp.xz * 2.2 + wp.xy * 1.6 + float2(0.08, 0.0)) - b0;
                float by = fbm(wp.xz * 2.2 + wp.xy * 1.6 + float2(0.0, 0.08)) - b0;
                N = normalize(N + float3(bx, by, bx) * 1.25 * _Bump);

                // Photographic Wet Obsidian Cyber-Basalt PBR + 2-Step POM Relief (World of Zoth v3)
                float basaltRough = 0.45;
                float basaltAO = 1.0;
                if (_ZothHasBasalt > 0.5)
                {
                    float2 buv = abs(i.n.y) > 0.5
                        ? wp.xz * 0.28
                        : float2(abs(i.n.x) > abs(i.n.z) ? wp.z : wp.x, wp.y) * 0.24;
                    if (abs(i.n.y) > 0.5 && i.d < 18.0)
                    {
                        float2 pOff = V.xz / (abs(V.y) + 0.35) * 0.015 * (1.0 - saturate(i.d / 18.0));
                        float h1 = tex2D(_ZothBasaltOrm, buv).b;
                        buv -= pOff * (1.0 - h1);
                        float h2 = tex2D(_ZothBasaltOrm, buv).b;
                        buv -= pOff * (1.0 - h2) * 0.5;
                    }
                    fixed3 bAlb = tex2D(_ZothBasaltTex, buv).rgb;
                    fixed3 bOrm = tex2D(_ZothBasaltOrm, buv).rgb;
                    float3 bTn  = tex2D(_ZothBasaltNorm, buv).xyz * 2.0 - 1.0;
                    basaltAO = 0.55 + 0.45 * bOrm.r;
                    basaltRough = clamp(bOrm.g, 0.10, 0.90);
                    N = normalize(N + (abs(i.n.y) > 0.5 ? float3(bTn.x, 0.0, bTn.y) : float3(bTn.x * 0.5, bTn.y, bTn.x * 0.5)) * (0.62 * _Bump));
                    base = lerp(base, bAlb * 0.14 + base * 0.65, 0.72) * basaltAO;
                }

                // Key + fill dual-hemisphere lighting
                float3 L1 = normalize(float3(0.55, 0.78, 0.42));
                float3 L2 = normalize(float3(-0.62, 0.35, -0.58));
                float ndl1 = clamp(dot(N, L1) * 0.5 + 0.5, 0.0, 1.0);
                float ndl2 = clamp(dot(N, L2) * 0.5 + 0.5, 0.0, 1.0);
                float3 col = base * (0.48 + 0.52 * ndl1) + _Cyan.rgb * (0.006 * ndl2);

                // Cybernetic Fresnel rim glow on architectural edges & avatar surfaces
                float fresnel = pow(1.0 - saturate(dot(N, V)), 3.2);
                col += lerp(_Accent.rgb, _Cyan.rgb, 0.25 + mosh * 0.55) * (fresnel * (0.075 + mosh * 0.14));

                // Expanding sonar pulse wave (matches web render.js pulse/pulse2)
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

                if (abs(i.n.y) < 0.5)
                {
                    // Obsidian monolith facade: architectural seams, upward data conduits, glowing windows
                    float u = abs(i.n.x) > abs(i.n.z) ? wp.z : wp.x;
                    float seamY = smoothstep(0.055, 0.0, abs(frac(wp.y / 3.0) - 0.5));
                    float seamX = smoothstep(0.045, 0.0, abs(frac(u / 1.8) - 0.5));
                    col += _Accent.rgb * (0.020 * max(seamY, seamX));
                    // Ground-bounce amber uplight near street level
                    col += _Accent.rgb * (0.036 * exp(-max(0.0, i.w.y) * 0.52));

                    // Animated vertical energy conduit scanline climbing monoliths (slowed by wt!)
                    float scanWave = smoothstep(0.92, 1.0, sin(wp.y * 0.55 - wt * 1.9 + floor(u * 0.25) * 2.3));
                    col += lerp(_Accent.rgb, _Cyan.rgb, 0.45) * (scanWave * seamX * 0.16 * _Win);

                    // Crisp glowing window grid with warm amber + electric cyan accents
                    float2 wCell = floor(float2(u * 0.85, wp.y * 0.72));
                    float2 wUv = frac(float2(u * 0.85, wp.y * 0.72));
                    float inWin = step(0.28, wUv.x) * step(wUv.x, 0.72) * step(0.30, wUv.y) * step(wUv.y, 0.70);
                    float rng = h2(wCell + floor(wp.xz * 0.1));
                    if (inWin > 0.5 && i.w.y > 1.2 && rng > 0.80)
                    {
                        float flick = 0.78 + 0.22 * sin(wt * 2.4 + rng * 40.0);
                        float3 wCol = rng > 0.93 ? _Cyan.rgb : _Accent.rgb;
                        float pane = 1.0 - length((wUv - 0.5) * 2.2) * 0.35;
                        col += wCol * (0.24 * flick * pane * _Win);
                    }
                    // Datamosh horizontal chromatic smear bands across smeared macroblocks
                    if (moshBlock > 0.5)
                    {
                        float streak = smoothstep(0.4, 1.0, sin(wp.y * 9.0 + wt * 2.0));
                        col += lerp(_Cyan.rgb, float3(0.98, 0.22, 0.52), streak) * (0.14 * mosh);
                    }
                    col += pTint * (pulseHit * 0.26);
                }
                else
                {
                    // Obsidian wet-paver ground: reflective puddles + crisp circuit grid + specular sheen
                    float2 uv = wp.xz;
                    float puddleNoise = fbm(uv * 0.26);
                    float puddle = smoothstep(0.54, 0.74, puddleNoise);
                    float tX = smoothstep(0.035, 0.0, abs(frac(uv.x * 0.5) - 0.5));
                    float tZ = smoothstep(0.035, 0.0, abs(frac(uv.y * 0.5) - 0.5));
                    float grid = max(tX, tZ);
                    col += _Accent.rgb * (0.018 * grid);

                    float3 H1 = normalize(L1 + V);
                    float3 H2 = normalize(L2 + V);
                    float specPow = lerp(52.0, 14.0, basaltRough);
                    float spec1 = pow(saturate(dot(N, H1)), specPow);
                    float spec2 = pow(saturate(dot(N, H2)), specPow * 0.72);
                    float ripple = 0.78 + 0.22 * sin(wt * 1.9 + uv.x * 1.3 + uv.y * 0.9);
                    col += _Accent.rgb * (puddle * (0.032 * ripple + spec1 * 0.36) * _Wet + spec1 * (1.0 - basaltRough) * 0.12);
                    col += _Cyan.rgb   * (puddle * spec2 * 0.22 * _Wet);
                    if (moshBlock > 0.5) col += _Cyan.rgb * (0.09 * mosh);
                    col += pTint * (pulseHit * 0.30);
                }

                // Atmospheric horizon haze shifts subtly toward electric cyber-cyan during time dilation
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
