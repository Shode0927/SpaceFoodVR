// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 水の球スポーナー＆ハンドトラッキング統合

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 浮遊する水の球をスポーンし、両手の指先との接触判定を管理する。
    /// OVRHand / OVRSkeleton はシーン内から自動検索するため Inspector 設定不要。
    /// </summary>
    public class WaterSphereSpawner : MonoBehaviour
    {
        [Header("Water Spheres")]
        [SerializeField] private WaterSphere m_spherePrefab;
        [SerializeField] private int m_sphereCount = 7;
        [SerializeField] private Transform m_spawnCenter;
        [SerializeField] private float m_spawnRadius = 0.35f;
        [SerializeField] private float m_spawnHeightRange = 0.2f;

        [Header("Finger Tip Configuration")]
        [SerializeField] private OVRSkeleton.BoneId[] m_fingertipBoneIds = new[]
        {
            OVRSkeleton.BoneId.Hand_IndexTip,
            OVRSkeleton.BoneId.Hand_MiddleTip,
            OVRSkeleton.BoneId.Hand_ThumbTip,
        };

        // 実行時に自動検索
        private OVRHand m_leftHand;
        private OVRHand m_rightHand;
        private OVRSkeleton m_leftSkeleton;
        private OVRSkeleton m_rightSkeleton;

        private readonly List<WaterSphere> m_spheres = new();
        private readonly Dictionary<string, Vector3> m_prevFingerPositions = new();
        private bool m_handsReady;

        private IEnumerator Start()
        {
            SpawnSpheres();
            yield return StartCoroutine(AutoFindHands());
        }

        /// <summary>
        /// OVRSkeleton をシーン内から左右判別して自動検索し、
        /// 同一 GameObject の OVRHand もあわせて取得する。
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
                        m_leftHand = hand;
                        m_leftSkeleton = skeleton;
                    }
                    else if (skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandRight)
                    {
                        m_rightHand = hand;
                        m_rightSkeleton = skeleton;
                    }
                }

                if (m_leftHand != null && m_rightHand != null)
                {
                    m_handsReady = true;
                    Debug.Log("[WaterSphereSpawner] 両手のトラッキングを検出しました");
                    yield break;
                }

                timeout -= 0.5f;
                yield return new WaitForSeconds(0.5f);
            }

            Debug.LogWarning("[WaterSphereSpawner] OVRHand が見つかりませんでした。Hand Tracking Building Block をシーンに追加してください。");
        }

        private void SpawnSpheres()
        {
            if (m_spherePrefab == null)
            {
                Debug.LogError("[WaterSphereSpawner] WaterSphere Prefab が設定されていません");
                return;
            }

            Vector3 center = m_spawnCenter != null ? m_spawnCenter.position : transform.position;

            for (int i = 0; i < m_sphereCount; i++)
            {
                float angle = (float)i / m_sphereCount * Mathf.PI * 2f;
                float r = Random.Range(m_spawnRadius * 0.5f, m_spawnRadius);
                float height = Random.Range(-m_spawnHeightRange, m_spawnHeightRange);
                Vector3 spawnPos = center + new Vector3(Mathf.Cos(angle) * r, height, Mathf.Sin(angle) * r);

                var sphere = Instantiate(m_spherePrefab, spawnPos, Quaternion.identity, transform);
                sphere.SetRestPosition(spawnPos);
                m_spheres.Add(sphere);
            }

            Debug.Log($"[WaterSphereSpawner] {m_sphereCount}個の水の球を生成しました");
        }

        private void Update()
        {
            if (!m_handsReady) return;
            UpdateHandInteraction(m_leftHand, m_leftSkeleton, "L");
            UpdateHandInteraction(m_rightHand, m_rightSkeleton, "R");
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

                string key = $"{handKey}_{boneId}";
                Vector3 tipPos = bone.Transform.position;

                Vector3 velocity = Vector3.zero;
                if (m_prevFingerPositions.TryGetValue(key, out Vector3 prev))
                    velocity = (tipPos - prev) / Time.deltaTime;
                m_prevFingerPositions[key] = tipPos;

                foreach (var sphere in m_spheres)
                {
                    // 距離ベースのグロー報告（Meta Cookie 論文: 距離→視覚強度）
                    sphere.ReportFingerProximity(tipPos);
                    sphere.TryInteract(tipPos, velocity);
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
            Vector3 center = m_spawnCenter != null ? m_spawnCenter.position : transform.position;
            Gizmos.color = new Color(0, 0.8f, 1f, 0.25f);
            Gizmos.DrawWireSphere(center, m_spawnRadius);
        }
#endif
    }
}
