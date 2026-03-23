// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 京都の春食材（桜・筍・木の芽）1個の状態管理

using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 宇宙空間に漂う京都の春食材1個のライフサイクル管理。
    ///
    /// Floating  … 宇宙空間をふわふわ漂う
    /// Grabbed   … 手に追従（ふわふわ演出は継続）
    /// Plated    … 皿に入った（ふわふわ継続、食材として皿上に残る）
    ///
    /// IngredientGrabber から TryGrab / Release を呼ぶ。
    /// </summary>
    public class KyotoIngredient : MonoBehaviour
    {
        public enum State { Floating, Grabbed, Plated }

        // ─── 食材の種類（インスペクタで設定・Prefab名と対応） ───
        public enum IngredientType { Sakura, Takenoko, Kinome }

        // ──────────────────── Inspector ────────────────────
        [Header("Identity")]
        [SerializeField] private IngredientType m_type = IngredientType.Sakura;
        [SerializeField] private string m_displayName = "桜";

        [Header("Floating Animation")]
        [Tooltip("宇宙空間での上下振幅 (m)")]
        [SerializeField] private float m_floatAmplitude  = 0.05f;
        [Tooltip("皿上・グラブ中の上下振幅 (m) — 控えめに")]
        [SerializeField] private float m_heldAmplitude   = 0.012f;
        [Tooltip("浮遊周波数 (Hz)")]
        [SerializeField] private float m_floatFrequency  = 0.42f;
        [Tooltip("回転速度 (deg/s)")]
        [SerializeField] private float m_rotateSpeed     = 22f;
        [Tooltip("回転軸")]
        [SerializeField] private Vector3 m_rotateAxis    = new Vector3(0.08f, 1f, 0.06f);

        [Header("Grab")]
        [Tooltip("手の平への追従速度")]
        [SerializeField] private float m_grabFollowSpeed = 14f;

        [Header("Plate Landing")]
        [Tooltip("皿着地時のスケール強調パルスの大きさ")]
        [SerializeField] private float m_landPulseScale  = 1.25f;
        [Tooltip("着地パルスの減衰速度")]
        [SerializeField] private float m_landPulseFade   = 6f;

        // ──────────────────── 内部状態 ────────────────────
        private State     m_state   = State.Floating;
        private Vector3   m_basePos;
        private float     m_phase;
        private Transform m_grabAnchor;     // グラブ中の手の平アンカー
        private Vector3   m_naturalScale;
        private float     m_currentPulse;   // 着地演出スケール

        public State          CurrentState => m_state;
        public IngredientType Type         => m_type;
        public string         DisplayName  => m_displayName;

        /// <summary>皿に着地したときに発火。</summary>
        public event System.Action<KyotoIngredient> OnPlated;

        // ──────────────────── Unity ────────────────────
        private void Start()
        {
            m_basePos      = transform.position;
            m_phase        = Random.Range(0f, Mathf.PI * 2f);
            m_naturalScale = transform.localScale;
        }

        private void Update()
        {
            // 着地パルス減衰
            if (m_currentPulse > 0f)
            {
                m_currentPulse = Mathf.Lerp(m_currentPulse, 0f, Time.deltaTime * m_landPulseFade);
                transform.localScale = m_naturalScale * (1f + m_currentPulse * (m_landPulseScale - 1f));
            }

            switch (m_state)
            {
                case State.Floating:
                    ApplyFloat(m_basePos, m_floatAmplitude);
                    ApplyRotate();
                    break;

                case State.Grabbed:
                    if (m_grabAnchor == null) { Release(false); return; }
                    // ベース座標を手の平へ Lerp
                    m_basePos = Vector3.Lerp(m_basePos, m_grabAnchor.position,
                                             Time.deltaTime * m_grabFollowSpeed);
                    // 手元でも揺れを継続（シースルー越しに揺れている演出）
                    ApplyFloat(m_basePos, m_heldAmplitude);
                    ApplyRotate();
                    break;

                case State.Plated:
                    // 盛り付け後は静止（位置・回転ともに固定）
                    transform.position = m_basePos;
                    break;
            }
        }

        // ──────────────────── Public API ────────────────────
        /// <summary>
        /// IngredientGrabber から呼ぶ。Plated 状態では掴めない。
        /// </summary>
        public bool TryGrab(Transform handPalmAnchor)
        {
            if (m_state == State.Plated) return false;
            m_state      = State.Grabbed;
            m_grabAnchor = handPalmAnchor;
            return true;
        }

        /// <summary>
        /// グラブ解除。
        /// overPlate=false → Floating に戻る。
        /// overPlate=true  → 皿着地（Plated）。fixedPlatePos を指定すると盛り付け位置に固定。
        /// </summary>
        public void Release(bool overPlate, Vector3 fixedPlatePos = default)
        {
            m_grabAnchor = null;

            if (overPlate)
            {
                m_state        = State.Plated;
                // fixedPlatePos が指定されていればそこに固定、なければ現在位置
                m_basePos      = fixedPlatePos != default ? fixedPlatePos : transform.position;
                m_currentPulse = 1f;
                Debug.Log($"[KyotoIngredients] {m_displayName} を皿に入れました");
                OnPlated?.Invoke(this);
            }
            else
            {
                m_state   = State.Floating;
                m_basePos = transform.position;
            }
        }

        // ──────────────────── Private ────────────────────
        private void ApplyFloat(Vector3 basePos, float amplitude)
        {
            float y = Mathf.Sin(Time.time * m_floatFrequency * Mathf.PI * 2f + m_phase) * amplitude;
            transform.position = basePos + Vector3.up * y;
        }

        private void ApplyRotate()
        {
            transform.Rotate(m_rotateAxis.normalized, m_rotateSpeed * Time.deltaTime, Space.World);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.8f, 0.4f);
            Gizmos.DrawWireSphere(transform.position, 0.05f);
        }
#endif
    }
}
