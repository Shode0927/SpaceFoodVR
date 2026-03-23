// 和宙食VR - うどん麺塊シェーダー
// 宇宙空間で浮遊する麺の塊：微細なうねり変形で「生きている」感を演出
// 振幅は小さく（±3mm）、速度は遅く、麺のクリーム色を維持

Shader "SpaceFoodVR/NoodleCluster"
{
    Properties
    {
        // ── 色 ──
        _Color          ("Main Color",         Color)          = (0.97, 0.96, 0.91, 1)
        _SpecColor2     ("Specular Color",     Color)          = (0.5, 0.5, 0.5, 1)
        _Shininess      ("Shininess",          Range(32, 256)) = 80
        _SpecStr        ("Specular Strength",  Range(0, 1))    = 0.18

        // ── 発光（タッチ時） ──
        _EmissionColor  ("Emission (touch)",   Color)          = (0, 0, 0, 1)

        // ── うどんのうねり（宇宙空間の低重力微振動） ──
        _WobbleAmp      ("Wobble Amplitude",   Range(0, 0.020)) = 0.008
        _WobbleSpeed    ("Wobble Speed",       Range(0, 2.0))   = 0.45
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }

        Pass
        {
            Name "NOODLE"
            Cull Back
            ZWrite On
            Blend Off

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _SpecColor2;
            float  _Shininess;
            float  _SpecStr;
            fixed4 _EmissionColor;
            float  _WobbleAmp;
            float  _WobbleSpeed;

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

            // うどんのうねり：空間座標ベースで各麺が個別に蠢く
            // xz 平面方向に変位させることで「麺がくねる」見た目を実現
            float3 noodleWiggle(float3 wpos, float t) {
                // 麺ごとに位相が違うよう空間周波数を使う
                float wx = sin(wpos.z * 12.0 + t * 1.10) * cos(wpos.y * 7.3  - t * 0.83) * 1.0
                         + sin(wpos.y * 9.5  - t * 0.74) * cos(wpos.z * 11.1 + t * 0.61) * 0.7;
                float wy = sin(wpos.x * 8.3  + t * 0.62) * cos(wpos.z * 6.7  - t * 0.91) * 0.5
                         + sin(wpos.z * 10.1 - t * 1.30) * cos(wpos.x * 8.9  + t * 0.55) * 0.4;
                float wz = sin(wpos.x * 11.7 - t * 0.96) * cos(wpos.y * 8.1  + t * 0.79) * 1.0
                         + sin(wpos.y * 7.9  + t * 1.21) * cos(wpos.x * 10.3 - t * 0.68) * 0.7;
                return float3(wx, wy * 0.4, wz) * (1.0 / 1.7); // ±1.0 に正規化
            }

            v2f vert(a2v i) {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                float3 wpos0 = mul(unity_ObjectToWorld, i.vertex).xyz;
                float  t     = _Time.y * _WobbleSpeed;
                float3 disp  = noodleWiggle(wpos0, t) * _WobbleAmp;

                // ワールド空間で変位してからオブジェクト空間に戻す
                float3 wposD  = wpos0 + disp;
                float4 oposD  = mul(unity_WorldToObject, float4(wposD, 1.0));
                i.vertex.xyz  = oposD.xyz;

                // 数値勾配で法線を更新
                float  eps = 0.012;
                float3 n0  = normalize(i.normal);
                float3 up  = abs(n0.y) < 0.9 ? float3(0,1,0) : float3(1,0,0);
                float3 tU  = normalize(cross(n0, up));
                float3 tV  = cross(n0, tU);
                float3 dU  = noodleWiggle(wpos0 + tU * eps, t) * _WobbleAmp;
                float3 dV  = noodleWiggle(wpos0 + tV * eps, t) * _WobbleAmp;
                float3 pN  = normalize(n0
                           - tU * dot(dU - disp, tU) / (eps)
                           - tV * dot(dV - disp, tV) / (eps));

                o.pos = UnityObjectToClipPos(i.vertex);
                o.wN  = UnityObjectToWorldNormal(pN);
                o.wP  = wposD;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 N  = normalize(i.wN);
                float3 V  = normalize(UnityWorldSpaceViewDir(i.wP));
                float3 L  = normalize(_WorldSpaceLightPos0.xyz);

                // Lambertディフューズ
                float nl  = saturate(dot(N, L)) * 0.55 + 0.45; // ambient底上げ
                fixed3 col = _Color.rgb * nl;

                // ブリンスペキュラー（控えめ：茹でうどんの光沢）
                float3 H  = normalize(L + V);
                col += _SpecColor2.rgb * pow(saturate(dot(N, H)), _Shininess) * _SpecStr;

                // タッチ発光
                col += _EmissionColor.rgb;

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    FallBack "Diffuse"
}
