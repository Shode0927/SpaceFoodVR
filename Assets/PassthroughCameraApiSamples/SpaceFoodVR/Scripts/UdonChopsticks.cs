// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 浮遊する箸（ピンチジェスチャーでグラブ可能）

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 宇宙空間に浮遊する箸。ピンチジェスチャーで掴んで動かせる。
    /// OVRHand / OVRSkeleton はシーン内から自動検索するため Inspector 設定不要。
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(CapsuleCollider))]
    public class UdonChopsticks : MonoBehaviour
    {
        [Header("Drift Physics (非グラブ時)")]
        [Tooltip("ドリフト力（箸はゆっくり漂う）")]
        [SerializeField] private float m_driftForce = 0.008f;
        [Tooltip("ノイズ変化速度")]
        [SerializeField] private float m_driftSpeed = 0.05f;
        [Tooltip("空気抵抗（箸は少し重い）")]
        [SerializeField] private float m_drag = 7.0f;

        [Header("Grab Settings")]
        [Tooltip("グラブ判定半径 (m)")]
        [SerializeField] private float m_grabRadius = 0.08f;
        [Tooltip("グラブ追従速度")]
        [SerializeField] private float m_followSpeed = 14f;

        // ── 内部状態 ──
        private Rigidbody m_rb;
        private bool      m_isGrabbed;
        private Transform m_grabAnchor;        // グラブした指先の Transform
        private Vector3   m_grabOffset;        // ピンチ→オブジェクト中心のオフセット（ローカル空間）
        private Quaternion m_grabRotOffset;    // グラブ時の回転オフセット

        // ── ハンドトラッキング ──
        private OVRHand      m_leftHand;
        private OVRHand      m_rightHand;
        private OVRSkeleton  m_leftSkeleton;
        private OVRSkeleton  m_rightSkeleton;
        private bool         m_handsReady;

        // グロー用
        private readonly List<Renderer> m_renderers = new();
        private MaterialPropertyBlock   m_mpb;
        private static readonly int     s_emissionColor = Shader.PropertyToID("_EmissionColor");
        // 箸のグロー色：温かみのあるゴールド
        private static readonly Color   s_grabGlowColor = new Color(0.9f, 0.78f, 0.4f);

        // Perlinノイズのオフセット
        private float m_noiseOffsetX;
        private float m_noiseOffsetY;
        private float m_noiseOffsetZ;

        private void Awake()
        {
            m_rb = GetComponent<Rigidbody>();
            m_rb.useGravity     = false;
            m_rb.linearDamping  = m_drag;
            m_rb.angularDamping = 6f;
            m_rb.interpolation  = RigidbodyInterpolation.Interpolate;

            // オブジェクトごとに異なるノイズ位相
            m_noiseOffsetX = Random.Range(0f, 100f);
            m_noiseOffsetY = Random.Range(0f, 100f);
            m_noiseOffsetZ = Random.Range(0f, 100f);

            // 子を含む全 Renderer を収集
            m_renderers.AddRange(GetComponentsInChildren<Renderer>(true));
            m_mpb = new MaterialPropertyBlock();
        }

        private IEnumerator Start()
        {
            yield return StartCoroutine(AutoFindHands());
        }

        /// <summary>
        /// OVRSkeleton をシーン内から左右判別して自動検索し、
        /// 同一 GameObject の OVRHand もあわせて取得する。
        /// WaterSphereSpawner と同じパターン。
        /// </summary>
        private IEnumerator AutoFindHands()
        {
            float timeout = 10f;
            while (timeout > 0f)
            {
                var allSkeletons = FindObjectsByType<OVRSkeleton>(FindObjectsSortMode.None);

                foreach (var skeleton in allSkeletons)
                {
                    var hand = skeleton.GetComponent<OVRHand>();
                    if (hand == null) continue;

                    if (skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandLeft)
                    {
                        m_leftHand     = hand;
                        m_leftSkeleton = skeleton;
                    }
                    else if (skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandRight)
                    {
                        m_rightHand     = hand;
                        m_rightSkeleton = skeleton;
                    }
                }

                if (m_leftHand != null && m_rightHand != null)
                {
                    m_handsReady = true;
                    Debug.Log("[UdonChopsticks] 両手のトラッキングを検出しました");
                    yield break;
                }

                timeout -= 0.5f;
                yield return new WaitForSeconds(0.5f);
            }

            Debug.LogWarning("[UdonChopsticks] OVRHand が見つかりませんでした。Hand Tracking Building Block をシーンに追加してください。");
        }

        private void FixedUpdate()
        {
            if (!m_isGrabbed)
            {
                ApplyPerlinDrift();
            }
        }

        private void Update()
        {
            if (!m_handsReady) return;

            if (m_isGrabbed)
            {
                UpdateGrabbedFollow();
                CheckRelease();
            }
            else
            {
                CheckGrab(m_leftHand,  m_leftSkeleton);
                CheckGrab(m_rightHand, m_rightSkeleton);
            }
        }

        /// <summary>
        /// Perlin ノイズによる有機的なドリフト（非グラブ時のみ）。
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
        /// ピンチジェスチャーと人差し指先の距離でグラブを検出する。
        /// </summary>
        private void CheckGrab(OVRHand hand, OVRSkeleton skeleton)
        {
            if (hand == null || skeleton == null) return;
            if (!hand.IsTracked) return;

            // ピンチジェスチャーが検出されているか
            if (!hand.GetFingerIsPinching(OVRHand.HandFinger.Index)) return;

            // 人差し指先のボーンを探す
            var bones = skeleton.Bones;
            if (bones == null || bones.Count == 0) return;

            int idx = FindBoneIndex(bones, OVRSkeleton.BoneId.Hand_IndexTip);
            if (idx < 0) return;

            var bone = bones[idx];
            if (bone == null || bone.Transform == null) return;

            Vector3 tipPos = bone.Transform.position;
            float dist = Vector3.Distance(tipPos, transform.position);
            if (dist > m_grabRadius) return;

            // ── グラブ開始 ──
            m_isGrabbed        = true;
            m_grabAnchor       = bone.Transform;
            // オブジェクト中心→指先のオフセットをアンカーのローカル空間で記録
            m_grabOffset       = m_grabAnchor.InverseTransformPoint(transform.position);
            m_grabRotOffset    = Quaternion.Inverse(m_grabAnchor.rotation) * transform.rotation;

            m_rb.isKinematic   = true;
            SetGrabGlow(true);

            Debug.Log("[UdonChopsticks] 箸をグラブしました");
        }

        /// <summary>
        /// グラブ中：指先アンカーにスムーズに追従する。
        /// </summary>
        private void UpdateGrabbedFollow()
        {
            if (m_grabAnchor == null)
            {
                ReleaseGrab();
                return;
            }

            Vector3    targetPos = m_grabAnchor.TransformPoint(m_grabOffset);
            Quaternion targetRot = m_grabAnchor.rotation * m_grabRotOffset;

            transform.position = Vector3.Lerp(
                transform.position, targetPos,
                Time.deltaTime * m_followSpeed);

            transform.rotation = Quaternion.Slerp(
                transform.rotation, targetRot,
                Time.deltaTime * m_followSpeed);
        }

        /// <summary>
        /// ピンチが解除されたらグラブを終了する。
        /// </summary>
        private void CheckRelease()
        {
            // グラブした手のどちらかが判定できないので両手を確認する
            bool leftPinching  = m_leftHand  != null && m_leftHand.IsTracked
                                 && m_leftHand.GetFingerIsPinching(OVRHand.HandFinger.Index);
            bool rightPinching = m_rightHand != null && m_rightHand.IsTracked
                                 && m_rightHand.GetFingerIsPinching(OVRHand.HandFinger.Index);

            // どちらの手もピンチしていなければリリース
            if (!leftPinching && !rightPinching)
                ReleaseGrab();
        }

        private void ReleaseGrab()
        {
            m_isGrabbed      = false;
            m_grabAnchor     = null;
            m_rb.isKinematic = false;
            m_rb.linearVelocity  = Vector3.zero;
            m_rb.angularVelocity = Vector3.zero;
            SetGrabGlow(false);

            Debug.Log("[UdonChopsticks] 箸をリリースしました");
        }

        /// <summary>
        /// グラブ時のゴールドグローを全子 Renderer に適用／解除する。
        /// </summary>
        private void SetGrabGlow(bool on)
        {
            Color glowColor = on ? s_grabGlowColor * 0.6f : Color.black;
            foreach (var rend in m_renderers)
            {
                if (rend == null) continue;
                rend.GetPropertyBlock(m_mpb);
                m_mpb.SetColor(s_emissionColor, glowColor);
                rend.SetPropertyBlock(m_mpb);
            }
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
            Gizmos.color = new Color(0.9f, 0.78f, 0.4f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, m_grabRadius);
        }
#endif
    }
}
