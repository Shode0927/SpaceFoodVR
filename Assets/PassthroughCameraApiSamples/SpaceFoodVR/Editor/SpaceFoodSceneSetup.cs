// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - エディタ用シーン自動セットアップスクリプト
// Unity メニュー > SpaceFoodVR > Create SpaceFoodVR Scene から実行してください

#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;

namespace PassthroughCameraSamples.SpaceFoodVR.Editor
{
    public static class SpaceFoodSceneSetup
    {
        private const string SCENE_PATH = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/SpaceFoodVR.unity";
        private const string PASSTHROUGH_PREFAB_GUID = "abfaad578d05e4a09838223134c41c46";
        private const string OVR_CAMERA_RIG_GUID   = "126d619cf4daa52469682f85c1378b4a"; // com.meta.xr.sdk.core

        [MenuItem("SpaceFoodVR/Create SpaceFoodVR Scene", priority = 1)]
        public static void CreateScene()
        {
            // 既存シーンを保存
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            // 新シーン作成
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ----- 1. Directional Light -----
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 0.8f;
            light.color = new Color(0.9f, 0.95f, 1f);
            lightGo.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            // ----- 2. OVRCameraRig -----
            var ovrCameraRigPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetDatabase.GUIDToAssetPath(OVR_CAMERA_RIG_GUID));

            GameObject cameraRig;
            if (ovrCameraRigPrefab != null)
            {
                cameraRig = (GameObject)PrefabUtility.InstantiatePrefab(ovrCameraRigPrefab);
                cameraRig.name = "OVRCameraRig";
            }
            else
            {
                // フォールバック: 空のカメラリグ
                cameraRig = new GameObject("OVRCameraRig");
                Debug.LogWarning("[SpaceFoodSetup] OVRCameraRig prefab が見つかりません。手動で追加してください。");
            }

            // ----- 3. PassthroughCameraAccess -----
            var passthroughPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetDatabase.GUIDToAssetPath(PASSTHROUGH_PREFAB_GUID));

            GameObject passthroughGo;
            if (passthroughPrefab != null)
            {
                passthroughGo = (GameObject)PrefabUtility.InstantiatePrefab(passthroughPrefab);
                passthroughGo.name = "PassthroughCameraAccess";
            }
            else
            {
                passthroughGo = new GameObject("PassthroughCameraAccess");
                Debug.LogWarning("[SpaceFoodSetup] PassthroughCameraAccessPrefab が見つかりません。手動で PassthroughCameraAccess コンポーネントを追加してください。");
            }

            // ----- 4. SpaceFoodManager -----
            var managerGo = new GameObject("SpaceFoodManager");
            var manager = managerGo.AddComponent<SpaceFoodManager>();

            // ----- 5. MarkerTracker -----
            var markerGo = new GameObject("MarkerTracker");
            var tracker = markerGo.AddComponent<MarkerTracker>();
            // PassthroughCameraAccess をアサイン
            var pcaComponent = passthroughGo.GetComponentInChildren<Meta.XR.PassthroughCameraAccess>();
            if (pcaComponent != null)
            {
                SerializedObject soTracker = new SerializedObject(tracker);
                soTracker.FindProperty("m_cameraAccess").objectReferenceValue = pcaComponent;
                soTracker.ApplyModifiedProperties();

                SerializedObject soManager = new SerializedObject(manager);
                soManager.FindProperty("m_cameraAccess").objectReferenceValue = pcaComponent;
                soManager.FindProperty("m_markerTracker").objectReferenceValue = tracker;
                soManager.ApplyModifiedProperties();
            }

            // ----- 6. WaterSphereSpawner -----
            var spawnerGo = new GameObject("WaterSphereSpawner");
            spawnerGo.transform.position = new Vector3(0f, 1.2f, 0.6f); // テーブル前方
            var spawner = spawnerGo.AddComponent<WaterSphereSpawner>();

            SerializedObject soSpawner = new SerializedObject(spawner);
            soSpawner.FindProperty("m_spawnCenter").objectReferenceValue = spawnerGo.transform;
            soSpawner.ApplyModifiedProperties();

