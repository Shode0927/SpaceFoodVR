// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - シーン統括マネージャー

using System.Collections;
using System.Collections.Generic;
using Meta.XR;
using UnityEngine;

namespace PassthroughCameraSamples.SpaceFoodVR
{
    /// <summary>
    /// 和宙食VRシーンの全体管理。
    /// PassthroughCameraAccess・MarkerTracker・WaterSphereSpawner は
    /// シーン内から自動検索するため Inspector での手動設定不要。
    /// </summary>
    public class SpaceFoodManager : MonoBehaviour
    {
        [Header("Space Ambience (Optional)")]
        [SerializeField] private ParticleSystem m_spaceParticles;
        [SerializeField] private GameObject[] m_floatingFoodPrefabs;
        [SerializeField] private float m_foodSpawnRadius = 0.6f;
        [SerializeField] private int m_foodCount = 3;

        [Header("Space Food Plate (Optional)")]
        [Tooltip("皿オブジェクト。セットすると食べ物を自動的に皿へ引き寄せる")]
        [SerializeField] private SpaceFoodPlate m_plate;

        [Header("UI (Optional)")]
        [SerializeField] private UnityEngine.UI.Text m_statusText;

        // 自動検索で取得
        private PassthroughCameraAccess m_cameraAccess;
        private MarkerTracker m_markerTracker;
        private WaterSphereSpawner m_waterSphereSpawner;

        private bool m_isReady;
        private readonly List<GameObject> m_spawnedFoods = new();

        private IEnumerator Start()
        {
            SetStatus("初期化中...");

            // PassthroughCameraAccess を自動検索
            m_cameraAccess = FindFirstObjectByType<PassthroughCameraAccess>();
            if (m_cameraAccess == null)
            {
                SetStatus("[エラー] PassthroughCameraAccess がシーンに見つかりません");
                Debug.LogError("[SpaceFoodVR] PassthroughCameraAccess をシーンに追加してください");
                yield break;
            }

            // PassthroughCameraAccess プレファブ内のサンプルUI（許可表示パネル等）を非表示
            foreach (var canvas in m_cameraAccess.GetComponentsInChildren<Canvas>(true))
                canvas.gameObject.SetActive(false);

            // MarkerTracker / WaterSphereSpawner も自動検索
            m_markerTracker = FindFirstObjectByType<MarkerTracker>();
            m_waterSphereSpawner = FindFirstObjectByType<WaterSphereSpawner>();

            // MarkerTracker に CameraAccess を自動セット
            if (m_markerTracker != null)
                m_markerTracker.SetCameraAccess(m_cameraAccess);

            SetStatus("カメラ起動待機中...");
            while (!m_cameraAccess.IsPlaying)
            {
                // 待機中も毎フレームUI非表示を維持（許可後に再表示される場合に対応）
                foreach (var canvas in m_cameraAccess.GetComponentsInChildren<Canvas>(true))
                    canvas.gameObject.SetActive(false);
                yield return null;
            }

            // 起動完了後も念のため非表示
            foreach (var canvas in m_cameraAccess.GetComponentsInChildren<Canvas>(true))
                canvas.gameObject.SetActive(false);

            SetStatus("カメラ起動完了。宇宙食体験を準備中...");

            SpawnFloatingFoods();

            if (m_spaceParticles != null)
                m_spaceParticles.Play();

            m_isReady = true;
            SetStatus("体験中 - 水の球を指でつついてみてください！");
        }

        private void Update()
        {
            if (!m_isReady) return;

            // A / インデックスピンチ → マーカートラッキング ON/OFF
            if (InputManager.IsButtonADownOrPinchStarted())
            {
                if (m_markerTracker != null)
                {
                    m_markerTracker.enabled = !m_markerTracker.enabled;
                    SetStatus(m_markerTracker.enabled ? "マーカートラッキング ON" : "OFF");
                }
            }

            // B / ミドルフィンガーピンチ → 宇宙食の再スポーン
            if (InputManager.IsButtonBDownOrMiddleFingerPinchStarted())
                RespawnFoods();
        }

        private void SpawnFloatingFoods()
        {
            if (m_floatingFoodPrefabs == null || m_floatingFoodPrefabs.Length == 0) return;

            Vector3 center = Camera.main != null
                ? Camera.main.transform.position + Camera.main.transform.forward * 0.6f
                : transform.position;

            var foodItems = new List<SpaceFoodItem>();

            for (int i = 0; i < m_foodCount; i++)
            {
                float angle = ((float)i / m_foodCount - 0.5f) * 120f;
                var prefab = m_floatingFoodPrefabs[i % m_floatingFoodPrefabs.Length];
                if (prefab == null) continue;

                Vector3 offset = Quaternion.Euler(0, angle, 0) * Vector3.forward * m_foodSpawnRadius;
                offset.y = Random.Range(-0.1f, 0.15f);

                var food = Instantiate(prefab, center + offset, Quaternion.identity);

                // SpaceFoodItem があれば優先使用、なければ FloatAnimation にフォールバック
                var item = food.GetComponent<SpaceFoodItem>();
                if (item == null)
                    item = food.AddComponent<SpaceFoodItem>();
                foodItems.Add(item);

                m_spawnedFoods.Add(food);
            }

            // 皿がセットされていれば食べ物を登録（皿が自動引き寄せを管理）
            if (m_plate != null)
                m_plate.RegisterFoods(foodItems);
        }

        private void RespawnFoods()
        {
            foreach (var f in m_spawnedFoods)
                if (f != null) Destroy(f);
            m_spawnedFoods.Clear();
            SpawnFloatingFoods();
            SetStatus("宇宙食を再配置しました");
        }

        private void SetStatus(string msg)
        {
            Debug.Log($"[SpaceFoodVR] {msg}");
            if (m_statusText != null)
                m_statusText.text = msg;
        }
    }
}
