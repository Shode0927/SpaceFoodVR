// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - うどん浮遊シーン オーケストレーター

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// うどん浮遊シーンのメインオーケストレーター。
    /// 麺（UdonNoodle）とだし汁の雫（DashiDrop）をスポーンし、
    /// 両手の指先との接触判定を統括する。
    /// OVRHand / OVRSkeleton はシーン内から自動検索するため Inspector 設定不要。
    /// </summary>
    public class UdonBowl : MonoBehaviour
    {
        [Header("Noodle Spawning")]
        [SerializeField] private UdonNoodle m_noodlePrefab;
        [Tooltip("生成する麺の本数")]
        [SerializeField] private int m_noodleCount = 14;
        [Tooltip("麺が集まるクラスター半径 (m) - 丼の上でゆるやかにまとまる")]
        [SerializeField] private float m_noodleClusterRadius = 0.18f;

        [Header("Dashi Drop Spawning")]
        [SerializeField] private DashiDrop m_dashiDropPrefab;
        [Tooltip("生成するだし汁の雫の数")]
        [SerializeField] private int m_dashiCount = 14;
        [Tooltip("だし汁が広がる半径 (m) - 麺より広い範囲に散らばる")]
        [SerializeField] private float m_dashiSpreadRadius = 0.42f;

        [Header("Spawn Position")]
        [Tooltip("スポーン位置の Y オフセット (m) - 丼中心より上に浮かせる")]
        [SerializeField] private float m_spawnHeightOffset = 0.18f;

        [Header("Finger Tip Configuration")]
        [SerializeField] private OVRSkeleton.BoneId[] m_fingertipBoneIds = new[]
        {
            OVRSkeleton.BoneId.Hand_IndexTip,
            OVRSkeleton.BoneId.Hand_MiddleTip,
            OVRSkeleton.BoneId.Hand_ThumbTip,
        };

        // ── スポーン済みオブジェクト ──
        private readonly List<UdonNoodle> m_noodles    = new();
        private readonly List<DashiDrop>  m_dashiDrops = new();

        // ── ハンドトラッキング ──
        private OVRHand     m_leftHand;
        private OVRHand     m_rightHand;
        private OVRSkeleton m_leftSkeleton;
        private OVRSkeleton m_rightSkeleton;
        private bool        m_handsReady;

        // 前フレームの指先位置（速度計算用）
        private readonly Dictionary<string, Vector3> m_prevFingerPositions = new();

        private IEnumerator Start()
        {
            SpawnObjects();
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
                    Debug.Log("[UdonBowl] 両手のトラッキングを検出しました");
                    yield break;
                }

                timeout -= 0.5f;
                yield return new WaitForSeconds(0.5f);
            }

            Debug.LogWarning("[UdonBowl] OVRHand が見つかりませんでした。Hand Tracking Building Block をシーンに追加してください。");
        }

        /// <summary>
        /// 麺とだし汁の雫をそれぞれランダム位置にスポーンする。
        /// 麺は丼の上に集まり（クラスター）、だし汁は広めに散らばる。
        /// </summary>
        private void SpawnObjects()
        {
            Vector3 center = transform.position + Vector3.up * m_spawnHeightOffset;

            // ── 麺のスポーン（m_noodleCount=0 のときはスキップ。塊モードでは UdonNoodleCluster が担当）──
            if (m_noodleCount > 0 && m_noodlePrefab == null)
            {
                Debug.LogError("[UdonBowl] UdonNoodle Prefab が設定されていません");
            }
            else if (m_noodleCount > 0)
            {
                for (int i = 0; i < m_noodleCount; i++)
                {
                    Vector3 offset  = Random.insideUnitSphere * m_noodleClusterRadius;
                    // 麺は丼の上方に出現するよう Y を 0 以上にクランプ
                    offset.y        = Mathf.Max(0f, offset.y);
                    Vector3 spawnPos = center + offset;

                    var noodle = Instantiate(m_noodlePrefab, spawnPos, Random.rotation, transform);
                    noodle.SetRestPosition(spawnPos);
                    m_noodles.Add(noodle);
                }
                Debug.Log($"[UdonBowl] {m_noodleCount}本の麺を生成しました");
            }

            // ── だし汁の雫のスポーン ──
            if (m_dashiDropPrefab == null)
            {
                Debug.LogError("[UdonBowl] DashiDrop Prefab が設定されていません");
            }
            else
            {
                for (int i = 0; i < m_dashiCount; i++)
                {
                    Vector3 offset   = Random.insideUnitSphere * m_dashiSpreadRadius;
                    Vector3 spawnPos = center + offset;

                    var drop = Instantiate(m_dashiDropPrefab, spawnPos, Quaternion.identity, transform);
                    drop.SetRestPosition(spawnPos);
                    m_dashiDrops.Add(drop);
                }
                Debug.Log($"[UdonBowl] {m_dashiCount}個のだし汁を生成しました");
            }
        }

        private void Update()
        {
            UpdateClusterCenter();
            if (!m_handsReady) return;
            UpdateHandInteraction(m_leftHand,  m_leftSkeleton,  "L");
            UpdateHandInteraction(m_rightHand, m_rightSkeleton, "R");
        }

        /// <summary>
        /// 現在の麺の重心を計算し、各麺に通知する。
        /// 麺同士がやわらかくまとまって漂うためのコヒージョン力の基準点。
        /// </summary>
        private void UpdateClusterCenter()
        {
            if (m_noodles.Count == 0) return;

            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (var noodle in m_noodles)
            {
                if (noodle == null) continue;
                sum += noodle.transform.position;
                count++;
            }
            if (count == 0) return;

            Vector3 clusterCenter = sum / count;
            foreach (var noodle in m_noodles)
            {
                if (noodle != null)
                    noodle.SetClusterCenter(clusterCenter);
            }
        }

        private void UpdateHandInteraction(OVRHand hand, OVRSkeleton skeleton, string handKey)
        {
            if (hand == null || skeleton == null) return;
            if (!hand.IsTracked) return;

            var bones = skeleton.Bones;
            if (bones == null || bones.Count == 0) return;

            foreach (var boneId in m_fingertipBoneIds)
            {
                int idx = FindBoneIndex(bones, boneId);
                if (idx < 0) continue;

                var bone = bones[idx];
                if (bone == null || bone.Transform == null) continue;

                string  key    = $"{handKey}_{boneId}";
                Vector3 tipPos = bone.Transform.position;

                // 指先速度を前フレームとの差分から計算
                Vector3 velocity = Vector3.zero;
                if (m_prevFingerPositions.TryGetValue(key, out Vector3 prev))
                    velocity = (tipPos - prev) / Time.deltaTime;
                m_prevFingerPositions[key] = tipPos;

                // 全ての麺に接触・近接判定を通知
                foreach (var noodle in m_noodles)
                {
                    if (noodle == null) continue;
                    noodle.ReportFingerProximity(tipPos);
                    noodle.TryInteract(tipPos, velocity);
                }

                // 全てのだし汁の雫に接触・近接判定を通知
                foreach (var drop in m_dashiDrops)
                {
                    if (drop == null) continue;
                    drop.ReportFingerProximity(tipPos);
                    drop.TryInteract(tipPos, velocity);
                }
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
            Vector3 center = transform.position + Vector3.up * m_spawnHeightOffset;

            // 麺クラスター範囲（クリーム色）
            Gizmos.color = new Color(0.96f, 0.93f, 0.82f, 0.25f);
            Gizmos.DrawWireSphere(center, m_noodleClusterRadius);

            // だし汁の広がり範囲（琥珀色）
            Gizmos.color = new Color(0.85f, 0.58f, 0.18f, 0.15f);
            Gizmos.DrawWireSphere(center, m_dashiSpreadRadius);
        }
#endif
    }
}
