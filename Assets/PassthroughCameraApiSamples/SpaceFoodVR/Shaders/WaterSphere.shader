// 和宙食VR - 水球シェーダー
// Meta Cookie論文の知見に基づく:
//   - 色の忠実度が液体知覚を左右する → 水の色を精密に再現
//   - 距離連動の視覚強度 → ProximityGlow プロパティで制御
//   - 視覚と動作の同期 → コーストアニメで表面変化を常時表示
// 表面張力振動モード → 頂点シェーダーでリアルな揺らぎを実現
// Quest VR 両目対応 (GrabPassなし・single-pass stereo instancing対応)

Shader "SpaceFoodVR/WaterSphere"
{
    Properties
    {
        // ── 色（論文: 色の忠実度が知覚精度を決定） ──
        _RimColor       ("Rim Color",           Color)          = (0.92, 0.98, 1.00, 1)
        _CoreColor      ("Core Tint",           Color)          = (0.70, 0.92, 1.00, 1)
        _FresnelPow     ("Fresnel Power",       Range(1.5, 6))  = 2.6
        _RimStr         ("Rim Brightness",      Range(0.5, 5))  = 2.8

        // ── スペキュラー ──
        _Shininess      ("Specular Sharpness",  Range(64,1024)) = 450
        _SpecStr        ("Specular Strength",   Range(0, 4))    = 2.5

        // ── コーストパターン（水中の光の揺らぎ） ──
        _CausticStr     ("Caustic Strength",    Range(0, 0.6))  = 0.12
        _CausticSpeed   ("Caustic Speed",       Range(0, 4))    = 1.0

        // ── 透明度 ──
        _AlphaCenter    ("Alpha Center",        Range(0, 0.3))  = 0.03
        _AlphaRim       ("Alpha Rim",           Range(0.3, 1))  = 0.85

        // ── 距離連動グロー（論文の距離→強度制御） ──
        _ProximityGlow  ("Proximity Glow",      Range(0, 1))    = 0.0

        // ── タッチ発光 ──
        _EmissionColor  ("Emission (touch)",    Color)          = (0,0,0,1)

        // ── 水面揺らぎ（表面張力振動モード） ──
        // 球面調和関数の低次モードを模倣：全体がゆっくり脈動する
        _WobbleAmp      ("Wobble Amplitude",    Range(0, 0.06)) = 0.025
        _WobbleSpeed    ("Wobble Speed",        Range(0, 2))    = 0.60
    }

    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" }

        // ── Pass 1: 内面（薄い奥行き感） ──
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
            float  _ProximityGlow;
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

            // ── 表面張力振動モード（球面調和の低次モードを合成） ──
            // n: 単位球面上の方向ベクトル, t: 時刻
            float wobble(float3 n, float t) {
                // 3つの異なる周波数・位相を重ね合わせて有機的な揺らぎを作る
                float w = sin(n.x * 3.14 + t * 1.10) * cos(n.y * 2.71 + t * 0.83)   // モード2
                        + sin(n.y * 2.39 - t * 0.91) * cos(n.z * 3.53 + t * 1.27)   // モード3
                        + sin(n.z * 1.97 + t * 0.63) * cos(n.x * 2.83 - t * 0.71) * 0.6; // モード4
                return w / 2.5; // ±1 に正規化
            }

            v2f vert(a2v i) {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // 球面法線方向に頂点を変位させる（コリジョンには影響しない）
                float3 n0   = normalize(i.v.xyz);
                float  t    = _Time.y * _WobbleSpeed;
                i.v.xyz    += n0 * wobble(n0, t) * _WobbleAmp;

                o.pos = UnityObjectToClipPos(i.v);
                o.wN  = UnityObjectToWorldNormal(i.n); // 内面は元法線でフレネル計算
                o.wP  = mul(unity_ObjectToWorld, i.v).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N = normalize(i.wN), V = normalize(UnityWorldSpaceViewDir(i.wP));
                float  f = pow(1 - saturate(dot(-N, V)), _FresnelPow);
                // 近づいたとき内部が青く光り始める（距離連動）
                float glow = f * (0.08 + _ProximityGlow * 0.4);
                return fixed4(_RimColor.rgb * 0.5, glow);
            }
            ENDCG
        }

        // ── Pass 2: 表面 ──
        Pass
        {
            Name "SURFACE"
            Cull Back
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _RimColor, _CoreColor, _EmissionColor;
            float  _FresnelPow, _RimStr;
            float  _Shininess, _SpecStr;
            float  _CausticStr, _CausticSpeed;
            float  _AlphaCenter, _AlphaRim;
            float  _ProximityGlow;
            float  _WobbleAmp;
            float  _WobbleSpeed;

            struct a2v {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv     : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f {
                float4 pos : SV_POSITION;
                float3 wN  : TEXCOORD0;  // 揺らぎを反映した法線
                float3 wP  : TEXCOORD1;
                float2 uv  : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // ── 表面張力振動モード ──
            float wobble(float3 n, float t) {
                float w = sin(n.x * 3.14 + t * 1.10) * cos(n.y * 2.71 + t * 0.83)
                        + sin(n.y * 2.39 - t * 0.91) * cos(n.z * 3.53 + t * 1.27)
                        + sin(n.z * 1.97 + t * 0.63) * cos(n.x * 2.83 - t * 0.71) * 0.6;
                return w / 2.5;
            }

            v2f vert(a2v v) {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 n0 = normalize(v.vertex.xyz);
                float  t  = _Time.y * _WobbleSpeed;
                float  d  = wobble(n0, t) * _WobbleAmp;

                // ── 頂点変位 ──
                v.vertex.xyz += n0 * d;

                // ── 数値勾配で法線を摂動 ──
                // 揺らぎに追従したスペキュラーハイライトを得るため
                // 接線方向2方向でwobble勾配を計算して法線を補正する
                float  eps = 0.025;
                // 北極に近い頂点では別方向で接線を作る
                float3 up  = abs(n0.y) < 0.9 ? float3(0, 1, 0) : float3(1, 0, 0);
                float3 tU  = normalize(cross(n0, up));
                float3 tV  = cross(n0, tU);  // 既に正規化済み
                float  dU  = wobble(normalize(n0 + tU * eps), t) * _WobbleAmp;
                float  dV  = wobble(normalize(n0 + tV * eps), t) * _WobbleAmp;
                // 変位勾配を法線に加算して正確な揺らぎ法線を得る
                float3 pN  = normalize(n0
                            - tU * ((dU - d) / eps)
                            - tV * ((dV - d) / eps));

                o.pos = UnityObjectToClipPos(v.vertex);
                o.wN  = UnityObjectToWorldNormal(pN);
                o.wP  = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv  = v.uv;
                return o;
            }

            // ── 水中コーストパターン（多層干渉） ──
            float caustic(float2 uv, float t) {
                float2 p = uv * 6.2832;
                float  c = sin(p.x*2.3 + t*1.1) * cos(p.y*1.9 + t*0.8)
                         + sin(p.x*3.7 - t*0.7) * cos(p.y*2.8 + t*1.3)
                         + sin((p.x+p.y)*1.5    + t*0.5) * 0.5;
                return c * 0.33 + 0.5;
            }

            fixed4 frag(v2f i) : SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                float3 N  = normalize(i.wN);
                float3 V  = normalize(UnityWorldSpaceViewDir(i.wP));
                float3 L  = normalize(_WorldSpaceLightPos0.xyz);
                float  nv = saturate(dot(N, V));

                // ── フレネル（水の縁の全反射） ──
                float fresnel = pow(1.0 - nv, _FresnelPow);

                // ── 色（中心=ほぼ透明な淡青、縁=白く輝く） ──
                fixed3 col = lerp(_CoreColor.rgb * 0.6, _RimColor.rgb * _RimStr, fresnel);

                // ── Lambert（やわらかな拡散光） ──
                col *= saturate(dot(N, L)) * 0.28 + 0.72;

                // ── コーストパターン（縁近くのみ） ──
                float caus = caustic(i.uv, _Time.y * _CausticSpeed);
                col += _CoreColor.rgb * caus * _CausticStr * pow(fresnel, 0.7);

                // ── スペキュラー（揺らぎ法線によって光が踊る） ──
                float3 H = normalize(L + V);
                col += _RimColor.rgb * pow(saturate(dot(N,H)), _Shininess) * _SpecStr;

                // ── 二次グロー（泡の輪郭光） ──
                col += 0.12 * pow(saturate(dot(N,H)), 22.0);

                // ── 距離連動グロー（手が近づくと水球が反応して光る） ──
                col += _RimColor.rgb * _ProximityGlow * fresnel * 0.8;
                col += _CoreColor.rgb * _ProximityGlow * (1-fresnel) * 0.15;

                // ── タッチ発光 ──
                col += _EmissionColor.rgb;

                // ── アルファ（中心ほど透明・縁は不透明） ──
                float alpha = lerp(_AlphaCenter, _AlphaRim, pow(fresnel, 0.55));
                alpha = saturate(alpha + _ProximityGlow * 0.12);

                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
    FallBack "Transparent/Diffuse"
}
