// 和宙食VR - 局所パススルーシェーダー (v3)
//
// 【変更内容】
//   水平線以下の全面パススルーから、前方中央の矩形ウィンドウのみパススルーに変更。
//   球面ローカル方向（localDir）の Y/X 成分で 2D ウィンドウを定義し、
//   ウィンドウ内 = alpha=0（パススルー）、外 = alpha=1（VR空間）とする。
//
// 【座標系】
//   localDir.y : 仰角 (-1=真下, 0=水平, +1=真上)
//   localDir.x : 左右 (-1=左,  0=正面, +1=右)
//
// 【デフォルト設定の意味】
//   _WindowCenterY = -0.20  → ウィンドウ中心は水平より20°下（テーブル方向）
//   _WindowCenterX =  0.00  → 左右は正面中央
//   _WindowHalfY   =  0.22  → 縦方向の半径
//   _WindowHalfX   =  0.30  → 横方向の半径
//   _EdgeSoftness  =  0.06  → エッジのソフトネス

Shader "SpaceFoodVR/LocalPassthrough"
{
    Properties
    {
        // ── 宇宙空間の色 ──
        _SpaceColor     ("Space Color (top)",       Color)          = (0.03, 0.02, 0.08, 1)
        _HorizonColor   ("Horizon Color (edge)",    Color)          = (0.08, 0.05, 0.18, 1)

        // ── パススルーウィンドウ設定 ──
        [Header(Passthrough Window)]
        _WindowCenterY  ("Window Center Y",         Range(-1, 0.5)) = -0.20
        _WindowCenterX  ("Window Center X",         Range(-1, 1))   =  0.00
        _WindowHalfY    ("Window Half Height",      Range(0, 1))    =  0.22
        _WindowHalfX    ("Window Half Width",       Range(0, 1))    =  0.30
        _EdgeSoftness   ("Edge Softness",           Range(0, 0.3))  =  0.06

        // ── 星のきらめき（プロシージャル） ──
        [Header(Stars)]
        _StarDensity    ("Star Density",            Range(0, 200))  = 80
        _StarBrightness ("Star Brightness",         Range(0, 3))    = 1.4
        _StarSpeed      ("Twinkle Speed",           Range(0, 2))    = 0.5

        // ── 全体の不透明度スケール（フェードイン用） ──
        _GlobalAlpha    ("Global Alpha",            Range(0, 1))    = 1.0
    }

    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 100

        Pass
        {
            Name "VR_DOME"
            Cull Front          // 反転球の内側面を描画
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex   vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4  _SpaceColor;
            fixed4  _HorizonColor;
            float   _WindowCenterY;
            float   _WindowCenterX;
            float   _WindowHalfY;
            float   _WindowHalfX;
            float   _EdgeSoftness;
            float   _StarDensity;
            float   _StarBrightness;
            float   _StarSpeed;
            float   _GlobalAlpha;
            // カメラ姿勢（ウィンドウ追従用）
            float3  _CamForward;
            float3  _CamUp;
            float3  _CamRight;

            struct a2v
            {
                float4 vertex   : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float3 localDir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(a2v v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos      = UnityObjectToClipPos(v.vertex);
                o.localDir = normalize(v.vertex.xyz);
                return o;
            }

            // ── プロシージャル星生成 ──
            float stars(float3 dir, float t)
            {
                float3 d    = dir * _StarDensity;
                float3 cell = floor(d);

                float3 h = float3(
                    dot(cell, float3(127.1, 311.7,  74.3)),
                    dot(cell, float3(269.5, 183.3, 246.1)),
                    dot(cell, float3(113.5, 271.9, 124.6))
                );
                float3 rnd = frac(sin(h) * 43758.5453);

                float brightness = step(0.93, rnd.x);
                float twinkle    = 0.7 + 0.3 * sin(t * _StarSpeed + rnd.y * 6.2832);

                float2 center = frac(d.xy) - float2(rnd.y, rnd.z);
                float  dist   = length(center);
                float  core   = smoothstep(0.12, 0.0, dist);

                return brightness * core * twinkle * _StarBrightness;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);

                // localDir（球面ワールド方向）をカメラ相対座標に変換
                // dot積でカメラの各軸への投影量を得る
                float3 dir   = i.localDir;
                float camZ   = dot(dir, _CamForward); // 正面方向成分（正=前）
                float elevY  = dot(dir, _CamUp);      // カメラ上下方向成分
                float horizX = dot(dir, _CamRight);   // カメラ左右方向成分

                // ── 2D ウィンドウマスク ──
                // ウィンドウ中心からの距離を各軸で正規化 (0=中心, 1=エッジ)
                float dy = abs(elevY  - _WindowCenterY) / max(_WindowHalfY, 0.001);
                float dx = abs(horizX - _WindowCenterX) / max(_WindowHalfX, 0.001);

                // 各軸のエッジフェード (0=内側, 1=外側)
                float edgeNorm = _EdgeSoftness / max(_WindowHalfY, 0.001); // Y基準でnorm
                float maskY = smoothstep(1.0 - edgeNorm, 1.0 + edgeNorm, dy);
                float edgeNormX = _EdgeSoftness / max(_WindowHalfX, 0.001);
                float maskX = smoothstep(1.0 - edgeNormX, 1.0 + edgeNormX, dx);

                // 後ろ向き（camZ < 0）はウィンドウを開かない
                float backFace = 1.0 - saturate(camZ * 9999.0); // camZ<=0 → 1, >0 → 0

                // ウィンドウ外マスク: どちらかが外側なら VR、後ろ側も VR
                float vrAlpha = max(max(maskY, maskX), backFace);

                // ── 宇宙空間の色 ──
                // ウィンドウ周辺（境界付近）にホライズンカラーを乗せる
                float horizonFactor = 1.0 - smoothstep(0.0, 0.4, vrAlpha);
                fixed3 spaceCol = lerp(_SpaceColor.rgb, _HorizonColor.rgb, horizonFactor * horizonFactor);

                // ── 星（VRゾーンのみ） ──
                float starVal = stars(i.localDir, _Time.y) * vrAlpha;
                spaceCol += starVal;

                float finalAlpha = vrAlpha * _GlobalAlpha;
                return fixed4(spaceCol, finalAlpha);
            }
            ENDCG
        }
    }

    FallBack Off
}
