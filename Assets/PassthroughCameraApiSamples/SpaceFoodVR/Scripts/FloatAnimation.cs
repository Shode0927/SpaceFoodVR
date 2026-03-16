// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - 汎用浮遊アニメーション
// 宇宙食オブジェクトをふわふわさせる

using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 任意のオブジェクトにアタッチすることで、
    /// サイン波による上下浮遊＋ゆっくり回転の宇宙食演出を付与する。
    /// </summary>
    public class FloatAnimation : MonoBehaviour
    {
        [Header("Float")]
        [SerializeField] private float m_amplitude = 0.04f;
        [SerializeField] private float m_frequency = 0.5f;

        [Header("Rotation")]
        [SerializeField] private float m_rotateSpeed = 15f;
        [SerializeField] private Vector3 m_rotateAxis = Vector3.up;

        private Vector3 m_originPos;
        private float m_phase;

        private void Start()
        {
            m_originPos = transform.position;
            m_phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Update()
        {
            // 上下浮遊
            float yOffset = Mathf.Sin(Time.time * m_frequency * Mathf.PI * 2f + m_phase) * m_amplitude;
            transform.position = m_originPos + Vector3.up * yOffset;

            // ゆっくり回転
            transform.Rotate(m_rotateAxis, m_rotateSpeed * Time.deltaTime, Space.World);
        }
    }
}
