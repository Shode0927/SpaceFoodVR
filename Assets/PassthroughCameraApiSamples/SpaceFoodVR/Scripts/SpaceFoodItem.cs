// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 宇宙食1個の状態管理

using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 宇宙食1個のライフサイクルを管理する状態機械。
    ///
    /// Floating  … スポーン後、宇宙空間をふわふわ漂う
    /// Attracted … SpaceFoodPlate から呼ばれ、皿スロットへ滑らかに引き寄せられる
    /// Landed    … 皿の上で微小浮遊。HMD（口元）が近づくと BeingEaten へ
    /// BeingEaten… ふわふわ演出を継続しつつスケールをゼロへ縮小（食べる演出）
    /// Done      … 縮小完了 → Destroy
    ///
    /// 「食べる」判定はデフォルトで HMD 距離ベース。
    /// シースルー（LocalPassthroughController）は常に動作しているため追加実装不要。
    /// </summary>
    public class SpaceFoodItem : MonoBehaviour
    {
        public enum State { Floating, Attracted, Landed, BeingEaten, Done }

        // ──────────────────── Inspector ────────────────────
        [Header("Floating Animation")]
        [Tooltip("Floating 状態での上下振幅 (m)")]
        [SerializeField] private float m_floatAmplitude  = 0.04f;
        [Tooltip("Landed 状態での上下振幅 (m) — 皿上なので控えめに")]
        [SerializeField] private float m_landedAmplitude = 0.012f;
        [Tooltip("浮遊周波数 (Hz)")]
        [SerializeField] private float m_floatFrequency  = 0.45f;

        [Header("Rotation")]
        [Tooltip("回転速度 (deg/s)")]
        [SerializeField] private float  m_rotateSpeed = 18f;
        [Tooltip("回転軸（正規化不要）")]
        [SerializeField] private Vector3 m_rotateAxis = new Vector3(0.08f, 1f, 0.04f);

        [Header("Attraction to Plate")]
        [Tooltip("皿への引き寄せ Lerp 速度")]
        [SerializeField] private float m_attractSpeed = 1.2f;
        [Tooltip("着地判定距離 (m)")]
        [SerializeField] private float m_landThreshold = 0.008f;

        [Header("Eat Detection")]
        [Tooltip("口元判定距離 (m)。HMD がこの距離以内で Landed → BeingEaten")]
        [SerializeField] private float m_eatDistance = 0.28f;

        [Header("Eat FX")]
        [Tooltip("スケールゼロまでの縮小時間 (s)")]
        [SerializeField] private float m_shrinkDuration = 1.5f;
        [Tooltip("食べる演出のパーティクル (Optional)")]
        [SerializeField] private ParticleSystem m_eatParticles;

        // ──────────────────── 内部状態 ────────────────────
        private State   m_state    = State.Floating;
        private Vector3 m_basePos;           // ふわふわの基準座標（移動に追従）
        private float   m_phase;             // サイン波の初期位相（食べ物ごとにランダム）

        private Vector3 m_plateTarget;       // 皿スロットのワールド座標
        private float   m_eatTimer;
        private Vector3 m_scaleAtEatStart;

        private Transform m_headTransform;   // HMD カメラ（口元判定用）

        public State CurrentState => m_state;

        // ──────────────────── Unity ────────────────────
        private void Start()
        {
            m_basePos        = transform.position;
            m_phase          = Random.Range(0f, Mathf.PI * 2f);
            m_headTransform  = Camera.main != null ? Camera.main.transform : null;
        }

        private void Update()
        {
            switch (m_state)
            {
                case State.Floating:
                    ApplyFloat(m_floatAmplitude);
                    ApplyRotate();
                    break;

                case State.Attracted:
                    // ベース座標を皿方向へ Lerp
                    m_basePos = Vector3.Lerp(m_basePos, m_plateTarget,
                                            Time.deltaTime * m_attractSpeed);
                    // 引き寄せ中も振幅をやや落としながら浮遊継続
                    ApplyFloat(m_floatAmplitude * 0.55f);
                    ApplyRotate();
                    // 着地判定
                    if (Vector3.Distance(m_basePos, m_plateTarget) < m_landThreshold)
                    {
                        m_basePos = m_plateTarget;
                        m_state   = State.Landed;
                    }
                    break;

                case State.Landed:
                    ApplyFloat(m_landedAmplitude);
                    ApplyRotate();
                    CheckEatDistance();
                    break;

                case State.BeingEaten:
                    // ふわふわ演出は継続（シースルー越しに揺れ続ける）
                    ApplyFloat(m_landedAmplitude);
                    ApplyRotate();
                    // スケール縮小
                    m_eatTimer += Time.deltaTime;
                    float t = Mathf.Clamp01(m_eatTimer / m_shrinkDuration);
                    // easeInCubic で最後に素早く消える
                    transform.localScale = Vector3.Lerp(m_scaleAtEatStart, Vector3.zero, t * t * t);
                    if (t >= 1f)
                        m_state = State.Done;
                    break;

                case State.Done:
                    Destroy(gameObject);
                    break;
            }
        }

        // ──────────────────── Public API ────────────────────
        /// <summary>SpaceFoodPlate から呼ぶ。皿スロット位置へ引き寄せ開始。</summary>
        public void AttractToPlate(Vector3 slotWorldPos)
        {
            m_plateTarget = slotWorldPos;
            m_state       = State.Attracted;
        }

        // ──────────────────── Private ────────────────────
        private void ApplyFloat(float amplitude)
        {
            float yOffset = Mathf.Sin(Time.time * m_floatFrequency * Mathf.PI * 2f + m_phase) * amplitude;
            transform.position = m_basePos + Vector3.up * yOffset;
        }

        private void ApplyRotate()
        {
            transform.Rotate(m_rotateAxis.normalized, m_rotateSpeed * Time.deltaTime, Space.World);
        }

        private void CheckEatDistance()
        {
            if (m_headTransform == null) return;
            if (Vector3.Distance(transform.position, m_headTransform.position) < m_eatDistance)
                BeginEat();
        }

        private void BeginEat()
        {
            m_state           = State.BeingEaten;
            m_eatTimer        = 0f;
            m_scaleAtEatStart = transform.localScale;
            // パーティクル演出（セットされていれば）
            if (m_eatParticles != null)
                m_eatParticles.Play();
            Debug.Log($"[SpaceFoodVR] {gameObject.name} を食べました！");
        }
    }
}