            SerializedObject soManagerFinal = new SerializedObject(manager);
            soManagerFinal.FindProperty("m_waterSphereSpawner").objectReferenceValue = spawner;
            soManagerFinal.ApplyModifiedProperties();

            // ----- 7. ReturnToStartScene -----
            var returnGo = new GameObject("ReturnToStartScene");
            returnGo.AddComponent<PassthroughCameraSamples.StartScene.ReturnToStartScene>();

            // ----- 8. シーン保存 -----
            var dir = Path.GetDirectoryName(SCENE_PATH);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir!);

            EditorSceneManager.SaveScene(scene, SCENE_PATH);
            AssetDatabase.Refresh();

            // Build Settings に追加
            AddSceneToBuildSettings(SCENE_PATH);

            Debug.Log($"[SpaceFoodSetup] シーンを作成しました: {SCENE_PATH}");
            EditorUtility.DisplayDialog(
                "和宙食VR - セットアップ完了",
                $"SpaceFoodVR シーンを作成しました。\n\n" +
                $"次の手順を完了してください:\n" +
                $"1. WaterSphere プレファブを WaterSphereSpawner に設定\n" +
                $"2. マーカー用の Overlay Prefab を MarkerTracker に設定\n" +
                $"3. OVRHand / OVRSkeleton を WaterSphereSpawner の Left/Right Hand に設定\n" +
                $"   (OVRCameraRig > TrackingSpace > LeftHandAnchor / RightHandAnchor)\n" +
                $"4. File > Build Settings でシーンの順序を確認",
                "OK");
        }

        [MenuItem("SpaceFoodVR/Add Tea Room to Current Scene", priority = 3)]
        public static void AddTeaRoom()
        {
            var go = new GameObject("TeaRoomBuilder");
            go.AddComponent<TeaRoomBuilder>();
            UnityEditor.Selection.activeGameObject = go;
            Debug.Log("[SpaceFoodSetup] TeaRoomBuilder を追加しました。Inspector の 'Rebuild Tea Room' を押してください。");
        }

        [MenuItem("SpaceFoodVR/Create WaterSphere Prefab", priority = 2)]
        public static void CreateWaterSpherePrefab()
        {
            const string prefabPath = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs/WaterSphere.prefab";

            // 球体GameObject作成
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "WaterSphere";
            go.transform.localScale = Vector3.one * 0.08f; // 8cm球

            // WaterSphereコンポーネント追加
            var ws = go.AddComponent<WaterSphere>();

            // シェーダー適用
            var shader = Shader.Find("SpaceFoodVR/WaterSphere");
            if (shader != null)
            {
                var mat = new Material(shader);
                mat.name = "WaterSphereMat";
                AssetDatabase.CreateAsset(mat,
                    "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Materials/WaterSphere.mat");

                var rend = go.GetComponent<Renderer>();
                rend.sharedMaterial = mat;

                SerializedObject soWs = new SerializedObject(ws);
                soWs.FindProperty("m_renderer").objectReferenceValue = rend;
                soWs.ApplyModifiedProperties();
            }

            // プレファブとして保存
            var dir = Path.GetDirectoryName(prefabPath);
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir!);

            PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
            Object.DestroyImmediate(go);
            AssetDatabase.Refresh();

            Debug.Log($"[SpaceFoodSetup] WaterSphere プレファブを作成しました: {prefabPath}");
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            var buildScenes = EditorBuildSettings.scenes;
            foreach (var s in buildScenes)
            {
                if (s.path == scenePath) return; // 既に追加済み
            }

            var newScenes = new EditorBuildSettingsScene[buildScenes.Length + 1];
            System.Array.Copy(buildScenes, newScenes, buildScenes.Length);
            newScenes[buildScenes.Length] = new EditorBuildSettingsScene(scenePath, true);
            EditorBuildSettings.scenes = newScenes;
        }
    }
}
#endif
