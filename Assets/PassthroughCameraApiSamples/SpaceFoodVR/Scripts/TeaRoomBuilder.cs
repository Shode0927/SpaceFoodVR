// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 茶室環境プロシージャル生成

using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// Unityのプリミティブと手続き生成マテリアルで
    /// 簡素な和風茶室空間を構築する。
    /// このスクリプトをシーン内の空のGameObjectにアタッチするだけで動作する。
    /// </summary>
    [ExecuteAlways]
    public class TeaRoomBuilder : MonoBehaviour
    {
        [Header("Room Dimensions")]
        [SerializeField] private float m_width   = 4.5f;   // 横幅（約2.5間）
        [SerializeField] private float m_depth   = 4.0f;   // 奥行
        [SerializeField] private float m_height  = 2.2f;   // 天井高

        [Header("Rebuild")]
        [SerializeField] private bool m_rebuildOnStart = true;

        // ────────── 色定義（和風パレット） ──────────
        // 畳：深い緑みがかった黄
        private static readonly Color c_tatami     = new Color(0.62f, 0.60f, 0.35f);
        // 土壁：薄い黄土色
        private static readonly Color c_wall       = new Color(0.82f, 0.78f, 0.65f);
        // 障子：乳白色
        private static readonly Color c_shoji      = new Color(0.93f, 0.91f, 0.85f);
        // 柱・梁：焦げ茶
        private static readonly Color c_wood       = new Color(0.28f, 0.18f, 0.10f);
        // 天井板：薄い木材色
        private static readonly Color c_ceiling    = new Color(0.72f, 0.62f, 0.45f);
        // 床の間の壁：少し暗めの土色
        private static readonly Color c_tokonoma   = new Color(0.70f, 0.65f, 0.52f);

        private GameObject m_root;

        private void Start()
        {
            if (m_rebuildOnStart) Build();
        }

        [ContextMenu("Rebuild Tea Room")]
        public void Build()
        {
            // 既存を削除
            if (m_root != null) DestroyImmediate(m_root);

            m_root = new GameObject("TeaRoom_Generated");
            m_root.transform.SetParent(transform, false);

            float hw = m_width  * 0.5f;
            float hd = m_depth  * 0.5f;

            // ── 床（畳）──
            CreateQuad("Floor_Tatami", m_root.transform,
                pos: new Vector3(0, 0, 0),
                scale: new Vector3(m_width, 1f, m_depth),
                rot: Quaternion.Euler(90, 0, 0),
                col: c_tatami, metallic: 0f, smooth: 0.1f);

            // 畳の縁（境界線を板で表現）
            float lineW = 0.04f;
            CreateBox("Tatami_Line_Front",  m_root.transform, new Vector3(0, 0.001f,  hd - lineW * 0.5f), new Vector3(m_width, 0.002f, lineW), c_wood);
            CreateBox("Tatami_Line_Back",   m_root.transform, new Vector3(0, 0.001f, -hd + lineW * 0.5f), new Vector3(m_width, 0.002f, lineW), c_wood);
            CreateBox("Tatami_Line_Center", m_root.transform, new Vector3(0, 0.001f,  0),                  new Vector3(m_width, 0.002f, lineW), c_wood);

            // ── 天井 ──
            CreateQuad("Ceiling", m_root.transform,
                pos: new Vector3(0, m_height, 0),
                scale: new Vector3(m_width, 1f, m_depth),
                rot: Quaternion.Euler(-90, 0, 0),
                col: c_ceiling, metallic: 0f, smooth: 0.2f);

            // ── 土壁（奥・左右上部） ──
            // 奥壁
            CreateQuad("Wall_Back", m_root.transform,
                pos: new Vector3(0, m_height * 0.5f, -hd),
                scale: new Vector3(m_width, m_height, 1f),
                rot: Quaternion.identity,
                col: c_wall, metallic: 0f, smooth: 0.05f);

            // 左壁（障子なし部分）
            CreateQuad("Wall_Left", m_root.transform,
                pos: new Vector3(-hw, m_height * 0.5f, 0),
                scale: new Vector3(m_depth, m_height, 1f),
                rot: Quaternion.Euler(0, 90, 0),
                col: c_wall, metallic: 0f, smooth: 0.05f);

            // ── 障子（右側・手前）── 半透明で光を通す雰囲気
            float shojiH = m_height * 0.85f;
            float shojiW = m_depth * 0.6f;
            CreateShoji("Shoji_Right", m_root.transform,
                pos: new Vector3(hw, shojiH * 0.5f, 0),
                width: shojiW, height: shojiH);

            // ── 床の間（奥壁中央に設置） ──
            float tokW = 1.2f;
            float tokH = 1.8f;
            // 床の間の壁
            CreateQuad("Tokonoma_Wall", m_root.transform,
                pos: new Vector3(0, tokH * 0.5f, -hd + 0.01f),
                scale: new Vector3(tokW, tokH, 1f),
                rot: Quaternion.identity,
                col: c_tokonoma, metallic: 0f, smooth: 0.03f);
            // 床の間の床（少し高く）
            CreateBox("Tokonoma_Floor", m_root.transform,
                pos: new Vector3(0, 0.04f, -hd + 0.3f),
                scale: new Vector3(tokW, 0.08f, 0.6f),
                col: c_wood);
            // 床の間の柱（左右）
            float pillarH = tokH;
            CreateBox("Tokonoma_Pillar_L", m_root.transform, new Vector3(-tokW * 0.5f - 0.03f, pillarH * 0.5f, -hd + 0.15f), new Vector3(0.06f, pillarH, 0.06f), c_wood);
            CreateBox("Tokonoma_Pillar_R", m_root.transform, new Vector3( tokW * 0.5f + 0.03f, pillarH * 0.5f, -hd + 0.15f), new Vector3(0.06f, pillarH, 0.06f), c_wood);

            // ── 四隅の柱 ──
            float[] xs = { -hw + 0.04f,  hw - 0.04f };
            float[] zs = { -hd + 0.04f,  hd - 0.04f };
            int pi = 0;
            foreach (float x in xs)
                foreach (float z in zs)
                    CreateBox($"Pillar_{pi++}", m_root.transform, new Vector3(x, m_height * 0.5f, z), new Vector3(0.09f, m_height, 0.09f), c_wood);

            // ── 長押（鴨居・横材）──
            float nageshi = m_height * 0.9f;
            CreateBox("Nageshi_Front", m_root.transform, new Vector3(0,    nageshi, hd - 0.04f), new Vector3(m_width, 0.06f, 0.04f), c_wood);
            CreateBox("Nageshi_Back",  m_root.transform, new Vector3(0,    nageshi, -hd + 0.04f), new Vector3(m_width, 0.06f, 0.04f), c_wood);
            CreateBox("Nageshi_Left",  m_root.transform, new Vector3(-hw + 0.04f, nageshi, 0), new Vector3(0.04f, 0.06f, m_depth), c_wood);
            CreateBox("Nageshi_Right", m_root.transform, new Vector3( hw - 0.04f, nageshi, 0), new Vector3(0.04f, 0.06f, m_depth), c_wood);

            // ── ライティング設定 ──
            SetupLighting();

            Debug.Log("[TeaRoomBuilder] 茶室を生成しました");
        }

        // ── 障子パネル（格子付き半透明） ──
        private void CreateShoji(string goName, Transform parent, Vector3 pos, float width, float height)
        {
            var root = new GameObject(goName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0, -90, 0);

            // 白い半透明の面
            var panel = GameObject.CreatePrimitive(PrimitiveType.Quad);
            panel.name = "ShojiPanel";
            panel.transform.SetParent(root.transform, false);
            panel.transform.localScale = new Vector3(width, height, 1f);
            var mat = CreateMat(c_shoji, 0f, 0.4f);
            // 半透明
            SetTransparent(mat, new Color(c_shoji.r, c_shoji.g, c_shoji.b, 0.65f));
            panel.GetComponent<Renderer>().sharedMaterial = mat;
            if (Application.isPlaying) Destroy(panel.GetComponent<Collider>());

            // 縦桟（3本）
            int vLines = 3;
            for (int i = 0; i <= vLines; i++)
            {
                float x = Mathf.Lerp(-width * 0.5f, width * 0.5f, (float)i / vLines);
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = $"VLine_{i}";
                line.transform.SetParent(root.transform, false);
                line.transform.localPosition = new Vector3(x, 0, 0.01f);
                line.transform.localScale = new Vector3(0.015f, height, 0.015f);
                line.GetComponent<Renderer>().sharedMaterial = CreateMat(c_wood, 0.1f, 0.5f);
                if (Application.isPlaying) Destroy(line.GetComponent<Collider>());
            }
            // 横桟（6本）
            int hLines = 6;
            for (int i = 0; i <= hLines; i++)
            {
                float y = Mathf.Lerp(-height * 0.5f, height * 0.5f, (float)i / hLines);
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                line.name = $"HLine_{i}";
                line.transform.SetParent(root.transform, false);
                line.transform.localPosition = new Vector3(0, y, 0.01f);
                line.transform.localScale = new Vector3(width, 0.015f, 0.015f);
                line.GetComponent<Renderer>().sharedMaterial = CreateMat(c_wood, 0.1f, 0.5f);
                if (Application.isPlaying) Destroy(line.GetComponent<Collider>());
            }
        }

        // ── ライティング ──
        private static void SetupLighting()
        {
            // アンビエントライトを暖色に設定
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.50f, 0.40f);

            // 既存のDirectional Lightをソフトに
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l.type == LightType.Directional)
                {
                    l.color     = new Color(1.0f, 0.95f, 0.80f); // 暖色（障子越しの光）
                    l.intensity = 0.7f;
                    l.transform.rotation = Quaternion.Euler(35f, 60f, 0f);
                    l.shadows   = LightShadows.Soft;
                }
            }
        }

        // ── ヘルパー ──
        private static void CreateQuad(string name, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Color col, float metallic, float smooth)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale    = scale;
            go.transform.localRotation = rot;
            go.GetComponent<Renderer>().sharedMaterial = CreateMat(col, metallic, smooth);
            if (Application.isPlaying) Destroy(go.GetComponent<Collider>());
        }

        private static void CreateBox(string name, Transform parent, Vector3 pos, Vector3 scale, Color col)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale    = scale;
            go.GetComponent<Renderer>().sharedMaterial = CreateMat(col, 0.05f, 0.4f);
        }

        private static Material CreateMat(Color col, float metallic, float smoothness)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = col;
            mat.SetFloat("_Metallic",   metallic);
            mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        private static void SetTransparent(Material mat, Color col)
        {
            mat.color = col;
            mat.SetFloat("_Mode", 3);
            mat.SetInt("_SrcBlend",  (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend",  (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite",    0);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = 3000;
        }
    }
}
