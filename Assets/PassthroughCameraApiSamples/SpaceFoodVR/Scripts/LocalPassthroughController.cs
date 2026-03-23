// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 局所パススルーコントローラー
//
// 「手元だけパススルー（現実空間）、上方は宇宙VR空間」を実現する。
//
// 仕組み:
//   1. OVRPassthroughLayer を Underlay モードに設定
//      → 完全に透明な箇所から現実世界が透けて見える
//   2. CenterEyeAnchor カメラの背景を透明クリアに変更
//      → 何も描画されない領域でパススルーが見える
//   3. 巨大な反転球（VRドーム）を生成し LocalPassthrough シェーダーを適用
//      → 下部（テーブル/手元） = alpha=0 → パススルー
//         上部（宇宙空間）    = alpha=1 → VR
//         境界              = smoothstep でソフトにブレンド
//
// セットアップ:
//   ・このスクリプトを OVRCameraRig（または任意のGameObject）にアタッチ
//   ・OVRPassthroughLayer は自動で検索する（シーンに存在すること）
//   ・またはメニュー「SpaceFoodVR > Add Local Passthrough」で自動配置

using System.Collections;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    [DisallowMultipleComponent]
    public class LocalPassthroughController : MonoBehaviour
    {
        // ─────────────────────────────────────────────────
        // Inspector パラメータ
        // ─────────────────────────────────────────────────

        [Header("パススルーウィンドウ (前方中央の矩形領域)")]
        [Tooltip("ウィンドウ中心の仰角。-0.20 = 水平より20°下（テーブル方向）。")]
        [SerializeField, Range(-1f, 0.5f)] private float m_windowCenterY = -0.20f;

        [Tooltip("ウィンドウ中心の左右。0 = 正面中央。")]
        [SerializeField, Range(-1f, 1f)]   private float m_windowCenterX = 0.00f;

        [Tooltip("ウィンドウの縦方向の半径。")]
        [SerializeField, Range(0f, 1f)]    private float m_windowHalfY   = 0.22f;

        [Tooltip("ウィンドウの横方向の半径。")]
        [SerializeField, Range(0f, 1f)]    private float m_windowHalfX   = 0.30f;

        [Tooltip("ウィンドウエッジのソフトネス（ぼかし量）。")]
        [SerializeField, Range(0f, 0.3f)]  private float m_edgeSoftness  = 0.06f;

        [Header("VR ドーム")]
        [Tooltip("ドーム球体の半径（十分大きい値を推奨）")]
        [SerializeField] private float m_domeRadius = 80f;

        [Tooltip("宇宙空間の背景色（上部）")]
        [SerializeField] private Color m_spaceColor = new Color(0.03f, 0.02f, 0.08f, 1f);

        [Tooltip("地平線付近の色（境界の少し上）")]
        [SerializeField] private Color m_horizonColor = new Color(0.08f, 0.05f, 0.18f, 1f);

        [Header("フェードイン")]
        [Tooltip("体験開始時にVRドームをフェードインする時間（秒）。0で即表示。")]
        [SerializeField] private float m_fadeInDuration = 2.0f;

        [Header("星")]
        [SerializeField, Range(0, 200)] private float m_starDensity   = 80f;
        [SerializeField, Range(0, 3)]   private float m_starBrightness = 1.4f;
        [SerializeField, Range(0, 2)]   private float m_starSpeed      = 0.5f;

        // ─────────────────────────────────────────────────
        // 内部状態
        // ─────────────────────────────────────────────────

        private OVRPassthroughLayer m_passthroughLayer;
        private GameObject          m_domeSphere;
        private Material            m_domeMaterial;
        private Camera              m_centerEyeCamera;

        // ─────────────────────────────────────────────────
        // ライフサイクル
        // ─────────────────────────────────────────────────

        private IEnumerator Start()
        {
            // OVRPassthroughLayer を自動検索
            m_passthroughLayer = FindFirstObjectByType<OVRPassthroughLayer>();
            if (m_passthroughLayer == null)
            {
                // フォールバック: 自分自身にコンポーネントを追加
                m_passthroughLayer = gameObject.AddComponent<OVRPassthroughLayer>();
                Debug.LogWarning("[LocalPassthrough] OVRPassthroughLayer をシーンで見つけられなかったため、自動追加しました。");
            }

            // 1フレーム待ってからカメラ参照を取得（OVRCameraRig初期化後）
            yield return null;

            SetupPassthroughLayer();
            SetupCamera();
            CreateVRDome();

            // フェードイン
            if (m_fadeInDuration > 0f)
                yield return FadeInDome();
        }

        private void Update()
        {
            // Inspector の変更をリアルタイムにシェーダーへ反映
            if (m_domeMaterial != null)
            {
                m_domeMaterial.SetFloat("_WindowCenterY",   m_windowCenterY);
                m_domeMaterial.SetFloat("_WindowCenterX",   m_windowCenterX);
                m_domeMaterial.SetFloat("_WindowHalfY",     m_windowHalfY);
                m_domeMaterial.SetFloat("_WindowHalfX",     m_windowHalfX);
                m_domeMaterial.SetFloat("_EdgeSoftness",    m_edgeSoftness);
                m_domeMaterial.SetColor("_SpaceColor",      m_spaceColor);
                m_domeMaterial.SetColor("_HorizonColor",    m_horizonColor);
                m_domeMaterial.SetFloat("_StarDensity",     m_starDensity);
                m_domeMaterial.SetFloat("_StarBrightness",  m_starBrightness);
                m_domeMaterial.SetFloat("_StarSpeed",       m_starSpeed);

                // カメラの向きをシェーダーに渡す（ウィンドウを視線に追従させる）
                if (m_centerEyeCamera != null)
                {
                    m_domeMaterial.SetVector("_CamForward", m_centerEyeCamera.transform.forward);
                    m_domeMaterial.SetVector("_CamUp",      m_centerEyeCamera.transform.up);
                    m_domeMaterial.SetVector("_CamRight",   m_centerEyeCamera.transform.right);
                }
            }

            // ドームをカメラ原点に追従させる（ユーザーが動いても宇宙が付いてくる）
            if (m_domeSphere != null && m_centerEyeCamera != null)
            {
                Vector3 camPos = m_centerEyeCamera.transform.position;
                // XZ は追従、Y は固定（境界を地面基準のY座標で固定するため）
                m_domeSphere.transform.position = new Vector3(camPos.x, 0f, camPos.z);
            }
        }

        private void OnDestroy()
        {
            if (m_domeSphere  != null) Destroy(m_domeSphere);
            if (m_domeMaterial != null) Destroy(m_domeMaterial);

            // カメラ設定を元に戻す
            if (m_centerEyeCamera != null)
            {
                m_centerEyeCamera.clearFlags       = CameraClearFlags.Skybox;
                m_centerEyeCamera.backgroundColor  = Color.black;
            }
        }

        // ─────────────────────────────────────────────────
        // セットアップ
        // ─────────────────────────────────────────────────

        /// <summary>OVRPassthroughLayer を Underlay モードに設定する</summary>
        private void SetupPassthroughLayer()
        {
#pragma warning disable CS0618 // overlayType は Meta XR SDK で deprecated だが現行バージョンでは有効
            m_passthroughLayer.overlayType = OVROverlay.OverlayType.Underlay;
#pragma warning restore CS0618
            m_passthroughLayer.hidden = false;

            Debug.Log("[LocalPassthrough] OVRPassthroughLayer を Underlay に設定しました。");
        }

        /// <summary>
        /// CenterEyeAnchor カメラの背景を透明クリアにする。
        /// OVRPassthroughLayer Underlay は、カメラが透明色でクリアした領域に現実映像を合成する。
        /// </summary>
        private void SetupCamera()
        {
            // OVRCameraRig の CenterEyeAnchor カメラを探す
            m_centerEyeCamera = Camera.main;

            // Camera.main が見つからない場合は全カメラから探す
            if (m_centerEyeCamera == null)
            {
                foreach (var cam in Camera.allCameras)
                {
                    if (cam.gameObject.name.Contains("CenterEye") ||
                        cam.gameObject.name.Contains("Main"))
                    {
                        m_centerEyeCamera = cam;
                        break;
                    }
                }
            }

            if (m_centerEyeCamera != null)
            {
                m_centerEyeCamera.clearFlags      = CameraClearFlags.SolidColor;
                m_centerEyeCamera.backgroundColor = new Color(0f, 0f, 0f, 0f); // 完全透明
                // HDR有効だとフレームバッファのアルファが保持されずパススルーが全面に出るため無効化
                m_centerEyeCamera.allowHDR        = false;
                m_centerEyeCamera.allowMSAA       = false;
                Debug.Log($"[LocalPassthrough] Camera '{m_centerEyeCamera.name}' を透明クリアに設定しました。");
            }
            else
            {
                Debug.LogWarning("[LocalPassthrough] メインカメラが見つかりません。手動で Camera.clearFlags = SolidColor / backgroundColor = (0,0,0,0) を設定してください。");
            }
        }

        /// <summary>VRドーム球体を生成してシェーダーを適用する</summary>
        private void CreateVRDome()
        {
            // シェーダーを検索
            var shader = Shader.Find("SpaceFoodVR/LocalPassthrough");
            if (shader == null)
            {
                Debug.LogError("[LocalPassthrough] Shader 'SpaceFoodVR/LocalPassthrough' が見つかりません！" +
                               " Shaders/LocalPassthrough.shader がプロジェクトに含まれているか確認してください。");
                return;
            }

            // 球体を生成（Cull Front で内側から見えるようにする）
            m_domeSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            m_domeSphere.name = "[VR_Dome]";
            m_domeSphere.transform.position   = Vector3.zero;
            m_domeSphere.transform.localScale  = Vector3.one * m_domeRadius;

            // Collider 除去（物理干渉防止）
            Destroy(m_domeSphere.GetComponent<SphereCollider>());

            // マテリアル設定
            m_domeMaterial = new Material(shader) { name = "VRDomeMat" };
            ApplyMaterialParams();
            m_domeMaterial.SetFloat("_GlobalAlpha", m_fadeInDuration > 0f ? 0f : 1f);

            m_domeSphere.GetComponent<Renderer>().material       = m_domeMaterial;
            m_domeSphere.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            m_domeSphere.GetComponent<Renderer>().receiveShadows  = false;

            Debug.Log($"[LocalPassthrough] VRドーム生成完了 (半径={m_domeRadius}m, ウィンドウ中心=({m_windowCenterX},{m_windowCenterY}), サイズ={m_windowHalfX}x{m_windowHalfY})");
        }

        private void ApplyMaterialParams()
        {
            if (m_domeMaterial == null) return;
            m_domeMaterial.SetFloat("_WindowCenterY",   m_windowCenterY);
            m_domeMaterial.SetFloat("_WindowCenterX",   m_windowCenterX);
            m_domeMaterial.SetFloat("_WindowHalfY",     m_windowHalfY);
            m_domeMaterial.SetFloat("_WindowHalfX",     m_windowHalfX);
            m_domeMaterial.SetFloat("_EdgeSoftness",    m_edgeSoftness);
            m_domeMaterial.SetColor("_SpaceColor",      m_spaceColor);
            m_domeMaterial.SetColor("_HorizonColor",    m_horizonColor);
            m_domeMaterial.SetFloat("_StarDensity",     m_starDensity);
            m_domeMaterial.SetFloat("_StarBrightness",  m_starBrightness);
            m_domeMaterial.SetFloat("_StarSpeed",       m_starSpeed);
        }

        // ─────────────────────────────────────────────────
        // フェードイン
        // ─────────────────────────────────────────────────

        private IEnumerator FadeInDome()
        {
            float elapsed = 0f;
            while (elapsed < m_fadeInDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / m_fadeInDuration);
                // easeInQuad でゆっくり始まりスムーズに
                m_domeMaterial.SetFloat("_GlobalAlpha", t * t);
                yield return null;
            }
            m_domeMaterial.SetFloat("_GlobalAlpha", 1f);
        }

        // ─────────────────────────────────────────────────
        // 公開 API（SpaceFoodManager 等から呼び出し可能）
        // ─────────────────────────────────────────────────

        /// <summary>パススルーウィンドウのサイズ・位置を実行時に変更する</summary>
        public void SetWindow(float centerY, float centerX, float halfY, float halfX)
        {
            m_windowCenterY = centerY;
            m_windowCenterX = centerX;
            m_windowHalfY   = halfY;
            m_windowHalfX   = halfX;
        }

        /// <summary>VRドームをフェードアウト→イン（シーン切り替え時など）</summary>
        public IEnumerator FadeOutIn(float duration = 1.0f)
        {
            // フェードアウト
            float half = duration * 0.5f;
            float elapsed = 0f;
            while (elapsed < half)
            {
                elapsed += Time.deltaTime;
                m_domeMaterial.SetFloat("_GlobalAlpha", 1f - Mathf.Clamp01(elapsed / half));
                yield return null;
            }
            yield return null;
            // フェードイン
            elapsed = 0f;
            while (elapsed < half)
            {
                elapsed += Time.deltaTime;
                m_domeMaterial.SetFloat("_GlobalAlpha", Mathf.Clamp01(elapsed / half));
                yield return null;
            }
            m_domeMaterial.SetFloat("_GlobalAlpha", 1f);
        }
    }
}
