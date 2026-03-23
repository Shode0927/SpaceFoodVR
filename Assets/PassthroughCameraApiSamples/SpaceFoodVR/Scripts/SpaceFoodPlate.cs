// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 宇宙食の皿管理

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 宇宙食の「皿」コンポーネント。
    ///
    /// SpaceFoodManager から RegisterFoods() を呼ぶと、
    /// 指定した食べ物を時間差で皿上スロットへ引き寄せる。
    ///
    /// スロット位置は皿中心を基準に円形に配置。
    /// 皿自体はシーンで任意の位置に置く（テーブルに合わせて Transform を調整）。
    /// </summary>
    public class SpaceFoodPlate : MonoBehaviour
    {
        // ──────────────────── Inspector ────────────────────
        [Header("Slot Layout")]
        [Tooltip("皿上スロットの配置半径 (m)。食べ物が1個の場合は中央")]
        [SerializeField] private float m_slotRadius = 0.07f;
        [Tooltip("皿面からの浮遊高さ (m)")]
        [SerializeField] private float m_slotHeight = 0.05f;

        [Header("Attract Timing")]
        [Tooltip("シーン開始後、最初の食べ物を引き寄せるまでの遅延 (s)")]
        [SerializeField] private float m_initialDelay = 2.5f;
        [Tooltip("食べ物ごとの引き寄せ間隔 (s)")]
        [SerializeField] private float m_attractInterval = 1.8f;

        // ──────────────────── 内部状態 ────────────────────
        private List<SpaceFoodItem> m_foods = new();

        // ──────────────────── Public API ────────────────────
        /// <summary>
        /// SpaceFoodManager から食べ物リストを登録。登録後、自動で皿へ引き寄せシーケンス開始。
        /// </summary>
        public void RegisterFoods(List<SpaceFoodItem> foods)
        {
            m_foods = foods;
            StartCoroutine(AttractionSequence());
        }

        // ──────────────────── Private ────────────────────
        private IEnumerator AttractionSequence()
        {
            yield return new WaitForSeconds(m_initialDelay);

            for (int i = 0; i < m_foods.Count; i++)
            {
                if (m_foods[i] == null) continue;

                Vector3 slotPos = CalcSlotPos(i, m_foods.Count);
                m_foods[i].AttractToPlate(slotPos);

                if (i < m_foods.Count - 1)
                    yield return new WaitForSeconds(m_attractInterval);
            }
        }

        /// <summary>
        /// idx 番目のスロット座標を計算。
        /// 食べ物が1個なら中央、複数なら等間隔に円形配置。
        /// </summary>
        private Vector3 CalcSlotPos(int idx, int total)
        {
            if (total <= 1)
                return transform.position + Vector3.up * m_slotHeight;

            float angle  = (float)idx / total * 360f;
            Vector3 radial = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * m_slotRadius;
            return transform.position + radial + Vector3.up * m_slotHeight;
        }

        // ──────────────────── Gizmos ────────────────────
        private void OnDrawGizmosSelected()
        {
            int count = (m_foods != null && m_foods.Count > 0) ? m_foods.Count : 3;

            // スロット位置を黄色球で表示
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.6f);
            for (int i = 0; i < count; i++)
                Gizmos.DrawSphere(CalcSlotPos(i, count), 0.015f);

            // 皿の範囲を薄いディスクで表示
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.15f);
            Gizmos.DrawWireSphere(transform.position, m_slotRadius + 0.04f);
        }
    }
}
