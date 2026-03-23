// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 京都食材の皿着地判定・盛り付け位置管理・コンプリート演出

using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 手元の皿エリアを管理する。
    ///
    /// 【盛り付け位置の固定】
    /// 食材タイプごとに皿上の盛り付けスロット位置（ローカルオフセット）を定義。
    /// PlateIngredient() が呼ばれたとき、スロット位置を KyotoIngredient.Release() に渡し、
    /// ふわふわの基準座標をそこに固定する（回転・微小振幅は継続）。
    /// </summary>
    public class IngredientPlateCollector : MonoBehaviour
    {
        // ──────────────────── Inspector ────────────────────
        [Header("Plate Zone")]
        [Tooltip("皿への着地判定半径 (m)。皿の Transform 中心からの XZ 距離")]
        [SerializeField] private float m_plateRadius = 0.15f;
        [Tooltip("着地判定の高さ許容範囲 (m)。皿より高すぎる位置はスキップ")]
        [SerializeField] private float m_heightTolerance = 0.30f;

        [Header("Plating Slots")]
        [Tooltip("桜の盛り付けスロット位置（皿中心からのローカルオフセット）")]
        [SerializeField] private Vector3 m_sakuraSlot   = new Vector3(-0.04f, 0.03f,  0.03f);
        [Tooltip("筍の盛り付けスロット位置（皿中心からのローカルオフセット）")]
        [SerializeField] private Vector3 m_takenokoSlot = new Vector3( 0.05f, 0.03f, -0.02f);
        [Tooltip("木の芽の盛り付けスロット位置（皿中心からのローカルオフセット）")]
        [SerializeField] private Vector3 m_kinomeSlot   = new Vector3( 0.00f, 0.03f,  0.05f);

        [Header("Completion")]
        [Tooltip("完了に必要な食材数")]
        [SerializeField] private int m_totalIngredients = 3;
        [Tooltip("完了メッセージ表示時間 (s)")]
        [SerializeField] private float m_messageDisplayTime = 8f;

        [Header("UI (Optional)")]
        [Tooltip("完了メッセージを表示する TextMesh。なければデバッグログのみ")]
        [SerializeField] private TextMesh m_completeTextMesh;
        [Tooltip("食材カウント表示 TextMesh (Optional)")]
        [SerializeField] private TextMesh m_countTextMesh;

        [Header("Complete FX (Optional)")]
        [SerializeField] private ParticleSystem m_completeFX;
        [SerializeField] private AudioSource    m_completeSound;

        // ──────────────────── 内部状態 ────────────────────
        private readonly HashSet<KyotoIngredient> m_platedIngredients = new();
        private bool m_complete;

        // ──────────────────── Public API ────────────────────
        /// <summary>
        /// IngredientGrabber から呼ぶ。
        /// worldPos が皿エリア内かどうかを返す（リリース前に確認）。
        /// </summary>
        public bool IsOverPlate(Vector3 worldPos)
        {
            float heightDiff = worldPos.y - transform.position.y;
            if (heightDiff > m_heightTolerance || heightDiff < -0.05f) return false;

            Vector3 selfXZ   = new Vector3(transform.position.x, 0, transform.position.z);
            Vector3 targetXZ = new Vector3(worldPos.x, 0, worldPos.z);
            return Vector3.Distance(selfXZ, targetXZ) < m_plateRadius;
        }

        /// <summary>
        /// IngredientGrabber から食材を皿に乗せるときに呼ぶ。
        /// スロット位置を計算して KyotoIngredient.Release() に渡し、盛り付け位置に固定する。
        /// </summary>
        public void PlateIngredient(KyotoIngredient ingredient)
        {
            if (m_complete || ingredient == null) return;
            if (m_platedIngredients.Contains(ingredient)) return; // 重複防止

            // 食材タイプに応じたスロット位置（ワールド座標）
            Vector3 slotWorld = GetSlotWorldPos(ingredient.Type);

            // 食材を盛り付け固定位置でリリース
            ingredient.Release(true, slotWorld);

            m_platedIngredients.Add(ingredient);
            int count = m_platedIngredients.Count;
            Debug.Log($"[KyotoIngredients] {ingredient.DisplayName} を皿に！ ({count}/{m_totalIngredients})");

            UpdateCountDisplay(count);

            if (count >= m_totalIngredients)
                StartCoroutine(TriggerComplete());
        }

        // ──────────────────── Private ────────────────────
        private Vector3 GetSlotWorldPos(KyotoIngredient.IngredientType type)
        {
            Vector3 localOffset = type switch
            {
                KyotoIngredient.IngredientType.Sakura   => m_sakuraSlot,
                KyotoIngredient.IngredientType.Takenoko => m_takenokoSlot,
                KyotoIngredient.IngredientType.Kinome   => m_kinomeSlot,
                _                                       => Vector3.up * 0.03f,
            };
            return transform.position + transform.TransformDirection(localOffset);
        }

        private void UpdateCountDisplay(int count)
        {
            if (m_countTextMesh == null) return;
            m_countTextMesh.text = $"{count} / {m_totalIngredients}";
        }

        private IEnumerator TriggerComplete()
        {
            m_complete = true;
            Debug.Log("[KyotoIngredients] ✨ すべての春の食材を皿に入れました！");

            if (m_completeFX    != null) m_completeFX.Play();
            if (m_completeSound != null) m_completeSound.Play();

            yield return new WaitForSeconds(0.5f);
            ShowCompleteMessage();

            yield return new WaitForSeconds(m_messageDisplayTime);
            if (m_completeTextMesh != null)
                m_completeTextMesh.gameObject.SetActive(false);
        }

        private void ShowCompleteMessage()
        {
            const string msg =
                "ゴーグルをはずしてください\n" +
                "春の京都の味が\n" +
                "お手元に用意されています";

            Debug.Log($"[KyotoIngredients] {msg.Replace("\n", " ")}");

            if (m_completeTextMesh != null)
            {
                m_completeTextMesh.text = msg;
                m_completeTextMesh.gameObject.SetActive(true);
            }
        }

        // ──────────────────── Gizmos ────────────────────
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            // 皿エリア
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.35f);
            DrawFlatCircle(transform.position, m_plateRadius, 32);
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.1f);
            DrawFlatCircle(transform.position + Vector3.up * m_heightTolerance, m_plateRadius, 32);

            // 盛り付けスロット（食材ごとに色分け）
            DrawSlot(m_sakuraSlot,   new Color(1f, 0.6f, 0.75f, 0.8f), "桜");
            DrawSlot(m_takenokoSlot, new Color(0.9f, 0.85f, 0.4f, 0.8f), "筍");
            DrawSlot(m_kinomeSlot,   new Color(0.3f, 0.9f, 0.3f, 0.8f), "木の芽");
        }

        private void DrawSlot(Vector3 localOffset, Color color, string label)
        {
            Vector3 world = transform.position + transform.TransformDirection(localOffset);
            Gizmos.color = color;
            Gizmos.DrawSphere(world, 0.018f);
            UnityEditor.Handles.Label(world + Vector3.up * 0.03f, label);
        }

        private static void DrawFlatCircle(Vector3 center, float radius, int segments)
        {
            float step = Mathf.PI * 2f / segments;
            for (int i = 0; i < segments; i++)
            {
                float a0 = step * i, a1 = step * (i + 1);
                Vector3 p0 = center + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * radius;
                Vector3 p1 = center + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * radius;
                Gizmos.DrawLine(p0, p1);
            }
        }
#endif
    }
}
