// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 浮遊する水の球体

using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public class WaterSphere : MonoBehaviour
    {
        [Header("Drift Physics")]
        [Tooltip("ドリフト力（小さいほど静か）")]
        [SerializeField] private float m_driftForce = 0.032f;
        [Tooltip("ノイズ変化速度")]
        [SerializeField] private float m_driftSpeed = 0.09f;
        [Tooltip("空気抵抗")]
        [SerializeField] private float m_drag = 4.0f;
        [Tooltip("最大速度 (m/s)")]
        [SerializeField] private float m_maxSpeed = 0.10f;
        [Tooltip("境界半径 (m)")]
        [SerializeField] private float m_boundaryRadius = 0.45f;

        [Header("Hand Interaction")]
        [SerializeField] private float m_touchRadius = 0.055f;
        [Tooltip("押し出し力（触れたらそっと動く程度）")]
        [SerializeField] private float m_pushForce = 0.18f;
        [SerializeField] private float m_touchCooldown = 0.4f;

        [Header("Visual Effects")]
        [SerializeField] private Renderer m_renderer;
        [SerializeField] private bool m_glowOnTouch = true;
        [SerializeField] private float m_touchEmission = 1.8f;
        [SerializeField] private float m_emissionFade = 3f;

        [Header("Proximity Glow (Meta Cookie paper: distance → visual intensity)")]
        [Tooltip("この距離以内に指が入るとグローが始まる (m)")]
        [SerializeField] private float m_proximityGlowRadius = 0.28f;
        [Tooltip("グローの追従速度")]
        [SerializeField] private float m_proximityGlowSpeed = 6f;

        [Header("Surface Wobble")]
        [Tooltip("揺らぎの大きさ（球半径の割合）0.02〜0.03 推奨")]
        [SerializeField] private float m_wobbleAmp   = 0.025f;
        [Tooltip("揺らぎの速さ")]
        [SerializeField] private float m_wobbleSpeed = 0.60f;

        // ── 内部状態 ──
        private Rigidbody   m_rb;
        private Vector3     m_spawnPos;         // スポーン位置（境界の中心）
        private float       m_touchCooldownTimer;
        private float       m_currentEmission;
        private float       m_proximityGlowTarget;   // 今フレームの目標値（毎フレームリセット）
        private float       m_currentProximityGlow;  // 平滑化後の現在値
        private MaterialPropertyBlock m_mpb;
        private static readonly int s_emissionColor  = Shader.PropertyToID("_EmissionColor");
        private static readonly int s_proximityGlow  = Shader.PropertyToID("_ProximityGlow");
        private static readonly int s_wobbleAmp      = Shader.PropertyToID("_WobbleAmp");
        private static readonly int s_wobbleSpeed    = Shader.PropertyToID("_WobbleSpeed");
        private Color m_baseColor = new Color(0.15f, 0.55f, 0.9f);

        // Perlinノイズのオフセット（球ごとにランダム化して非同期に動かす）
        private float m_noiseOffsetX;
        private float m_noiseOffsetY;
        private float m_noiseOffsetZ;

        private void Awake()
        {
            m_rb = GetComponent<Rigidbody>();
            m_rb.useGravity      = false;
            m_rb.linearDamping   = m_drag;
            m_rb.angularDamping  = 5f;
            m_rb.interpolation   = RigidbodyInterpolation.Interpolate; // カクつき除去

            // 球ごとに異なるノイズ位相
            m_noiseOffsetX = Random.Range(0f, 100f);
            m_noiseOffsetY = Random.Range(0f, 100f);
            m_noiseOffsetZ = Random.Range(0f, 100f);

            if (m_renderer == null)
                m_renderer = GetComponent<Renderer>();

            m_mpb = new MaterialPropertyBlock();
            ApplyWaterMaterial();
        }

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
            // 常に完全な球形スケールを維持（変形なし）
            transform.localScale = Vector3.one * transform.localScale.x;

            UpdateEmission();
            UpdateProximityGlow();
            m_touchCooldownTimer -= Time.deltaTime;

            // 次フレームのためにリセット（WaterSphereSpawnerが毎フレーム上書きする）
            m_proximityGlowTarget = 0f;
        }

        /// <summary>
        /// Perlin ノイズによる有機的なドリフト。
        /// 3軸それぞれ独立したノイズで「意思があるように漂う」動きを作る。
        /// </summary>
        private void ApplyPerlinDrift()
        {
            float t = Time.time * m_driftSpeed;
            float nx = (Mathf.PerlinNoise(t,             m_noiseOffsetX) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(t + 31.7f,     m_noiseOffsetY) - 0.5f) * 2f;
            float nz = (Mathf.PerlinNoise(t + 67.3f,     m_noiseOffsetZ) - 0.5f) * 2f;

            m_rb.AddForce(new Vector3(nx, ny, nz) * m_driftForce, ForceMode.Acceleration);
        }

        /// <summary>
        /// スポーン位置から遠ざかりすぎたら、やさしく中心方向に押し戻す。
        /// （急に引き戻す春ではなく、空気の流れのようなソフトな力）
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
        /// WaterSphereSpawner から毎フレーム各指先位置を報告。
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

            if (m_glowOnTouch)
                m_currentEmission = m_touchEmission;
        }

        private void UpdateEmission()
        {
            if (m_renderer == null) return;

            if (m_glowOnTouch)
                m_currentEmission = Mathf.Lerp(m_currentEmission, 0f, Time.deltaTime * m_emissionFade);

            // Emission と ProximityGlow を一度の SetPropertyBlock で適用
            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetColor(s_emissionColor, m_baseColor * m_currentEmission);
            m_renderer.SetPropertyBlock(m_mpb);
        }

        private void UpdateProximityGlow()
        {
            if (m_renderer == null) return;

            // 目標値へスムーズに追従（論文の「距離→強度」を滑らかに表示）
            m_currentProximityGlow = Mathf.Lerp(
                m_currentProximityGlow, m_proximityGlowTarget,
                Time.deltaTime * m_proximityGlowSpeed);

            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetFloat(s_proximityGlow, m_currentProximityGlow);
            m_renderer.SetPropertyBlock(m_mpb);
        }

        private void ApplyWaterMaterial()
        {
            if (m_renderer == null) return;

            // 常に WaterSphere シェーダーで上書き（マゼンタ防止）
            var shader = Shader.Find("SpaceFoodVR/WaterSphere");

            if (shader != null)
            {
                var mat = new Material(shader);
                mat.name = "WaterSphere_Runtime";
                // InspectorのフィールドをそのままマテリアルのShaderプロパティに反映
                mat.SetFloat("_WobbleAmp",   m_wobbleAmp);
                mat.SetFloat("_WobbleSpeed", m_wobbleSpeed);
                m_renderer.material = mat;
                return;
            }

            // フォールバック：Standard 半透明
            shader = Shader.Find("Standard");
            if (shader == null) return;
            var fallback = new Material(shader)
            {
                name  = "WaterSphere_Fallback",
                color = new Color(0.85f, 0.95f, 1.0f, 0.30f)
            };
            fallback.SetFloat("_Mode",       3);
            fallback.SetInt("_SrcBlend",     (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            fallback.SetInt("_DstBlend",     (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            fallback.SetInt("_ZWrite",       0);
            fallback.EnableKeyword("_ALPHABLEND_ON");
            fallback.SetFloat("_Metallic",   0f);
            fallback.SetFloat("_Glossiness", 0.98f);
            fallback.renderQueue = 3000;
            m_renderer.material = fallback;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0, 0.5f, 1f, 0.15f);
            Gizmos.DrawWireSphere(m_spawnPos, m_boundaryRadius);
        }
    }
}
