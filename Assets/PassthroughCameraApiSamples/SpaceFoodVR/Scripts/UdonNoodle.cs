// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 浮遊するうどんの麺（一本）

using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class UdonNoodle : MonoBehaviour
    {
        [Header("Drift Physics")]
        [Tooltip("ドリフト力（小さいほど静か）")]
        [SerializeField] private float m_driftForce = 0.014f; // 太い麺は重いのでゆっくり
        [Tooltip("ノイズ変化速度")]
        [SerializeField] private float m_driftSpeed = 0.05f;  // より緩やかにゆらゆら漂う
        [Tooltip("空気抵抗")]
        [SerializeField] private float m_drag = 6.5f;         // 太い麺は慣性が大きい
        [Tooltip("最大速度 (m/s)")]
        [SerializeField] private float m_maxSpeed = 0.06f;    // 宇宙空間でゆっくり漂う
        [Tooltip("境界半径 (m)")]
        [SerializeField] private float m_boundaryRadius = 0.35f;

        [Header("Hand Interaction")]
        [SerializeField] private float m_touchRadius = 0.06f;  // 太い麺に合わせて接触判定を広げる
        [Tooltip("押し出し力")]
        [SerializeField] private float m_pushForce = 0.10f;    // 重い麺は少し力が弱くて自然
        [SerializeField] private float m_touchCooldown = 0.4f;

        [Header("Visual Effects")]
        [SerializeField] private Renderer m_renderer;
        [SerializeField] private float m_touchEmission = 1.5f;
        [SerializeField] private float m_emissionFade = 3f;

        [Header("Proximity Glow (Meta Cookie paper: distance → visual intensity)")]
        [Tooltip("この距離以内に指が入るとグローが始まる (m)")]
        [SerializeField] private float m_proximityGlowRadius = 0.22f;
        [Tooltip("グローの追従速度")]
        [SerializeField] private float m_proximityGlowSpeed = 6f;

        [Header("Noodle Cohesion (麺のまとまり)")]
        [Tooltip("麺同士が引き寄せ合う中心（UdonBowl が設定）")]
        [SerializeField] private float m_cohesionForce = 0.06f;
        [Tooltip("この距離を超えたらクラスター中心へ引き戻す (m)")]
        [SerializeField] private float m_cohesionRadius = 0.18f;

        // ── 内部状態 ──
        private Rigidbody m_rb;
        private Vector3   m_spawnPos;              // スポーン位置（境界の中心）
        private Vector3   m_clusterCenter;         // 麺クラスターの重心（UdonBowlから設定）
        private float     m_touchCooldownTimer;
        private float     m_currentEmission;
        private float     m_proximityGlowTarget;   // 今フレームの目標値（毎フレームリセット）
        private float     m_currentProximityGlow;  // 平滑化後の現在値
        private MaterialPropertyBlock m_mpb;
        private static readonly int s_emissionColor = Shader.PropertyToID("_EmissionColor");

        // 麺のグロー色：クリーム／温かみのある白
        private static readonly Color s_touchGlowColor = new Color(1f, 0.9f, 0.7f);

        // Perlinノイズのオフセット（麺ごとにランダム化して非同期に動かす）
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

            // 麺ごとに異なるノイズ位相
            m_noiseOffsetX = Random.Range(0f, 100f);
            m_noiseOffsetY = Random.Range(0f, 100f);
            m_noiseOffsetZ = Random.Range(0f, 100f);

            if (m_renderer == null)
                m_renderer = GetComponent<Renderer>();

            m_mpb = new MaterialPropertyBlock();
            ApplyNoodleMaterial();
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

        /// <summary>
        /// UdonBowl が毎フレーム麺クラスターの重心を通知する。
        /// この位置に向かってやわらかい引力を加え、麺同士がまとまって漂う。
        /// </summary>
        public void SetClusterCenter(Vector3 center)
        {
            m_clusterCenter = center;
        }

        private void FixedUpdate()
        {
            ApplyPerlinDrift();
            ApplyBoundaryForce();
            ApplyCohesionForce();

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
        /// クラスター重心に向かうやわらかい引力。
        /// m_cohesionRadius を超えた麺だけに働き、麺がばらけすぎるのを防ぐ。
        /// </summary>
        private void ApplyCohesionForce()
        {
            if (m_clusterCenter == Vector3.zero) return;
            Vector3 toCluster = m_clusterCenter - m_rb.position;
            float dist = toCluster.magnitude;
            if (dist > m_cohesionRadius)
            {
                float excess = dist - m_cohesionRadius;
                float strength = Mathf.Clamp01(excess / m_cohesionRadius);
                m_rb.AddForce(toCluster.normalized * strength * m_cohesionForce, ForceMode.Acceleration);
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
        /// 指先が触れたらインパルスでそっと弾き、回転（タンブリング）を加え、
        /// クリーム色のエミッションを発光させる。クールダウン中は再作動しない。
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

            // 麺らしいタンブリング：ランダム軸で回転トルクを追加
            Vector3 torqueAxis = new Vector3(
                Random.Range(-1f, 1f),
                Random.Range(-1f, 1f),
                Random.Range(-1f, 1f)).normalized;
            m_rb.AddTorque(torqueAxis * m_pushForce * 0.5f, ForceMode.Impulse);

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

            // 近接グローをエミッション色の輝度として重ね合わせる
            m_renderer.GetPropertyBlock(m_mpb);
            Color baseEmission = s_touchGlowColor * m_currentEmission;
            Color proximityEmission = s_touchGlowColor * (m_currentProximityGlow * 0.4f);
            m_mpb.SetColor(s_emissionColor, baseEmission + proximityEmission);
            m_renderer.SetPropertyBlock(m_mpb);
        }

        /// <summary>
        /// うどん麺用マテリアルをランタイムで生成・適用する。
        /// クリーム色の半透明 Standard マテリアル。
        /// </summary>
        private void ApplyNoodleMaterial()
        {
            if (m_renderer == null) return;

            var shader = Shader.Find("Standard");
            if (shader == null) return;

            // うどんは白くて不透明。Opaque モードで質感を出す
            var mat = new Material(shader)
            {
                name  = "UdonNoodle_Runtime",
                // 白に近いアイボリー（茹でたてうどんの自然な色）
                color = new Color(0.97f, 0.96f, 0.91f, 1f)
            };

            // Opaque モード（うどんは半透明でなく不透明）
            mat.SetFloat("_Mode",    0); // Opaque
            mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            mat.SetInt("_ZWrite",   1);
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            // うどんは表面がツルッとしているが光沢は控えめ（でんぷん質）
            mat.SetFloat("_Metallic",   0f);
            mat.SetFloat("_Glossiness", 0.35f);
            mat.EnableKeyword("_EMISSION");
            mat.renderQueue = 2000; // Opaque queue

            m_renderer.material = mat;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.96f, 0.93f, 0.82f, 0.2f);
            Gizmos.DrawWireSphere(m_spawnPos, m_boundaryRadius);
        }
    }
}
