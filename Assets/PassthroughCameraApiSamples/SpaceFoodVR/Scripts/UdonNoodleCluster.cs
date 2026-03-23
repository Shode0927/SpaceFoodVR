// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - うどん麺の塊（全体がひとつのオブジェクトとして浮遊）
// 器に盛り付けられた状態のまま、少し崩れたくらいで宇宙に漂う

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// うどん麺の塊をひとつの Rigidbody として浮遊させる。
    /// 12本の麺を事前配置したコンポジットメッシュを使うため、
    /// 個々の麺が飛び散らず「盛り付けのまま浮く」演出を実現する。
    /// OVRHand / OVRSkeleton はシーン内から自動検索。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(SphereCollider))]
    public class UdonNoodleCluster : MonoBehaviour
    {
        [Header("Drift Physics")]
        [Tooltip("ドリフト力（塊なのでゆっくり）")]
        [SerializeField] private float m_driftForce = 0.010f;
        [Tooltip("ノイズ変化速度")]
        [SerializeField] private float m_driftSpeed = 0.045f;
        [Tooltip("線速度の空気抵抗")]
        [SerializeField] private float m_drag = 6.0f;
        [Tooltip("最大線速度 (m/s)")]
        [SerializeField] private float m_maxSpeed = 0.05f;
        [Tooltip("境界半径 (m) - スポーン位置から離れすぎたら戻す")]
        [SerializeField] private float m_boundaryRadius = 0.20f;

        [Tooltip("角度ドリフト力（宇宙空間のゆっくりした回転）")]
        [SerializeField] private float m_angularDriftForce = 0.008f;
        [Tooltip("角速度上限 (rad/s)")]
        [SerializeField] private float m_maxAngularSpeed = 0.12f;

        [Header("Hand Interaction")]
        [Tooltip("接触判定半径 (m) - 塊全体をカバーできる大きさ")]
        [SerializeField] private float m_touchRadius = 0.12f;
        [Tooltip("押し出し力（重い塊なので控えめ）")]
        [SerializeField] private float m_pushForce = 0.06f;
        [SerializeField] private float m_touchCooldown = 0.8f;

        [Header("Visual Effects")]
        [SerializeField] private Renderer m_renderer;
        [Tooltip("タッチ時のエミッション強度")]
        [SerializeField] private float m_touchEmission = 0.6f;
        [SerializeField] private float m_emissionFade = 2.0f;

        [Header("Proximity Glow")]
        [Tooltip("グローが始まる距離 (m)")]
        [SerializeField] private float m_proximityGlowRadius = 0.22f;
        [SerializeField] private float m_proximityGlowSpeed = 4f;

        // ── 内部状態 ──
        private Rigidbody m_rb;
        private Vector3   m_spawnPos;
        private float     m_touchCooldownTimer;
        private float     m_currentEmission;
        private float     m_proximityGlowTarget;
        private float     m_currentProximityGlow;
        private MaterialPropertyBlock m_mpb;
        private static readonly int s_emissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color s_glowColor = new Color(1f, 0.92f, 0.72f); // 温かいアイボリー

        // Perlinノイズのオフセット
        private float m_noiseOffsetX;
        private float m_noiseOffsetY;
        private float m_noiseOffsetZ;

        // ── ハンドトラッキング ──
        private OVRHand     m_leftHand;
        private OVRHand     m_rightHand;
        private OVRSkeleton m_leftSkeleton;
        private OVRSkeleton m_rightSkeleton;
        private bool        m_handsReady;

        private readonly Dictionary<string, Vector3> m_prevFingerPositions = new();

        private static readonly OVRSkeleton.BoneId[] s_fingertipBoneIds =
        {
            OVRSkeleton.BoneId.Hand_IndexTip,
            OVRSkeleton.BoneId.Hand_MiddleTip,
            OVRSkeleton.BoneId.Hand_ThumbTip,
        };

        private void Awake()
        {
            m_rb = GetComponent<Rigidbody>();
            m_rb.useGravity     = false;
            m_rb.linearDamping  = m_drag;
            m_rb.angularDamping = 4f; // 宇宙空間でゆっくり回転させる（12→4）
            m_rb.interpolation  = RigidbodyInterpolation.Interpolate;

            m_noiseOffsetX = Random.Range(0f, 100f);
            m_noiseOffsetY = Random.Range(0f, 100f);
            m_noiseOffsetZ = Random.Range(0f, 100f);

            if (m_renderer == null)
                m_renderer = GetComponent<Renderer>();

            m_mpb = new MaterialPropertyBlock();
        }

        private IEnumerator Start()
        {
            m_spawnPos = transform.position;
            yield return StartCoroutine(AutoFindHands());
        }

        public void SetRestPosition(Vector3 pos)
        {
            m_spawnPos = pos;
            transform.position = pos;
        }

        private IEnumerator AutoFindHands()
        {
            float timeout = 10f;
            while (timeout > 0f)
            {
                foreach (var skeleton in FindObjectsByType<OVRSkeleton>(FindObjectsSortMode.None))
                {
                    var hand = skeleton.GetComponent<OVRHand>();
                    if (hand == null) continue;
                    if (skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandLeft)
                    { m_leftHand = hand; m_leftSkeleton = skeleton; }
                    else if (skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandRight)
                    { m_rightHand = hand; m_rightSkeleton = skeleton; }
                }
                if (m_leftHand != null && m_rightHand != null)
                {
                    m_handsReady = true;
                    Debug.Log("[UdonNoodleCluster] 両手のトラッキングを検出しました");
                    yield break;
                }
                timeout -= 0.5f;
                yield return new WaitForSeconds(0.5f);
            }
            Debug.LogWarning("[UdonNoodleCluster] OVRHand が見つかりませんでした。Hand Tracking Building Block をシーンに追加してください。");
        }

        private void FixedUpdate()
        {
            ApplyPerlinDrift();
            ApplyBoundaryForce();
            if (m_rb.linearVelocity.magnitude > m_maxSpeed)
                m_rb.linearVelocity = m_rb.linearVelocity.normalized * m_maxSpeed;
        }

        private void Update()
        {
            UpdateEmission();
            UpdateProximityGlow();
            m_touchCooldownTimer -= Time.deltaTime;
            m_proximityGlowTarget = 0f;

            if (!m_handsReady) return;
            UpdateHandInteraction(m_leftHand,  m_leftSkeleton,  "L");
            UpdateHandInteraction(m_rightHand, m_rightSkeleton, "R");
        }

        private void UpdateHandInteraction(OVRHand hand, OVRSkeleton skeleton, string handKey)
        {
            if (hand == null || skeleton == null || !hand.IsTracked) return;
            var bones = skeleton.Bones;
            if (bones == null || bones.Count == 0) return;

            foreach (var boneId in s_fingertipBoneIds)
            {
                int idx = FindBoneIndex(bones, boneId);
                if (idx < 0) continue;
                var bone = bones[idx];
                if (bone == null || bone.Transform == null) continue;

                string  key    = $"{handKey}_{boneId}";
                Vector3 tipPos = bone.Transform.position;

                Vector3 velocity = Vector3.zero;
                if (m_prevFingerPositions.TryGetValue(key, out Vector3 prev))
                    velocity = (tipPos - prev) / Time.deltaTime;
                m_prevFingerPositions[key] = tipPos;

                ReportFingerProximity(tipPos);
                TryInteract(tipPos, velocity);
            }
        }

        private void ApplyPerlinDrift()
        {
            float t  = Time.time * m_driftSpeed;
            float nx = (Mathf.PerlinNoise(t,          m_noiseOffsetX) - 0.5f) * 2f;
            float ny = (Mathf.PerlinNoise(t + 31.7f,  m_noiseOffsetY) - 0.5f) * 2f;
            float nz = (Mathf.PerlinNoise(t + 67.3f,  m_noiseOffsetZ) - 0.5f) * 2f;
            m_rb.AddForce(new Vector3(nx, ny, nz) * m_driftForce, ForceMode.Acceleration);

            // 宇宙空間のゆっくりした角速度ドリフト（低周波で軸がゆっくり変わる）
            float ta = t * 0.37f; // 回転変化はさらにゆっくり
            float ax = (Mathf.PerlinNoise(ta + 11.1f, m_noiseOffsetX + 50f) - 0.5f) * 2f;
            float ay = (Mathf.PerlinNoise(ta + 43.5f, m_noiseOffsetY + 50f) - 0.5f) * 2f;
            float az = (Mathf.PerlinNoise(ta + 79.2f, m_noiseOffsetZ + 50f) - 0.5f) * 2f;
            m_rb.AddTorque(new Vector3(ax, ay, az) * m_angularDriftForce, ForceMode.Acceleration);

            // 角速度上限クランプ
            if (m_rb.angularVelocity.magnitude > m_maxAngularSpeed)
                m_rb.angularVelocity = m_rb.angularVelocity.normalized * m_maxAngularSpeed;
        }

        private void ApplyBoundaryForce()
        {
            Vector3 toCenter = m_spawnPos - m_rb.position;
            float dist = toCenter.magnitude;
            if (dist > m_boundaryRadius * 0.5f)
            {
                float t = Mathf.Clamp01((dist - m_boundaryRadius * 0.5f) / (m_boundaryRadius * 0.5f));
                m_rb.AddForce(toCenter.normalized * t * t * 0.25f, ForceMode.Acceleration);
            }
        }

        public void ReportFingerProximity(Vector3 fingerTip)
        {
            float dist  = Vector3.Distance(fingerTip, transform.position);
            float t     = 1f - Mathf.Clamp01(dist / m_proximityGlowRadius);
            float glow  = t * t;
            if (glow > m_proximityGlowTarget) m_proximityGlowTarget = glow;
        }

        public void TryInteract(Vector3 fingerTip, Vector3 fingerVelocity)
        {
            if (m_touchCooldownTimer > 0f) return;
            float dist = Vector3.Distance(fingerTip, transform.position);
            if (dist > m_touchRadius) return;

            Vector3 awayDir = (transform.position - fingerTip).normalized;
            float fingerSpeed = fingerVelocity.magnitude;
            Vector3 pushDir = fingerSpeed > 0.2f
                ? (awayDir + fingerVelocity.normalized * 0.3f).normalized
                : awayDir;

            m_rb.AddForce(pushDir * m_pushForce, ForceMode.Impulse);
            // 塊なので非常にゆっくりした回転のみ
            m_rb.AddTorque(pushDir * m_pushForce * 0.1f, ForceMode.Impulse);

            m_touchCooldownTimer = m_touchCooldown;
            m_currentEmission    = m_touchEmission;
        }

        private void UpdateEmission()
        {
            if (m_renderer == null) return;
            m_currentEmission = Mathf.Lerp(m_currentEmission, 0f, Time.deltaTime * m_emissionFade);
            m_renderer.GetPropertyBlock(m_mpb);
            m_mpb.SetColor(s_emissionColor, s_glowColor * m_currentEmission);
            m_renderer.SetPropertyBlock(m_mpb);
        }

        private void UpdateProximityGlow()
        {
            if (m_renderer == null) return;
            m_currentProximityGlow = Mathf.Lerp(
                m_currentProximityGlow, m_proximityGlowTarget,
                Time.deltaTime * m_proximityGlowSpeed);
            m_renderer.GetPropertyBlock(m_mpb);
            Color baseE      = s_glowColor * m_currentEmission;
            Color proximityE = s_glowColor * (m_currentProximityGlow * 0.30f);
            m_mpb.SetColor(s_emissionColor, baseE + proximityE);
            m_renderer.SetPropertyBlock(m_mpb);
        }

        private static int FindBoneIndex(IList<OVRBone> bones, OVRSkeleton.BoneId targetId)
        {
            for (int i = 0; i < bones.Count; i++)
                if (bones[i].Id == targetId) return i;
            return -1;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.92f, 0.72f, 0.15f);
            Gizmos.DrawWireSphere(transform.position, m_touchRadius);
            Gizmos.color = new Color(1f, 0.92f, 0.72f, 0.08f);
            Gizmos.DrawWireSphere(m_spawnPos, m_boundaryRadius);
        }
#endif
    }
}
