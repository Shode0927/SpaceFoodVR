// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 両手ハンドトラッキングで京都食材をつかむ管理

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 両手のハンドトラッキングで KyotoIngredient をつかむ管理。
    ///
    /// 【グラブ精度の改善ポイント】
    /// ・つまみ位置 = 親指先 + 人差し指先の中点（実際につまんでいる位置）
    /// ・ヒステリシス2段階閾値: 開始 0.70 / 維持 0.45（誤リリース防止）
    /// ・IsTracked のみチェック（IsDataHighConfidence は厳しすぎるため除外）
    /// ・グラブ半径を広め(0.13m)に設定
    /// ・皿への着地は PlateCollector.PlateIngredient() に一元化
    /// </summary>
    public class IngredientGrabber : MonoBehaviour
    {
        // ──────────────────── Inspector ────────────────────
        [Header("Grab Detection")]
        [Tooltip("つまみ位置からこの距離 (m) 以内の食材をグラブ対象にする")]
        [SerializeField] private float m_grabRadius = 0.13f;
        [Tooltip("グラブ開始の PinchStrength 閾値（高め = 意図的な動作のみ反応）")]
        [SerializeField] private float m_grabStartThreshold   = 0.70f;
        [Tooltip("グラブ維持の PinchStrength 閾値（低め = 少し緩んでもリリースしない）")]
        [SerializeField] private float m_grabReleaseThreshold = 0.45f;
        [Tooltip("コントローラーグリップの閾値 (0〜1)")]
        [SerializeField] private float m_gripThreshold = 0.65f;

        [Header("Debug")]
        [SerializeField] private bool m_showGizmos = true;

        // ──────────────────── 内部状態 ────────────────────
        private OVRHand     m_leftHand,     m_rightHand;
        private OVRSkeleton m_leftSkeleton, m_rightSkeleton;
        private bool        m_handsReady;

        // つまみ位置アンカー（食材の追従先 Transform）
        private Transform m_leftPinchAnchor, m_rightPinchAnchor;

        // 現在グラブ中の食材
        private KyotoIngredient m_leftGrabbed, m_rightGrabbed;

        // 現在のグラブ中フラグ（ヒステリシス状態）
        private bool m_leftIsGrabbing, m_rightIsGrabbing;

        // 食材リスト
        private readonly List<KyotoIngredient> m_ingredients = new();
        private float m_cacheRefreshTimer;

        // 皿コレクター
        private IngredientPlateCollector m_plate;

        // ──────────────────── Unity ────────────────────
        private IEnumerator Start()
        {
            m_leftPinchAnchor  = new GameObject("[LeftPinchAnchor]").transform;
            m_rightPinchAnchor = new GameObject("[RightPinchAnchor]").transform;

            m_plate = FindFirstObjectByType<IngredientPlateCollector>();

            yield return new WaitForSeconds(1f);
            RefreshIngredientCache();

            yield return StartCoroutine(AutoFindHands());
        }

        private void Update()
        {
            m_cacheRefreshTimer += Time.deltaTime;
            if (m_cacheRefreshTimer > 1f)
            {
                RefreshIngredientCache();
                m_cacheRefreshTimer = 0f;
            }

            if (!m_handsReady) return;

            UpdateHand(m_leftHand,  m_leftSkeleton,  m_leftPinchAnchor,
                       OVRInput.Axis1D.PrimaryHandTrigger,
                       ref m_leftGrabbed, ref m_leftIsGrabbing);

            UpdateHand(m_rightHand, m_rightSkeleton, m_rightPinchAnchor,
                       OVRInput.Axis1D.SecondaryHandTrigger,
                       ref m_rightGrabbed, ref m_rightIsGrabbing);
        }

        // ──────────────────── 手のハンドリング ────────────────────
        private void UpdateHand(
            OVRHand hand, OVRSkeleton skeleton, Transform pinchAnchor,
            OVRInput.Axis1D gripAxis,
            ref KyotoIngredient grabbed, ref bool isGrabbing)
        {
            if (hand == null) return;

            // つまみ位置アンカーを更新
            if (hand.IsTracked && skeleton != null)
                pinchAnchor.position = GetPinchPosition(skeleton);

            // ヒステリシス込みのグラブ状態更新
            float strength = GetGrabStrength(hand, gripAxis);
            if (!isGrabbing && strength >= m_grabStartThreshold)
                isGrabbing = true;
            else if (isGrabbing && strength < m_grabReleaseThreshold)
                isGrabbing = false;

            if (grabbed == null)
            {
                // グラブ開始: 握り込んだ瞬間に最近傍食材を探す
                if (isGrabbing)
                {
                    var nearest = FindNearestIngredient(pinchAnchor.position, grabbed);
                    if (nearest != null && nearest.TryGrab(pinchAnchor))
                        grabbed = nearest;
                }
            }
            else
            {
                // リリース: 手が開いたら皿判定して着地またはFloatingに戻す
                if (!isGrabbing)
                {
                    bool overPlate = m_plate != null &&
                                     m_plate.IsOverPlate(grabbed.transform.position);

                    if (overPlate && m_plate != null)
                        m_plate.PlateIngredient(grabbed); // 皿がスロット位置も含め処理
                    else
                        grabbed.Release(false);

                    grabbed = null;
                }
            }
        }

        // ──────────────────── グラブ強度取得 ────────────────────
        /// <summary>
        /// ハンドトラッキング: 人差し指 PinchStrength を返す。
        /// IsTracked のみチェック（IsDataHighConfidence は除外して寛容に）。
        /// コントローラーフォールバックは 0 or 1 に変換して返す。
        /// </summary>
        private float GetGrabStrength(OVRHand hand, OVRInput.Axis1D gripAxis)
        {
            if (hand.IsTracked)
                return hand.GetFingerPinchStrength(OVRHand.HandFinger.Index);

            // コントローラーフォールバック
            float grip = OVRInput.Get(gripAxis);
            return grip;
        }

        // ──────────────────── つまみ位置取得 ────────────────────
        /// <summary>
        /// 親指先と人差し指先の中点 = 実際につまんでいる位置。
        /// ボーンが取れない場合は手の平位置にフォールバック。
        /// </summary>
        private Vector3 GetPinchPosition(OVRSkeleton skeleton)
        {
            if (skeleton == null || skeleton.Bones == null || skeleton.Bones.Count == 0)
                return skeleton != null ? skeleton.transform.position : Vector3.zero;

            Vector3 thumbTip  = Vector3.zero;
            Vector3 indexTip  = Vector3.zero;
            Vector3 wrist     = Vector3.zero;
            Vector3 middle1   = Vector3.zero;
            bool foundThumb   = false, foundIndex = false;
            bool foundWrist   = false, foundMiddle = false;

            foreach (var bone in skeleton.Bones)
            {
                if (bone.Transform == null) continue;
                switch (bone.Id)
                {
                    case OVRSkeleton.BoneId.Hand_ThumbTip:
                        thumbTip  = bone.Transform.position; foundThumb  = true; break;
                    case OVRSkeleton.BoneId.Hand_IndexTip:
                        indexTip  = bone.Transform.position; foundIndex  = true; break;
                    case OVRSkeleton.BoneId.Hand_WristRoot:
                        wrist     = bone.Transform.position; foundWrist  = true; break;
                    case OVRSkeleton.BoneId.Hand_Middle1:
                        middle1   = bone.Transform.position; foundMiddle = true; break;
                }
            }

            // 理想: 親指先 + 人差し指先の中点（実際のつまみ位置）
            if (foundThumb && foundIndex)
                return (thumbTip + indexTip) * 0.5f;

            // フォールバック: 手の平中点
            if (foundWrist && foundMiddle) return (wrist + middle1) * 0.5f;
            if (foundWrist)                return wrist;
            return skeleton.transform.position;
        }

        // ──────────────────── 最近傍食材検索 ────────────────────
        private KyotoIngredient FindNearestIngredient(Vector3 pinchPos, KyotoIngredient exclude)
        {
            float           bestDist = m_grabRadius;
            KyotoIngredient best     = null;

            foreach (var item in m_ingredients)
            {
                if (item == null) continue;
                if (item.CurrentState == KyotoIngredient.State.Plated) continue;
                if (item == m_leftGrabbed || item == m_rightGrabbed) continue;

                float d = Vector3.Distance(item.transform.position, pinchPos);
                if (d < bestDist) { bestDist = d; best = item; }
            }
            return best;
        }

        private void RefreshIngredientCache()
        {
            m_ingredients.Clear();
            m_ingredients.AddRange(FindObjectsByType<KyotoIngredient>(FindObjectsSortMode.None));
        }

        // ──────────────────── OVRHand 自動検索 ────────────────────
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
                    { m_leftHand  = hand; m_leftSkeleton  = skeleton; }
                    else if (skeleton.GetSkeletonType() == OVRSkeleton.SkeletonType.HandRight)
                    { m_rightHand = hand; m_rightSkeleton = skeleton; }
                }
                if (m_leftHand != null && m_rightHand != null)
                {
                    m_handsReady = true;
                    Debug.Log("[IngredientGrabber] 両手トラッキングを検出しました");
                    yield break;
                }
                timeout -= 0.5f;
                yield return new WaitForSeconds(0.5f);
            }
            Debug.LogWarning("[IngredientGrabber] OVRHand が見つかりませんでした。Hand Tracking Building Block をシーンに追加してください。");
        }

        // ──────────────────── Gizmos ────────────────────
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (!m_showGizmos) return;
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.3f);
            if (m_leftPinchAnchor  != null) Gizmos.DrawWireSphere(m_leftPinchAnchor.position,  m_grabRadius);
            if (m_rightPinchAnchor != null) Gizmos.DrawWireSphere(m_rightPinchAnchor.position, m_grabRadius);
        }
#endif
    }
}
