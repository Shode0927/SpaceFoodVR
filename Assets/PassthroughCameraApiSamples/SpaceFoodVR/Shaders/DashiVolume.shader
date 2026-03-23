// 和宙食VR - だし汁ボリュームシェーダー
// 宇宙空間に浮遊するだし汁の塊：大きな低周波変形 + 表面の波紋
// WaterSphereと同様のQuestシングルパスステレオ対応

Shader "SpaceFoodVR/DashiVolume"
{
    Properties
    {
        // ── 色 ──
        _CoreColor      ("Core Color",          Color)          = (0.52, 0.28, 0.06, 1)
        _RimColor       ("Rim Color",           Color)          = (0.88, 0.56, 0.14, 1)
        _FresnelPow     ("Fresnel Power",       Range(1, 5))    = 2.2
        _RimStr         ("Rim Brightness",      Range(0.5, 5))  = 2.6

        // ── スペキュラー ──
        _Shininess      ("Specular Sharpness",  Range(32, 512)) = 280
        _SpecStr        ("Specular Strength",   Range(0, 4))    = 2.0

        // ── 透明度 ──
        _AlphaCenter    ("Alpha Center",        Range(0, 0.6))  = 0.30
        _AlphaRim       ("Alpha Rim",           Range(0.4, 1))  = 0.78

        // ── 発光（タッチ時） ──
        _EmissionColor  ("Emission (touch)",    Color)          = (0, 0, 0, 1)

        // ── だし汁揺らぎ（宇宙空間の液体塊の大振幅低周波変形） ──
        _WobbleAmp      ("Wobble Amplitude",    Range(0, 0.15)) = 0.072
        _WobbleSpeed    ("Wobble Speed",        Range(0, 3.0))  = 0.75
    }

    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }

        // ── Pass 1: 内面（液体の奥行き感） ──
        Pass
        {
            Name "INNER"
            Cull Front
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _RimColor;
            float  _FresnelPow;
            float  _WobbleAmp;
            float  _WobbleSpeed;

            struct a2v {
                float4 v : POSITION; float3 n : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f {
                float4 pos : SV_POSITION;
                float3 wN  : TEXCOORD0;
                float3 wP  : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ── だし汁の大振幅低周波変形 ──
            // 宇宙空間の液体塊：重力なし→球面調和低次モードで大きく揺れる
            float dashiWobble(float3 n, float t) {
                // 低周波: 全体の大きな伸び縮み（最も支配的・非対称に）
                float lo  = sin(n.x * 1.51 + t * 0.71) * cos(n.y * 1.73 - t * 0.53) * 1.5
                          + sin(n.y * 1.27 - t * 0.89) * cos(n.z * 1.89 + t * 0.62) * 1.3
                          + sin(n.z * 1.63 + t * 0.44) * cos(n.x * 1.41 - t * 0.77) * 1.0;
                // 中周波: 表面のうねり（もっと荒い）
                float mid = sin(n.x * 2.83 + t * 1.31) * cos(n.y * 3.14 - t * 0.98)
                          + sin(n.z * 2.51 - t * 0.87) * cos(n.x * 2.17 + t * 1.14)
                          + sin(n.y * 3.77 + t * 1.52) * cos(n.z * 2.93 - t * 0.81) * 0.8
                          + sin(n.x * 4.13 - t * 1.09) * cos(n.y * 3.61 + t * 0.95) * 0.6;
                // 高周波: 細かい表面揺らぎ
                float hi  = sin(n.x * 5.31 + t * 1.87) * cos(n.y * 4.71 - t * 1.53) * 0.4
                          + sin(n.z * 6.17 - t * 2.11) * cos(n.x * 5.83 + t * 1.73) * 0.3;
                return (lo * 0.50 + mid * 0.37 + hi * 0.13) * 0.46; // ±~0.46 に正規化
            }

            v2f vert(a2v i) {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 n0 = normalize(i.v.xyz);
                float  t  = _Time.y * _WobbleSpeed;
                i.v.xyz  += n0 * dashiWobble(n0, t) * _WobbleAmp;
                o.pos = UnityObjectToClipPos(i.v);
                o.wN  = UnityObjectToWorldNormal(i.n);
                o.wP  = mul(unity_ObjectToWorld, i.v).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.wN), V = normalize(UnityWorldSpaceViewDir(i.wP));
                float  f = pow(1 - saturate(dot(-N, V)), _FresnelPow);
                return fixed4(_RimColor.rgb * 0.4, f * 0.15);
            }
            ENDCG
        }

        // ── Pass 2: 外面 ──
        Pass
        {
            Name "OUTER"
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _CoreColor, _RimColor, _EmissionColor;
            float  _FresnelPow, _RimStr;
            float  _Shininess, _SpecStr;
            float  _AlphaCenter, _AlphaRim;
            float  _WobbleAmp, _WobbleSpeed;

            struct a2v {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f {
                float4 pos : SV_POSITION;
                float3 wN  : TEXCOORD0;
                float3 wP  : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float dashiWobble(float3 n, float t) {
                float lo  = sin(n.x * 1.51 + t * 0.71) * cos(n.y * 1.73 - t * 0.53) * 1.5
                          + sin(n.y * 1.27 - t * 0.89) * cos(n.z * 1.89 + t * 0.62) * 1.3
                          + sin(n.z * 1.63 + t * 0.44) * cos(n.x * 1.41 - t * 0.77) * 1.0;
                float mid = sin(n.x * 2.83 + t * 1.31) * cos(n.y * 3.14 - t * 0.98)
                          + sin(n.z * 2.51 - t * 0.87) * cos(n.x * 2.17 + t * 1.14)
                          + sin(n.y * 3.77 + t * 1.52) * cos(n.z * 2.93 - t * 0.81) * 0.8
                          + sin(n.x * 4.13 - t * 1.09) * cos(n.y * 3.61 + t * 0.95) * 0.6;
                float hi  = sin(n.x * 5.31 + t * 1.87) * cos(n.y * 4.71 - t * 1.53) * 0.4
                          + sin(n.z * 6.17 - t * 2.11) * cos(n.x * 5.83 + t * 1.73) * 0.3;
                return (lo * 0.50 + mid * 0.37 + hi * 0.13) * 0.46;
            }

            v2f vert(a2v v) {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 n0 = normalize(v.vertex.xyz);
                float  t  = _Time.y * _WobbleSpeed;
                float  d  = dashiWobble(n0, t) * _WobbleAmp;

                v.vertex.xyz += n0 * d;

                // 数値勾配で揺らぎを反映した法線を計算
                float  eps = 0.030;
                float3 up  = abs(n0.y) < 0.9 ? float3(0,1,0) : float3(1,0,0);
                float3 tU  = normalize(cross(n0, up));
                float3 tV  = cross(n0, tU);
                float  dU  = dashiWobble(normalize(n0 + tU * eps), t) * _WobbleAmp;
                float  dV  = dashiWobble(normalize(n0 + tV * eps), t) * _WobbleAmp;
                float3 pN  = normalize(n0 - tU*((dU-d)/eps) - tV*((dV-d)/eps));

                o.pos = UnityObjectToClipPos(v.vertex);
                o.wN  = UnityObjectToWorldNormal(pN);
                o.wP  = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N  = normalize(i.wN);
                float3 V  = normalize(UnityWorldSpaceViewDir(i.wP));
                float3 L  = normalize(_WorldSpaceLightPos0.xyz);
                float  nv = saturate(dot(N, V));

                float fresnel = pow(1.0 - nv, _FresnelPow);

                // 色: 中心=深い琥珀, 縁=黄金色の光沢
                fixed3 col = lerp(_CoreColor.rgb * 0.65, _RimColor.rgb * _RimStr, fresnel);
                col *= saturate(dot(N, L)) * 0.32 + 0.68;

                // スペキュラー（揺らぎ法線により光が踊る）
                float3 H = normalize(L + V);
                col += _RimColor.rgb * pow(saturate(dot(N,H)), _Shininess) * _SpecStr;

                // タッチ発光
                col += _EmissionColor.rgb;

                float alpha = lerp(_AlphaCenter, _AlphaRim, pow(fresnel, 0.6));
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
    FallBack "Transparent/Diffuse"
}
