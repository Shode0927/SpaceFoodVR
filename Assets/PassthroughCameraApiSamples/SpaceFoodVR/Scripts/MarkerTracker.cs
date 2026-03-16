// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 型抜きにんじんマーカートラッキング
// パススルーカメラでオレンジ色のマーカーを検出し、3D VRコンテンツを重ねる

using System.Collections;
using Meta.XR;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// パススルーカメラの映像からオレンジ色の型抜きにんじんマーカーを検出し、
    /// 3D VRオブジェクト（宇宙食演出）をマーカー位置に重ねて表示する。
    /// </summary>
    public class MarkerTracker : MonoBehaviour
    {
        [Header("Camera")]
        [SerializeField] private PassthroughCameraAccess m_cameraAccess;

        [Header("VR Overlay")]
        [Tooltip("マーカー検出時に表示する3Dオブジェクト（例：星型にんじんVRモデル）")]
        [SerializeField] private GameObject m_overlayPrefab;
        [Tooltip("マーカーから何メートル上にVRオブジェクトを浮かせるか")]
        [SerializeField] private float m_floatHeight = 0.15f;
        [Tooltip("追従スムーズさ（0=即時, 1=追従しない）")]
        [SerializeField] private float m_smoothing = 0.08f;

        [Header("Color Detection (HSV)")]
        [Tooltip("オレンジ色の色相下限 (0-1, 例: 0.03 = ~11度)")]
        [SerializeField, Range(0f, 1f)] private float m_hueMin = 0.03f;
        [Tooltip("オレンジ色の色相上限 (0-1, 例: 0.10 = ~36度)")]
        [SerializeField, Range(0f, 1f)] private float m_hueMax = 0.10f;
        [Tooltip("彩度下限")]
        [SerializeField, Range(0f, 1f)] private float m_satMin = 0.55f;
        [Tooltip("明度下限")]
        [SerializeField, Range(0f, 1f)] private float m_valMin = 0.25f;
        [Tooltip("マーカーと判定する最小ピクセル割合 (0-1)")]
        [SerializeField, Range(0f, 0.05f)] private float m_minBlobRatio = 0.002f;

        [Header("Debug")]
        [SerializeField] private bool m_showDebugLog = false;

        // 検出状態
        private bool m_markerFound;
        private Vector2 m_markerViewportPos;   // ビューポート座標 (0-1)
        private Vector3 m_overlayWorldPos;
        private float m_estimatedDepth = 0.4f; // 初期推定距離(m)

        // VRオーバーレイ実体
        private GameObject m_overlayInstance;

        // カメラテクスチャのピクセルバッファ（サンプリング用）
        private Texture2D m_readbackTex;
        private int m_sampleStep = 8; // 解析時のピクセルスキップ数（パフォーマンス用）

        // スムージング用
        private Vector3 m_smoothedPos;
        private bool m_posInitialized;

        /// <summary>SpaceFoodManager から自動セットするための公開メソッド</summary>
        public void SetCameraAccess(PassthroughCameraAccess access)
        {
            m_cameraAccess = access;
        }

        private IEnumerator Start()
        {
            // Inspector 未設定の場合はシーン内から自動検索
            if (m_cameraAccess == null)
                m_cameraAccess = FindFirstObjectByType<PassthroughCameraAccess>();

            if (m_cameraAccess == null)
            {
                Debug.LogError("[MarkerTracker] PassthroughCameraAccess が見つかりません");
                enabled = false;
                yield break;
            }

            // カメラが起動するまで待機
            while (!m_cameraAccess.IsPlaying)
                yield return null;

            // オーバーレイのインスタンスを非表示で生成
            if (m_overlayPrefab != null)
            {
                m_overlayInstance = Instantiate(m_overlayPrefab);
                m_overlayInstance.SetActive(false);
            }

            Debug.Log("[MarkerTracker] カメラ起動完了。マーカー検出を開始します。");
            StartCoroutine(DetectMarkerLoop());
        }

        /// <summary>
        /// 毎フレームではなくインターバルで検出（パフォーマンス最適化）
        /// </summary>
        private IEnumerator DetectMarkerLoop()
        {
            while (true)
            {
                yield return null; // 1フレーム待つ

                if (!m_cameraAccess.IsPlaying) continue;

                var tex = m_cameraAccess.GetTexture();
                if (tex == null) continue;

                DetectOrangeMarker(tex);
                UpdateOverlay();
            }
        }

        private void DetectOrangeMarker(Texture tex)
        {
            // Texture2Dに変換してピクセル読み取り
            if (m_readbackTex == null || m_readbackTex.width != tex.width || m_readbackTex.height != tex.height)
            {
                m_readbackTex = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
            }

            RenderTexture rt = RenderTexture.GetTemporary(tex.width, tex.height, 0);
            Graphics.Blit(tex, rt);
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            m_readbackTex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
            m_readbackTex.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var pixels = m_readbackTex.GetPixels32();
            int w = m_readbackTex.width;
            int h = m_readbackTex.height;

            long sumX = 0, sumY = 0, count = 0;

            for (int y = 0; y < h; y += m_sampleStep)
            {
                for (int x = 0; x < w; x += m_sampleStep)
                {
                    var c = pixels[y * w + x];
                    Color.RGBToHSV(new Color(c.r / 255f, c.g / 255f, c.b / 255f), out float hue, out float sat, out float val);

                    if (hue >= m_hueMin && hue <= m_hueMax && sat >= m_satMin && val >= m_valMin)
                    {
                        sumX += x;
                        sumY += y;
                        count++;
                    }
                }
            }

            int sampledTotal = (w / m_sampleStep) * (h / m_sampleStep);
            float blobRatio = (float)count / sampledTotal;

            if (count > 0 && blobRatio >= m_minBlobRatio)
            {
                float cx = (float)(sumX / count) / w;
                float cy = (float)(sumY / count) / h;
                m_markerViewportPos = new Vector2(cx, cy);
                m_markerFound = true;

                if (m_showDebugLog)
                    Debug.Log($"[MarkerTracker] マーカー検出: viewport=({cx:F3},{cy:F3}), ratio={blobRatio:F4}");
            }
            else
            {
                m_markerFound = false;
            }
        }

        private void UpdateOverlay()
        {
            if (m_overlayInstance == null) return;

            if (!m_markerFound)
            {
                m_overlayInstance.SetActive(false);
                m_posInitialized = false;
                return;
            }

            // ビューポート座標 → ワールド空間のレイ
            var ray = m_cameraAccess.ViewportPointToRay(m_markerViewportPos);

            // 推定深度でワールド位置を計算
            Vector3 markerWorldPos = ray.origin + ray.direction * m_estimatedDepth;
            // マーカーの上に浮かせる（宇宙食が浮遊しているイメージ）
            Vector3 targetPos = markerWorldPos + Vector3.up * m_floatHeight;

            // スムージング適用
            if (!m_posInitialized)
            {
                m_smoothedPos = targetPos;
                m_posInitialized = true;
            }
            else
            {
                m_smoothedPos = Vector3.Lerp(m_smoothedPos, targetPos, 1f - m_smoothing);
            }

            m_overlayInstance.transform.position = m_smoothedPos;

            // カメラに向かせる
            var cameraPose = m_cameraAccess.GetCameraPose();
            var lookDir = m_smoothedPos - cameraPose.position;
            if (lookDir.sqrMagnitude > 0.001f)
                m_overlayInstance.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);

            m_overlayInstance.SetActive(true);
        }

        private void OnDestroy()
        {
            if (m_overlayInstance != null)
                Destroy(m_overlayInstance);
            if (m_readbackTex != null)
                Destroy(m_readbackTex);
        }

        // エディタギズモ（デバッグ可視化）
        private void OnDrawGizmosSelected()
        {
            if (!m_markerFound) return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(m_smoothedPos, 0.05f);
        }
    }
}
