// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 浮遊するだし汁の雫（琥珀色の球）

using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public class DashiDrop : MonoBehaviour
    {
        [Header("Drift Physics")]
        [Tooltip("ドリフト力（小さいほど静か）")]
        [SerializeField] private float m_driftForce = 0.030f;
        [Tooltip("ノイズ変化速度")]
        [SerializeField] private float m_driftSpeed = 0.10f;
        [Tooltip("空気抵抗")]
        [SerializeField] private float m_drag = 4.5f;
        [Tooltip("最大速度 (m/s)")]
        [SerializeField] private float m_maxSpeed = 0.14f;
        [Tooltip("境界半径 (m)")]
        [SerializeField] private float m_boundaryRadius = 0.50f;

        [Header("Hand Interaction")]
        [SerializeField] private float m_touchRadius = 0.04f;
        [Tooltip("押し出し力")]
        [SerializeField] private float m_pushForce = 0.24f;
        [SerializeField] private float m_touchCooldown = 0.35f;

        [Header("Visual Effects")]
        [SerializeField] private Renderer m_renderer;
        [SerializeField] private float m_touchEmission = 2.0f;
        [SerializeField] private float m_emissionFade = 3.5f;

        [Header("Proximity Glow (Meta Cookie paper: distance → visual intensity)")]
        [Tooltip("この距離以内に指が入るとグローが始まる (m)")]
        [SerializeField] private float m_proximityGlowRadius = 0.25f;
        [Tooltip("グローの追従速度")]
        [SerializeField] private float m_proximityGlowSpeed = 7f;

        // ── 内部状態 ──
        private Rigidbody m_rb;
        private Vector3   m_spawnPos;              // スポーン位置（境界の中心）
        private float     m_touchCooldownTimer;
        private float     m_currentEmission;
        private float     m_proximityGlowTarget;   // 今フレームの目標値（毎フレームリセット）
        private float     m_currentProximityGlow;  // 平滑化後の現在値
        private MaterialPropertyBlock m_mpb;
        private static readonly int s_emissionColor  = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_proximityGlow  = Shader.PropertyToID("_ProximityGlow");

        // だし汁のグロー色：琥珀色
        private static readonly Color s_touchGlowColor = new Color(0.9f, 0.62f, 0.18f);

        // Perlinノイズのオフセット（雫ごとにランダム化して非同期に動かす）
        private float m_noiseOffsetX;
        private float m_noiseOffsetY;
        private float m_noiseOffsetZ;

        private void Awake()
        {
            m_rb = GetComponent<Rigidbody>();
            m_rb.useGravity     = false;
            m_rb.linearDamping  = m_drag;
            m_rb.angularDamping = 5f;
            m_rb.interpolation  = RigidbodyInterpolation.Interpolate; // カクつき除去

            // 雫ごとに異なるノイズ位相
            m_noiseOffsetX = Random.Range(0f, 100f);
            m_noiseOffsetY = Random.Range(0f, 100f);
            m_noiseOffsetZ = Random.Range(0f, 100f);

            if (m_renderer == null)
                m_renderer = GetComponent<Renderer>();

            m_mpb = new MaterialPropertyBlock();
            ApplyDashiMaterial();
        }

        /// <summary>
        /// スポーン位置（境界中心）を外部から設定する。
        /// UdonBowl が生成直後に呼び出す。
        /// </summary>
        public void SetRestPosition(Vector3 pos)
        {
            m_spawnPos = pos;
            transform.position = pos;
        }

        private void FixedUpdate()
        {
            ApplyPerlinDrift();
            ApplyBoundaryForce();

            // 速度上限
            if (m_rb.linearVelocity.magnitude > m_maxSpeed)
                m_rb.linearVelocity = m_rb.linearVelocity.normalized * m_maxSpeed;
        }

        private void Update()
        {
            UpdateEmission();
            UpdateProximityGlow();
            m_touchCooldownTimer -= Time.deltaTime;

            // 次フレームのためにリセット（UdonBowl が毎フレーム上書きする）
            m_proximityGlowTarget = 0f;
        }

        /// <summary>
        /// Perlin ノイズによる有機的なドリフト。
        /// 3軸それぞれ独立したノイズで「意思があるように漂う」動きを作る。
        /// </summary>
        private void ApplyPerlinDrift()
        {
            float t  = Time.time * m_driftSpeed;
            float nx = (Mathf.PerlinNoise(t,          m_noiseOffsetX) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(t + 31.7f,  m_noiseOffsetY) - 0.5f) * 2f;
            float nz = (Mathf.PerlinNoise(t + 67.3f,  m_noiseOffsetZ) - 0.5f) * 2f;

            m_rb.AddForce(new Vector3(nx, ny, nz) * m_driftForce, ForceMode.Acceleration);
        }

        /// <summary>
        /// スポーン位置から遠ざかりすぎたら、やさしく中心方向に押し戻す。
        /// （急に引き戻す力ではなく、空気の流れのようなソフトな力）
        /// </summary>
        private void ApplyBoundaryForce()
        {
            Vector3 toCenter = m_spawnPos - m_rb.position;
            float dist = toCenter.magnitude;
            if (dist > m_boundaryRadius * 0.5f)
            {
                // 境界半径に近づくほど強くなる（二乗でスムーズに）
                float t = Mathf.Clamp01((dist - m_boundaryRadius * 0.5f) / (m_boundaryRadius * 0.5f));
                m_rb.AddForce(toCenter.normalized * t * t * 0.4f, ForceMode.Acceleration);
            }
        }

        /// <summary>
        /// UdonBowl から毎フレーム各指先位置を報告。
        /// Meta Cookie 論文の「距離→強度制御」原理：近いほど視覚強度が高まる。
        /// </summary>
        public void ReportFingerProximity(Vector3 fingerTip)
        {
            float dist = Vector3.Distance(fingerTip, transform.position);
            float t    = 1f - Mathf.Clamp01(dist / m_proximityGlowRadius);
            float glow = t * t; // 二乗カーブ：距離ゼロで最大、遠ざかるほど急速に減衰
            if (glow > m_proximityGlowTarget)
                m_proximityGlowTarget = glow;
        }

        /// <summary>
        /// 指先が触れたらインパルスでそっと弾き、琥珀色のエミッションを発光させる。
        /// クールダウン中は再作動しない。
        /// </summary>
        public void TryInteract(Vector3 fingerTip, Vector3 fingerVelocity)
        {
            if (m_touchCooldownTimer > 0f) return;

            float dist = Vector3.Distance(fingerTip, transform.position);
            if (dist > m_touchRadius) return;

            Vector3 awayDir = (transform.position - fingerTip).normalized;
            // 指の速度が速い場合のみ速度成分を加える
            float fingerSpeed = fingerVelocity.magnitude;
            Vector3 pushDir = fingerSpeed > 0.3f
                ? (awayDir + fingerVelocity.normalized * 0.4f).normalized
                : awayDir;

            m_rb.AddForce(pushDir * m_pushForce, ForceMode.Impulse);
            m_touchCooldownTimer = m_touchCooldown;
            m_currentEmission    = m_touchEmission;
        }

        private void UpdateEmission()
        {
            if (m_renderer == null) return;

            m_currentEmission = Mathf.Lerp(m_currentEmission, 0f, Time.deltaTime * m_emissionFade);

            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetColor(s_emissionColor, s_touchGlowColor * m_currentEmission);
            m_renderer.SetPropertyBlock(m_mpb);
        }

        private void UpdateProximityGlow()
        {
            if (m_renderer == null) return;

            // 目標値へスムーズに追従（論文の「距離→強度」を滑らかに表示）
            m_currentProximityGlow = Mathf.Lerp(
                m_currentProximityGlow, m_proximityGlowTarget,
                Time.deltaTime * m_proximityGlowSpeed);

            // WaterSphereシェーダーの _ProximityGlow プロパティに直接セット
            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetFloat(s_proximityGlow, m_currentProximityGlow);
            m_renderer.SetPropertyBlock(m_mpb);
        }

        /// <summary>
        /// だし汁雫用マテリアルをランタイムで生成・適用する。
        /// WaterSphereシェーダーを琥珀色にカスタマイズした光沢液体マテリアル。
        /// </summary>
        private void ApplyDashiMaterial()
        {
            if (m_renderer == null) return;

            // WaterSphereシェーダーを優先。なければStandardにフォールバック
            var shader = Shader.Find("SpaceFoodVR/WaterSphere");
            bool useWaterShader = shader != null;
            if (!useWaterShader)
                shader = Shader.Find("Standard");
            if (shader == null) return;

            var mat = new Material(shader) { name = "DashiDrop_Runtime" };

            if (useWaterShader)
            {
                // WaterSphereシェーダーのプロパティを琥珀色に設定
                mat.SetColor("_RimColor",   new Color(1.0f, 0.82f, 0.30f, 1f)); // 金色のリム
                mat.SetColor("_CoreColor",  new Color(0.72f, 0.38f, 0.06f, 1f)); // 琥珀のコア
                mat.SetFloat("_FresnelPow", 2.2f);
                mat.SetFloat("_RimStr",     3.2f);
                mat.SetFloat("_Shininess",  600f);   // 液体の高光沢
                mat.SetFloat("_SpecStr",    3.0f);
                mat.SetFloat("_CausticStr", 0.08f);  // 雫は小さいので弱め
                mat.SetFloat("_CausticSpeed", 1.5f);
                mat.SetFloat("_AlphaCenter", 0.10f);
                mat.SetFloat("_AlphaRim",    0.90f);
                mat.SetFloat("_WobbleAmp",   0.020f);
                mat.SetFloat("_WobbleSpeed", 0.80f);
                mat.SetFloat("_ProximityGlow", 0f);
                mat.SetColor("_EmissionColor", Color.black);
            }
            else
            {
                // Standardシェーダーフォールバック（琥珀色半透明）
                mat.color = new Color(0.85f, 0.58f, 0.18f, 0.65f);
                mat.SetFloat("_Mode",    3);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite",   0);
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.SetFloat("_Metallic",   0f);
                mat.SetFloat("_Glossiness", 0.95f);
                mat.EnableKeyword("_EMISSION");
                mat.renderQueue = 3000;
            }

            m_renderer.material = mat;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.85f, 0.58f, 0.18f, 0.2f);
            Gizmos.DrawWireSphere(m_spawnPos, m_boundaryRadius);
        }
    }
}
