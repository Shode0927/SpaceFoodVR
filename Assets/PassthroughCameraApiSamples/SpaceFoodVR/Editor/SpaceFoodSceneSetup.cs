// Copyright (c) Meta Platforms, Inc. and affiliates.
// 和宙食VR - エディタ用シーン自動セットアップスクリプト
// Unity メニュー > SpaceFoodVR > Create SpaceFoodVR Scene から実行してください

#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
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

        // ─────────────────────────────────────────────────────────────────
        // 局所パススルー（手元だけパススルー）セットアップ
        // ─────────────────────────────────────────────────────────────────

        [MenuItem("SpaceFoodVR/Add Local Passthrough (手元だけパススルー)", priority = 4)]
        public static void AddLocalPassthrough()
        {
            // 既に存在する場合はスキップ
            var existing = Object.FindFirstObjectByType<LocalPassthroughController>();
            if (existing != null)
            {
                UnityEditor.Selection.activeGameObject = existing.gameObject;
                EditorUtility.DisplayDialog(
                    "局所パススルー",
                    "LocalPassthroughController は既にシーンに存在します。\n\nInspector で境界Y座標を調整してください。",
                    "OK");
                return;
            }

            // OVRCameraRig を検索して同じGameObjectに追加（なければ新規）
            GameObject targetGo = null;
            var ovrRig = Object.FindFirstObjectByType<OVRCameraRig>();
            if (ovrRig != null)
            {
                targetGo = ovrRig.gameObject;
                Debug.Log("[SpaceFoodSetup] OVRCameraRig に LocalPassthroughController を追加します。");
            }
            else
            {
                targetGo = new GameObject("LocalPassthrough");
                Debug.LogWarning("[SpaceFoodSetup] OVRCameraRig が見つかりませんでした。新規 GameObject を作成しました。");
            }

            // OVRPassthroughLayer が存在しない場合は追加
            var ptLayer = targetGo.GetComponent<OVRPassthroughLayer>();
            if (ptLayer == null)
            {
                ptLayer = targetGo.AddComponent<OVRPassthroughLayer>();
                Debug.Log("[SpaceFoodSetup] OVRPassthroughLayer を追加しました。");
            }

            // LocalPassthroughController を追加
            var controller = targetGo.AddComponent<LocalPassthroughController>();
            UnityEditor.Selection.activeGameObject = targetGo;

            // OVRManager の Insight Passthrough 有効化を促す
            var ovrManager = Object.FindFirstObjectByType<OVRManager>();
            if (ovrManager != null)
            {
                var so = new SerializedObject(ovrManager);
                // insightPassthroughEnabled プロパティを有効にする
                var prop = so.FindProperty("_isInsightPassthroughEnabled");
                if (prop != null)
                {
                    prop.boolValue = true;
                    so.ApplyModifiedProperties();
                    Debug.Log("[SpaceFoodSetup] OVRManager.InsightPassthrough を有効化しました。");
                }
            }

            Debug.Log("[SpaceFoodSetup] 局所パススルーのセットアップ完了。");
            EditorUtility.DisplayDialog(
                "局所パススルー - セットアップ完了",
                "LocalPassthroughController を追加しました。\n\n" +
                "【調整方法】\n" +
                "Inspector の「パススルー/VR 境界」で\n" +
                "  Passthrough Top Y … パススルーが消え始める高さ（ワールドY）\n" +
                "  VR Full Y        … 完全にVR空間になる高さ（ワールドY）\n" +
                "を着席した参加者のテーブル面（約Y=0.7〜0.8）に合わせて調整してください。\n\n" +
                "【確認事項】\n" +
                "・OVRManager > Insight Passthrough が有効になっていること\n" +
                "・Project Settings > XR Plug-in Management > Passthrough が有効なこと",
                "OK");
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

        // ─────────────────────────────────────────────────────────────────
        // 宇宙食 3 種 Prefab 生成
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// にこごり・茶碗蒸し・椀物 の 3 種プレースホルダー Prefab を生成する。
        /// 各 Prefab に SpaceFoodItem がアタッチ済み。
        /// 3D モデルが用意できたら Mesh を差し替えるだけで OK。
        /// </summary>
        [MenuItem("SpaceFoodVR/Create Space Food Prefabs (3種)", priority = 5)]
        public static void CreateSpaceFoodPrefabs()
        {
            const string prefabDir = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs";
            const string matDir    = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Materials";

            if (!Directory.Exists(prefabDir)) Directory.CreateDirectory(prefabDir);
            if (!Directory.Exists(matDir))    Directory.CreateDirectory(matDir);

            // 3 種類の定義
            var foods = new (string name, PrimitiveType shape, Color color, Vector3 scale)[]
            {
                // にこごり — 角型の半透明ゼリー（Cube）
                ("SpaceFood_Nikogori",     PrimitiveType.Cube,     new Color(0.65f, 0.80f, 0.90f, 0.75f), new Vector3(0.06f, 0.03f, 0.06f)),
                // 茶碗蒸し — 丸い器（Cylinder）
                ("SpaceFood_Chawanmushi", PrimitiveType.Cylinder,  new Color(0.88f, 0.75f, 0.40f, 0.90f), new Vector3(0.055f, 0.025f, 0.055f)),
                // 椀物の具（毬麩など）— 球
                ("SpaceFood_Wanmono",     PrimitiveType.Sphere,    new Color(0.90f, 0.55f, 0.30f, 0.85f), new Vector3(0.05f, 0.05f, 0.05f)),
            };

            foreach (var (foodName, shape, color, scale) in foods)
            {
                string prefabPath = $"{prefabDir}/{foodName}.prefab";

                // プリミティブ生成
                var go = GameObject.CreatePrimitive(shape);
                go.name = foodName;
                go.transform.localScale = scale;

                // マテリアル（Standard 半透明）
                var mat = new Material(Shader.Find("Standard"))
                {
                    name  = foodName + "_Mat",
                    color = color,
                };
                // 半透明設定
                mat.SetFloat("_Mode",    3);
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite",   0);
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.SetFloat("_Glossiness", 0.85f);
                mat.renderQueue = 3000;

                string matPath = $"{matDir}/{foodName}_Mat.mat";
                AssetDatabase.CreateAsset(mat, matPath);
                go.GetComponent<Renderer>().sharedMaterial = mat;

                // SpaceFoodItem アタッチ
                go.AddComponent<SpaceFoodItem>();

                // Prefab 保存
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                Object.DestroyImmediate(go);

                Debug.Log($"[SpaceFoodSetup] {foodName} Prefab を作成しました: {prefabPath}");
            }

            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "宇宙食 Prefab 作成完了",
                "3 種類の宇宙食 Prefab を作成しました。\n\n" +
                $"保存先: {prefabDir}\n\n" +
                "【次のステップ】\n" +
                "1. SpaceFoodManager の「Floating Food Prefabs」に 3 つをアサイン\n" +
                "2. SpaceFoodManager の「Food Count」を 3 に設定\n" +
                "3. 皿をシーンに配置して「SpaceFoodVR > Setup Space Food Plate」を実行\n" +
                "4. SpaceFoodManager の「Plate」フィールドに皿をアサイン",
                "OK");
        }

        // ─────────────────────────────────────────────────────────────────
        // 皿セットアップ
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// テーブル前方に SpaceFoodPlate をセットアップする。
        /// 皿の見た目はフラット Cylinder で表現（3D モデルに差し替え可）。
        /// </summary>
        [MenuItem("SpaceFoodVR/Setup Space Food Plate (皿をシーンに配置)", priority = 6)]
        public static void SetupSpaceFoodPlate()
        {
            // 既に存在する場合は選択して終了
            var existing = Object.FindFirstObjectByType<SpaceFoodPlate>();
            if (existing != null)
            {
                UnityEditor.Selection.activeGameObject = existing.gameObject;
                EditorUtility.DisplayDialog("皿セットアップ",
                    "SpaceFoodPlate は既にシーンに存在します。\n Inspector で位置を調整してください。", "OK");
                return;
            }

            // 皿ルート
            var plateRoot = new GameObject("SpaceFoodPlate");
            plateRoot.transform.position = new Vector3(0f, 0.76f, 0.55f); // テーブル想定高さ
            var plate = plateRoot.AddComponent<SpaceFoodPlate>();

            // 見た目: 京焼皿プロシージャルメッシュ（未生成なら自動生成）
            var platePrefab = GetOrCreateKyotoPlate();
            GameObject visualGo;
            if (platePrefab != null)
            {
                visualGo = (GameObject)PrefabUtility.InstantiatePrefab(platePrefab);
                visualGo.name = "PlateVisual";
                visualGo.transform.SetParent(plateRoot.transform, false);
                // 実寸: 半径1 → 直径22cm。プロファイルのY最大=0.096 → 高さ約2.1cm
                visualGo.transform.localScale = new Vector3(0.11f, 0.11f, 0.11f);
            }
            else
            {
                // フォールバック: 従来の Cylinder
                visualGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                visualGo.name = "PlateVisual";
                visualGo.transform.SetParent(plateRoot.transform, false);
                visualGo.transform.localScale = new Vector3(0.22f, 0.004f, 0.22f);
            }

            // SpaceFoodManager に自動アサイン
            var manager = Object.FindFirstObjectByType<SpaceFoodManager>();
            if (manager != null)
            {
                var so = new SerializedObject(manager);
                so.FindProperty("m_plate").objectReferenceValue = plate;
                so.ApplyModifiedProperties();
                Debug.Log("[SpaceFoodSetup] SpaceFoodManager.m_plate をアサインしました。");
            }

            UnityEditor.Selection.activeGameObject = plateRoot;
            AssetDatabase.Refresh();

            Debug.Log("[SpaceFoodSetup] SpaceFoodPlate をシーンに配置しました。");
            EditorUtility.DisplayDialog(
                "皿セットアップ完了",
                "SpaceFoodPlate をシーンに配置しました。\n\n" +
                "【調整】\n" +
                "・皿の位置はテーブルに合わせて Transform を移動してください\n" +
                "  （デフォルト: Y=0.76m / Z=0.55m）\n\n" +
                "【食べる演出】\n" +
                "・Landed 状態で HMD が皿に 0.28m 以内に近づくと食べる演出が始まります\n" +
                "・SpaceFoodItem の「Eat Distance」で距離を調整できます",
                "OK");
        }

        // ─────────────────────────────────────────────────────────────────
        // 京都春食材 (桜・筍・木の芽) Prefab 生成
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// 桜・筍・木の芽のプレースホルダー Prefab を生成する。
        /// 各 Prefab に KyotoIngredient がアタッチ済み。
        /// 3D モデルが用意できたら Mesh を差し替えるだけで OK。
        /// </summary>
        [MenuItem("SpaceFoodVR/Create Kyoto Ingredient Prefabs (春の食材 3種)", priority = 7)]
        public static void CreateKyotoIngredientPrefabs()
        {
            const string prefabDir = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs";
            const string matDir    = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Materials";

            if (!Directory.Exists(prefabDir)) Directory.CreateDirectory(prefabDir);
            if (!Directory.Exists(matDir))    Directory.CreateDirectory(matDir);

            // 3 種類の定義: (prefab名, プリミティブ形状, 色, スケール, 表示名)
            var ingredients = new (string prefabName, PrimitiveType shape, Color color, Vector3 scale, string displayName, KyotoIngredient.IngredientType type)[]
            {
                // 桜 — 薄い花びら（押しつぶした球）
                ("Ingredient_Sakura",   PrimitiveType.Sphere,   new Color(1.00f, 0.72f, 0.80f, 0.90f),
                 new Vector3(0.055f, 0.012f, 0.055f), "桜", KyotoIngredient.IngredientType.Sakura),

                // 筍 — 細い縦長の円柱
                ("Ingredient_Takenoko", PrimitiveType.Cylinder, new Color(0.88f, 0.82f, 0.55f, 0.92f),
                 new Vector3(0.025f, 0.055f, 0.025f), "筍", KyotoIngredient.IngredientType.Takenoko),

                // 木の芽 — 小さな緑の球
                ("Ingredient_Kinome",   PrimitiveType.Sphere,   new Color(0.45f, 0.82f, 0.30f, 0.92f),
                 new Vector3(0.035f, 0.035f, 0.035f), "木の芽", KyotoIngredient.IngredientType.Kinome),
            };

            foreach (var (prefabName, shape, color, scale, displayName, type) in ingredients)
            {
                string prefabPath = $"{prefabDir}/{prefabName}.prefab";

                // プリミティブ作成
                var go = GameObject.CreatePrimitive(shape);
                go.name = prefabName;
                go.transform.localScale = scale;

                // コライダーは残す（グラブ判定用）
                // ただし Physics 演算は KyotoIngredient 内で制御するので不要なら削除可
                Object.DestroyImmediate(go.GetComponent<Rigidbody>()); // 物理オフ

                // マテリアル（Standard 半透明）
                var mat = new Material(Shader.Find("Standard"))
                {
                    name  = prefabName + "_Mat",
                    color = color,
                };
                mat.SetFloat("_Mode",    3); // Transparent
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite",   0);
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.SetFloat("_Glossiness", 0.75f);
                mat.renderQueue = 3000;

                string matPath = $"{matDir}/{prefabName}_Mat.mat";
                AssetDatabase.CreateAsset(mat, matPath);
                go.GetComponent<Renderer>().sharedMaterial = mat;

                // KyotoIngredient をアタッチして種類と表示名を設定
                var ingredient = go.AddComponent<KyotoIngredient>();
                {
                    var so = new SerializedObject(ingredient);
                    so.FindProperty("m_type").enumValueIndex        = (int)type;
                    so.FindProperty("m_displayName").stringValue    = displayName;
                    so.ApplyModifiedProperties();
                }

                // Prefab 保存
                PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
                Object.DestroyImmediate(go);

                Debug.Log($"[SpaceFoodSetup] {prefabName} Prefab 作成: {prefabPath}");
            }

            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog(
                "春の食材 Prefab 作成完了",
                "桜・筍・木の芽 の Prefab を作成しました。\n\n" +
                $"保存先: {prefabDir}\n\n" +
                "【次のステップ】\n" +
                "「SpaceFoodVR > Setup Ingredient Scene (食材体験シーン)」\n" +
                "を実行してシーンをセットアップしてください。",
                "OK");
        }

        // ─────────────────────────────────────────────────────────────────
        // 食材インタラクションシーン セットアップ
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// IngredientGrabber + IngredientPlateCollector + 食材スポーン位置をシーンに配置する。
        /// Prefab は事前に「Create Kyoto Ingredient Prefabs」で生成しておくこと。
        /// </summary>
        [MenuItem("SpaceFoodVR/Setup Ingredient Scene (食材体験シーンをセットアップ)", priority = 8)]
        public static void SetupIngredientScene()
        {
            // ── IngredientGrabber ──
            var existing = Object.FindFirstObjectByType<IngredientGrabber>();
            if (existing == null)
            {
                var grabberGo = new GameObject("IngredientGrabber");
                grabberGo.AddComponent<IngredientGrabber>();
                Debug.Log("[SpaceFoodSetup] IngredientGrabber をシーンに追加しました。");
            }

            // ── IngredientPlateCollector（皿判定） ──
            var plateCollector = Object.FindFirstObjectByType<IngredientPlateCollector>();
            if (plateCollector == null)
            {
                var plateGo = new GameObject("IngredientPlateCollector");
                // テーブル上を想定した初期位置
                plateGo.transform.position = new Vector3(0f, 0.76f, 0.38f);
                plateCollector = plateGo.AddComponent<IngredientPlateCollector>();

                // 皿ビジュアル（京焼皿プロシージャルメッシュ）
                var ingPlatePrefab = GetOrCreateKyotoPlate();
                GameObject visual;
                if (ingPlatePrefab != null)
                {
                    visual = (GameObject)PrefabUtility.InstantiatePrefab(ingPlatePrefab);
                    visual.name = "PlateVisual_Ingredient";
                    visual.transform.SetParent(plateGo.transform, false);
                    visual.transform.localScale = new Vector3(0.14f, 0.14f, 0.14f); // 少し大きめ(直径28cm)
                    // 判定用コライダーは外す（皿の当たり判定は IngredientPlateCollector が別途管理）
                    var ingCol = visual.GetComponent<Collider>();
                    if (ingCol != null) Object.DestroyImmediate(ingCol);
                }
                else
                {
                    visual = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    visual.name = "PlateVisual_Ingredient";
                    visual.transform.SetParent(plateGo.transform, false);
                    visual.transform.localScale = new Vector3(0.28f, 0.004f, 0.28f);
                    Object.DestroyImmediate(visual.GetComponent<Collider>());
                }

                // 完了メッセージ用 TextMesh（WorldSpace）
                var msgGo = new GameObject("CompleteMessage");
                msgGo.transform.SetParent(plateGo.transform, false);
                msgGo.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                msgGo.transform.localScale    = Vector3.one * 0.006f;
                var tm = msgGo.AddComponent<TextMesh>();
                tm.text      = "";
                tm.fontSize  = 48;
                tm.alignment = TextAlignment.Center;
                tm.anchor    = TextAnchor.MiddleCenter;
                tm.color     = new Color(0.95f, 0.9f, 0.6f);
                msgGo.SetActive(false); // 最初は非表示

                // TextMesh を IngredientPlateCollector に設定
                var soPlate = new SerializedObject(plateCollector);
                soPlate.FindProperty("m_completeTextMesh").objectReferenceValue = tm;
                soPlate.ApplyModifiedProperties();

                Debug.Log("[SpaceFoodSetup] IngredientPlateCollector をシーンに配置しました。");
            }

            // ── 食材スポーン位置ガイド（空のGO、実際のスポーンはSpaceFoodManagerまたは手動配置） ──
            const string prefabDir = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs";
            var spawnRoot = new GameObject("KyotoIngredients_SpawnRoot");
            // ユーザーの手が届く距離: 正面 0.35m、目線より少し低め Y=1.05m
            spawnRoot.transform.position = new Vector3(0f, 1.05f, 0.35f);

            // Prefab を自動で配置（あれば）
            // 食材を扇形に散らす: 左・中央・右 × 少し距離差をつける
            string[] prefabNames = { "Ingredient_Sakura", "Ingredient_Takenoko", "Ingredient_Kinome" };
            // (横オフセット, 前後オフセット, 高さオフセット)
            var localOffsets = new Vector3[]
            {
                new Vector3(-0.20f,  0.05f, -0.05f), // 左（桜）
                new Vector3( 0.00f,  0.10f,  0.10f), // 中央やや奥（筍）
                new Vector3( 0.18f, -0.02f,  0.00f), // 右（木の芽）
            };
            for (int i = 0; i < prefabNames.Length; i++)
            {
                string path = $"{prefabDir}/{prefabNames[i]}.prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning($"[SpaceFoodSetup] {path} が見つかりません。先に Prefab を作成してください。");
                    continue;
                }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                inst.transform.SetParent(spawnRoot.transform, false);
                inst.transform.localPosition = localOffsets[i];
            }

            UnityEditor.Selection.activeGameObject = plateCollector.gameObject;
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "食材体験シーン セットアップ完了",
                "IngredientGrabber・IngredientPlateCollector・食材3個を配置しました。\n\n" +
                "【確認・調整】\n" +
                "・IngredientPlateCollector の位置 = 実際の皿の位置に合わせる\n" +
                "  （デフォルト: Y=0.76m / Z=0.52m）\n" +
                "・KyotoIngredients_SpawnRoot 内の食材の初期位置を調整する\n\n" +
                "【食べる仕組み】\n" +
                "・手を握る（Index+Middle ピンチ or グリップ）で食材をつかむ\n" +
                "・皿の上で手を開くと食材が着地する\n" +
                "・3個全て入れると完了メッセージが表示される\n\n" +
                "【OVRHand について】\n" +
                "・OVRCameraRig に Hand Tracking Building Block が必要です",
                "OK");
        }

        // ─────────────────────────────────────────────────────────────────
        // タケノコ プロシージャルメッシュ生成
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// タケノコ形状（円錐＋横リブ）のメッシュをプロシージャル生成し、
        /// Ingredient_Takenoko.prefab の MeshFilter に適用する。
        /// </summary>
        [MenuItem("SpaceFoodVR/Generate Takenoko Mesh (タケノコ形状生成)", priority = 9)]
        public static void GenerateTakenokoMesh()
        {
            const string modelDir   = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Models";
            const string meshPath   = modelDir + "/Takenoko.mesh";
            const string prefabPath = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs/Ingredient_Takenoko.prefab";

            // ── 1. プロファイル定義（下から上へ、(radius, y)） ──
            const int radialSegments = 24; // 円周分割数
            const int heightSegments = 72; // 高さ分割数
            const int ridgeCount     = 6;  // 節（横リブ）の数

            var profile = new List<Vector2>();
            for (int i = 0; i <= heightSegments; i++)
            {
                float t = (float)i / heightSegments;

                // 全体形状: 下が広く、上にかけてべき乗でなめらかに細る
                float baseR = Mathf.Pow(1f - t, 0.65f) * 0.42f;

                // 節（横リブ）: sine波で上ほど振幅が小さくなる
                float ridgeAmp   = 0.058f * (1f - t * 0.55f);
                float ridge      = Mathf.Max(0f, Mathf.Sin(t * ridgeCount * Mathf.PI)) * ridgeAmp;

                profile.Add(new Vector2(baseR + ridge, t));
            }
            // 先端（閉じる）
            profile.Add(new Vector2(0f, 1f));

            // ── 2. Latheメッシュ構築 ──
            var verts = new List<Vector3>();
            var uvList = new List<Vector2>();
            var tris  = new List<int>();
            int pc = profile.Count;

            for (int j = 0; j <= radialSegments; j++)
            {
                float angle = (float)j / radialSegments * Mathf.PI * 2f;
                float cosA  = Mathf.Cos(angle);
                float sinA  = Mathf.Sin(angle);
                for (int i = 0; i < pc; i++)
                {
                    float r = profile[i].x;
                    float y = profile[i].y;
                    verts.Add(new Vector3(r * cosA, y, r * sinA));
                    uvList.Add(new Vector2((float)j / radialSegments, y));
                }
            }

            for (int j = 0; j < radialSegments; j++)
            {
                for (int i = 0; i < pc - 1; i++)
                {
                    int a = j * pc + i;
                    int b = j * pc + i + 1;
                    int c = (j + 1) * pc + i;
                    int d = (j + 1) * pc + i + 1;

                    tris.Add(a); tris.Add(c); tris.Add(b);
                    // 先端の縮退三角形を避ける
                    if (profile[i + 1].x >= 0.001f)
                    {
                        tris.Add(b); tris.Add(c); tris.Add(d);
                    }
                }
            }

            // ── 3. Meshオブジェクト生成 ──
            if (!Directory.Exists(modelDir)) Directory.CreateDirectory(modelDir);

            Mesh mesh;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                // 既存アセットを上書き（参照が切れないように）
                mesh = existing;
                mesh.Clear();
            }
            else
            {
                mesh = new Mesh { name = "Takenoko" };
            }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvList);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (existing != null)
                EditorUtility.SetDirty(mesh);
            else
                AssetDatabase.CreateAsset(mesh, meshPath);

            AssetDatabase.SaveAssets();

            // ── 4. Prefabに適用 ──
            using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
            {
                var root = scope.prefabContentsRoot;

                // MeshFilter: 生成メッシュをセット
                var mf = root.GetComponent<MeshFilter>();
                if (mf == null) mf = root.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                // CapsuleCollider をメッシュに合わせて調整
                // （メッシュは y=0〜1, 半径≒0.42 の範囲）
                var cc = root.GetComponent<CapsuleCollider>();
                if (cc != null)
                {
                    cc.center    = new Vector3(0f, 0.5f, 0f);
                    cc.radius    = 0.38f;
                    cc.height    = 1.0f;
                    cc.direction = 1; // Y軸方向
                }

                // スケール調整: タケノコらしい縦長比率 (幅6cm, 高さ12cm)
                root.transform.localScale = new Vector3(0.06f, 0.12f, 0.06f);

                EditorUtility.SetDirty(root);
            }

            AssetDatabase.Refresh();
            Debug.Log("[SpaceFoodVR] タケノコ プロシージャルメッシュを生成・適用しました: " + meshPath);

            EditorUtility.DisplayDialog(
                "タケノコ メッシュ生成完了",
                "プロシージャル生成したタケノコ形状メッシュを適用しました。\n\n" +
                $"メッシュ: {meshPath}\n" +
                $"Prefab:   {prefabPath}\n\n" +
                "Hierarchy に Ingredient_Takenoko を配置して形状を確認してください。\n" +
                "Inspector の Scale を調整することで大きさを変えられます。",
                "OK");
        }

        // ─────────────────────────────────────────────────────────────────
        // 木の芽（タラの芽）プロシージャルメッシュ生成
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// 木の芽（タラの芽）形状のメッシュをプロシージャル生成し、
        /// Ingredient_Kinome.prefab の MeshFilter に適用する。
        /// 構造: 球状ベース ＋ 中央シュート1本 ＋ 外側シュート4本（先端に葉ファン付き）
        /// </summary>
        [MenuItem("SpaceFoodVR/Generate Kinome Mesh (木の芽形状生成)", priority = 10)]
        public static void GenerateKinomeMesh()
        {
            const string modelDir   = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Models";
            const string meshPath   = modelDir + "/Kinome.mesh";
            const string prefabPath = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs/Ingredient_Kinome.prefab";

            if (!Directory.Exists(modelDir)) Directory.CreateDirectory(modelDir);

            var verts = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();

            // ── 1. 球状ベース（下部の丸い塊） ──
            // プロファイル: 底部から上部へ (半径, 高さ)
            var baseProfile = new Vector2[]
            {
                new Vector2(0.00f, 0.00f), // 底点（閉じる）
                new Vector2(0.20f, 0.04f),
                new Vector2(0.36f, 0.13f),
                new Vector2(0.44f, 0.23f), // 最大径
                new Vector2(0.40f, 0.33f),
                new Vector2(0.28f, 0.41f),
                new Vector2(0.17f, 0.47f), // 茎への移行部
                new Vector2(0.13f, 0.52f),
            };
            KinomeAppendLathe(verts, uvs, tris, baseProfile, 20);

            // ── 2. 中央シュート（真上） ──
            KinomeAppendShoot(verts, uvs, tris,
                origin:    new Vector3(0f, 0.48f, 0f),
                direction: Vector3.up,
                length:    0.52f,
                baseR:     0.11f,
                tipR:      0.03f,
                radial:    8,
                leafCount: 4,
                leafLen:   0.16f);

            // ── 3. 外側シュート（4本、放射状に傾く） ──
            for (int s = 0; s < 4; s++)
            {
                float az   = s * Mathf.PI * 0.5f + Mathf.PI / 5f;
                float lean = 28f * Mathf.Deg2Rad;
                var dir = new Vector3(
                    Mathf.Sin(lean) * Mathf.Cos(az),
                    Mathf.Cos(lean),
                    Mathf.Sin(lean) * Mathf.Sin(az)).normalized;
                var orig = new Vector3(
                    0.09f * Mathf.Cos(az), 0.47f, 0.09f * Mathf.Sin(az));
                float len = 0.40f + (s % 2) * 0.07f; // 長さに変化をつける
                KinomeAppendShoot(verts, uvs, tris,
                    orig, dir, len,
                    baseR: 0.07f, tipR: 0.025f, radial: 6,
                    leafCount: 3, leafLen: 0.13f);
            }

            // ── 4. Mesh生成 ──
            Mesh mesh;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null)
            {
                mesh = existing;
                mesh.Clear();
            }
            else
            {
                mesh = new Mesh { name = "Kinome" };
            }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (existing != null) EditorUtility.SetDirty(mesh);
            else                  AssetDatabase.CreateAsset(mesh, meshPath);
            AssetDatabase.SaveAssets();

            // ── 5. Prefab適用 ──
            using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
            {
                var root = scope.prefabContentsRoot;

                var mf = root.GetComponent<MeshFilter>();
                if (mf == null) mf = root.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                // コライダーをベース球にフィット
                var col = root.GetComponent<CapsuleCollider>();
                if (col != null)
                {
                    col.center    = new Vector3(0f, 0.5f, 0f);
                    col.radius    = 0.44f;
                    col.height    = 1.0f;
                    col.direction = 1; // Y軸
                }

                // 木の芽サイズ: 幅4cm, 高さ8cm
                root.transform.localScale = new Vector3(0.04f, 0.08f, 0.04f);
                EditorUtility.SetDirty(root);
            }

            AssetDatabase.Refresh();
            Debug.Log("[SpaceFoodVR] 木の芽メッシュを生成・適用しました: " + meshPath);
            EditorUtility.DisplayDialog(
                "木の芽 メッシュ生成完了",
                "プロシージャル生成した木の芽（タラの芽）メッシュを適用しました。\n\n" +
                $"メッシュ: {meshPath}\n" +
                $"Prefab:   {prefabPath}\n\n" +
                "Inspector で Ingredient_Kinome Prefab を確認してください。",
                "OK");
        }

        // ─────────────────────────────────────────────────────────────────
        // 桜 プロシージャルメッシュ生成
        // ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// 桜の花（花びら5枚＋中央の雄しべ）のメッシュをプロシージャル生成し、
        /// Ingredient_Sakura.prefab の MeshFilter に適用する。
        /// 各花びら: 先端に切れ込み（cleft）、カップ型カーブ付き。
        /// </summary>
        [MenuItem("SpaceFoodVR/Generate Sakura Mesh (桜形状生成)", priority = 11)]
        public static void GenerateSakuraMesh()
        {
            const string modelDir   = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Models";
            const string meshPath   = modelDir + "/Sakura.mesh";
            const string prefabPath = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs/Ingredient_Sakura.prefab";

            if (!Directory.Exists(modelDir)) Directory.CreateDirectory(modelDir);

            var verts = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();

            // ── 1. 花びら5枚（72°ずつ放射状に配置） ──
            for (int p = 0; p < 5; p++)
                SakuraAppendPetal(verts, uvs, tris, p * 72f * Mathf.Deg2Rad);

            // ── 2. 中央の雄しべ（小さい半球） ──
            SakuraAppendCenter(verts, uvs, tris);

            // ── 3. Mesh生成・保存 ──
            Mesh mesh;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (existing != null) { mesh = existing; mesh.Clear(); }
            else                  { mesh = new Mesh { name = "Sakura" }; }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (existing != null) EditorUtility.SetDirty(mesh);
            else                  AssetDatabase.CreateAsset(mesh, meshPath);
            AssetDatabase.SaveAssets();

            // ── 4. Prefab適用 ──
            using (var scope = new PrefabUtility.EditPrefabContentsScope(prefabPath))
            {
                var root = scope.prefabContentsRoot;

                var mf = root.GetComponent<MeshFilter>();
                if (mf == null) mf = root.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                // コライダー: 薄い円盤で近似
                var col = root.GetComponent<CapsuleCollider>();
                if (col != null)
                {
                    col.center    = Vector3.zero;
                    col.radius    = 0.48f;
                    col.height    = 0.20f;
                    col.direction = 1; // Y軸
                }

                // 桜: 横に広く薄い (直径5.5cm, 厚み1.5cm)
                root.transform.localScale = new Vector3(0.055f, 0.015f, 0.055f);
                EditorUtility.SetDirty(root);
            }

            AssetDatabase.Refresh();
            Debug.Log("[SpaceFoodVR] 桜メッシュを生成・適用しました: " + meshPath);
            EditorUtility.DisplayDialog(
                "桜 メッシュ生成完了",
                "プロシージャル生成した桜（花びら5枚＋雄しべ）メッシュを適用しました。\n\n" +
                $"メッシュ: {meshPath}\n" +
                $"Prefab:   {prefabPath}\n\n" +
                "Inspector で Ingredient_Sakura Prefab を確認してください。",
                "OK");
        }

        // ── ヘルパー: 桜の花びら1枚を追加 ──
        // azimuth: Y軸周りの回転角（ラジアン）
        static void SakuraAppendPetal(List<Vector3> verts, List<Vector2> uvs, List<int> tris, float azimuth)
        {
            const int uSegs = 10; // 幅方向
            const int vSegs = 14; // 長さ方向
            float sinAz = Mathf.Sin(azimuth);
            float cosAz = Mathf.Cos(azimuth);

            // ── 表面（法線 +Y 方向） ──
            int frontOffset = verts.Count;
            for (int vj = 0; vj <= vSegs; vj++)
            {
                float v = (float)vj / vSegs;

                // 花びらの半幅: 根本0 → 中央で広がる → 先端やや狭まる
                float hw = Mathf.Sqrt(v) * Mathf.Pow(Mathf.Max(0f, 1f - v * 0.52f), 0.65f) * 0.46f;

                // 中心からの放射距離
                float radial = 0.06f + v * 0.44f;

                for (int ui = 0; ui <= uSegs; ui++)
                {
                    float u       = (float)ui / uSegs;
                    float lateral = (u - 0.5f) * 2f; // -1 〜 +1

                    float localX = lateral * hw;

                    // Y: カップ形状（中央が高く縁が低い）
                    float cup = (1f - lateral * lateral) * v * 0.10f;

                    // Y: 先端の切れ込み（cleft）— 中央をわずかに凹ませる
                    float cleft = 0f;
                    if (v > 0.76f)
                    {
                        float ct  = (v - 0.76f) / 0.24f;
                        float dip = Mathf.Max(0f, 1f - Mathf.Abs(lateral) * 2.4f);
                        cleft = -ct * dip * dip * 0.06f;
                    }

                    float localY = cup + cleft;
                    float localZ = radial;

                    // Y軸周りにアジムス回転
                    verts.Add(new Vector3(
                        localX * cosAz - localZ * sinAz,
                        localY,
                        localX * sinAz + localZ * cosAz));
                    uvs.Add(new Vector2(u, v));
                }
            }

            // 表面トライアングル（+Y法線）
            int pc = uSegs + 1;
            for (int vj = 0; vj < vSegs; vj++)
                for (int ui = 0; ui < uSegs; ui++)
                {
                    int v0 = frontOffset + vj       * pc + ui;
                    int v1 = frontOffset + vj       * pc + ui + 1;
                    int v2 = frontOffset + (vj + 1) * pc + ui;
                    int v3 = frontOffset + (vj + 1) * pc + ui + 1;
                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }

            // ── 裏面（同位置・逆ワインディング、法線 -Y 方向） ──
            int backOffset = verts.Count;
            for (int vj = 0; vj <= vSegs; vj++)
            {
                float v = (float)vj / vSegs;
                float hw     = Mathf.Sqrt(v) * Mathf.Pow(Mathf.Max(0f, 1f - v * 0.52f), 0.65f) * 0.46f;
                float radial = 0.06f + v * 0.44f;
                for (int ui = 0; ui <= uSegs; ui++)
                {
                    // 表面と同じ頂点位置（ただし別頂点として登録）
                    int fi = frontOffset + vj * pc + ui;
                    verts.Add(verts[fi]);
                    uvs.Add(uvs[fi]);
                }
            }
            for (int vj = 0; vj < vSegs; vj++)
                for (int ui = 0; ui < uSegs; ui++)
                {
                    int v0 = backOffset + vj       * pc + ui;
                    int v1 = backOffset + vj       * pc + ui + 1;
                    int v2 = backOffset + (vj + 1) * pc + ui;
                    int v3 = backOffset + (vj + 1) * pc + ui + 1;
                    // 逆ワインディング
                    tris.Add(v0); tris.Add(v1); tris.Add(v2);
                    tris.Add(v1); tris.Add(v3); tris.Add(v2);
                }
        }

        // ── ヘルパー: 中央の雄しべ（小さい半球）を追加 ──
        static void SakuraAppendCenter(List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            const int radial = 12;
            const int stacks = 5;
            const float r    = 0.07f;
            int offset = verts.Count;

            for (int j = 0; j <= radial; j++)
            {
                float az = j * Mathf.PI * 2f / radial;
                for (int i = 0; i <= stacks; i++)
                {
                    float polar = i * Mathf.PI * 0.5f / stacks;
                    float y     = r * Mathf.Cos(polar) - r * 0.3f;
                    float rr    = r * Mathf.Sin(polar);
                    verts.Add(new Vector3(rr * Mathf.Cos(az), y, rr * Mathf.Sin(az)));
                    uvs.Add(new Vector2((float)j / radial, (float)i / stacks));
                }
            }
            int pc = stacks + 1;
            for (int j = 0; j < radial; j++)
                for (int i = 0; i < stacks; i++)
                {
                    int v0 = offset + j       * pc + i;
                    int v1 = offset + j       * pc + i + 1;
                    int v2 = offset + (j + 1) * pc + i;
                    int v3 = offset + (j + 1) * pc + i + 1;
                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }
        }

        // ── ヘルパー: Lathe回転体を verts/uvs/tris に追加 ──
        static void KinomeAppendLathe(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector2[] profile, int radial)
        {
            int offset = verts.Count;
            int pc     = profile.Length;
            for (int j = 0; j <= radial; j++)
            {
                float angle = j * Mathf.PI * 2f / radial;
                float cosA  = Mathf.Cos(angle);
                float sinA  = Mathf.Sin(angle);
                for (int i = 0; i < pc; i++)
                {
                    verts.Add(new Vector3(profile[i].x * cosA, profile[i].y, profile[i].x * sinA));
                    uvs.Add(new Vector2((float)j / radial, (float)i / (pc - 1)));
                }
            }
            for (int j = 0; j < radial; j++)
                for (int i = 0; i < pc - 1; i++)
                {
                    int v0 = offset + j       * pc + i;
                    int v1 = offset + j       * pc + i + 1;
                    int v2 = offset + (j + 1) * pc + i;
                    int v3 = offset + (j + 1) * pc + i + 1;
                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    if (profile[i + 1].x >= 0.001f) { tris.Add(v1); tris.Add(v2); tris.Add(v3); }
                }
        }

        // ── ヘルパー: シュート（先端に葉ファン付きの先細り円柱）を追加 ──
        static void KinomeAppendShoot(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
            Vector3 origin, Vector3 direction, float length,
            float baseR, float tipR, int radial, int leafCount, float leafLen)
        {
            // 直交基底（シュート軸に対して垂直な2ベクトル）
            Vector3 up    = direction.normalized;
            Vector3 right = Vector3.Cross(up, Vector3.forward);
            if (right.sqrMagnitude < 0.01f) right = Vector3.Cross(up, Vector3.right);
            right = right.normalized;
            Vector3 fwd = Vector3.Cross(right, up).normalized;

            const int segs = 6;
            int pc     = segs + 1;
            int offset = verts.Count;

            // 先細り円柱本体
            for (int j = 0; j <= radial; j++)
            {
                float angle = j * Mathf.PI * 2f / radial;
                Vector3 radDir = right * Mathf.Cos(angle) + fwd * Mathf.Sin(angle);
                for (int i = 0; i <= segs; i++)
                {
                    float t = (float)i / segs;
                    float r = Mathf.Lerp(baseR, tipR, t);
                    verts.Add(origin + up * (length * t) + radDir * r);
                    uvs.Add(new Vector2((float)j / radial, t));
                }
            }
            for (int j = 0; j < radial; j++)
                for (int i = 0; i < segs; i++)
                {
                    int v0 = offset + j       * pc + i;
                    int v1 = offset + j       * pc + i + 1;
                    int v2 = offset + (j + 1) * pc + i;
                    int v3 = offset + (j + 1) * pc + i + 1;
                    tris.Add(v0); tris.Add(v2); tris.Add(v1);
                    tris.Add(v1); tris.Add(v2); tris.Add(v3);
                }

            // 先端キャップ
            Vector3 tipPos   = origin + up * length;
            int     tipIdx   = verts.Count;
            verts.Add(tipPos);
            uvs.Add(new Vector2(0.5f, 1f));
            for (int j = 0; j < radial; j++)
            {
                int v0 = offset + j       * pc + segs;
                int v1 = offset + (j + 1) * pc + segs;
                tris.Add(v0); tris.Add(tipIdx); tris.Add(v1);
            }

            // 葉ファン: 先端から放射状に広がる薄いひし形の葉
            Vector3 leafBase = tipPos + up * (tipR * 0.3f); // 先端キャップより少し上から
            for (int l = 0; l < leafCount; l++)
            {
                float   az         = l * Mathf.PI * 2f / leafCount;
                Vector3 leafRight  = right * Mathf.Cos(az) + fwd * Mathf.Sin(az);
                Vector3 leafWidth  = (-right * Mathf.Sin(az) + fwd * Mathf.Cos(az)).normalized;
                // 葉の方向: 上方向に lean させつつ外に広がる
                float   leanRad    = 40f * Mathf.Deg2Rad;
                Vector3 leafDir    = (up * Mathf.Cos(leanRad) + leafRight * Mathf.Sin(leanRad)).normalized;
                float   halfW      = tipR * 1.1f;

                // ひし形 (base左, base右, 先端) の三角形 × 両面
                int lv = verts.Count;
                verts.Add(leafBase - leafWidth * halfW);
                verts.Add(leafBase + leafWidth * halfW);
                verts.Add(leafBase + leafDir * leafLen);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0.5f, 1f));
                // 表面
                tris.Add(lv); tris.Add(lv + 1); tris.Add(lv + 2);
                // 裏面（両面表示）
                tris.Add(lv + 2); tris.Add(lv + 1); tris.Add(lv);
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // 京焼皿 プロシージャルメッシュ生成
        // ─────────────────────────────────────────────────────────────────

        private const string PLATE_MESH_PATH   = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Models/KyotoPlate.mesh";
        private const string PLATE_MAT_PATH    = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Materials/KyotoPlate_Mat.mat";
        private const string PLATE_PREFAB_PATH = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs/KyotoPlate.prefab";

        /// <summary>
        /// 高台付き浅鉢（京焼風）のメッシュ・マテリアル・Prefab を生成する。
        /// SetupSpaceFoodPlate / SetupIngredientScene から自動的に呼ばれる。
        /// 単独でも「SpaceFoodVR > Generate Kyoto Plate」から実行可能。
        /// </summary>
        [MenuItem("SpaceFoodVR/Generate Kyoto Plate (京焼皿生成)", priority = 12)]
        public static void GenerateKyotoPlate()
        {
            const string modelDir = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Models";
            const string matDir   = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Materials";
            const string prefDir  = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs";
            if (!Directory.Exists(modelDir)) Directory.CreateDirectory(modelDir);
            if (!Directory.Exists(matDir))   Directory.CreateDirectory(matDir);
            if (!Directory.Exists(prefDir))  Directory.CreateDirectory(prefDir);

            // ── 1. 皿断面プロファイル ──
            // 内底中央(上面) → 内壁 → 口縁反り → 外壁 → 底 → 高台 → 底中央
            // 単位: 1.0 = 皿直径の半径(実寸 11cm)。Y は高さ方向。
            var profile = new Vector2[]
            {
                new Vector2(0.00f, 0.028f), // 内底中央
                new Vector2(0.20f, 0.025f), // 内底フラット
                new Vector2(0.28f, 0.028f), // 立ち上がり開始
                new Vector2(0.36f, 0.046f), // 内壁スロープ
                new Vector2(0.42f, 0.068f), // 内縁部
                new Vector2(0.46f, 0.090f), // 口縁内ピーク
                new Vector2(0.50f, 0.096f), // 口縁最頂
                new Vector2(0.53f, 0.088f), // 口縁外反り（わずかに外へ広がる）
                new Vector2(0.52f, 0.058f), // 外壁上部
                new Vector2(0.50f, 0.014f), // 外壁下端
                new Vector2(0.14f, 0.012f), // 底外縁
                new Vector2(0.13f, 0.000f), // 高台外底
                new Vector2(0.11f, 0.024f), // 高台外ピーク
                new Vector2(0.09f, 0.024f), // 高台内ピーク
                new Vector2(0.07f, 0.000f), // 高台内底
                new Vector2(0.00f, 0.000f), // 底中央（閉じる）
            };

            var verts = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();
            KinomeAppendLathe(verts, uvs, tris, profile, 40); // 高解像度でなめらかに

            // ── 2. Mesh生成・保存 ──
            Mesh mesh;
            var exMesh = AssetDatabase.LoadAssetAtPath<Mesh>(PLATE_MESH_PATH);
            if (exMesh != null) { mesh = exMesh; mesh.Clear(); }
            else                { mesh = new Mesh { name = "KyotoPlate" }; }

            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (exMesh != null) EditorUtility.SetDirty(mesh);
            else                AssetDatabase.CreateAsset(mesh, PLATE_MESH_PATH);

            // ── 3. マテリアル生成（漆黒・超高光沢） ──
            Material mat;
            var exMat = AssetDatabase.LoadAssetAtPath<Material>(PLATE_MAT_PATH);
            if (exMat != null)
            {
                mat = exMat;
            }
            else
            {
                mat = new Material(Shader.Find("Standard")) { name = "KyotoPlate_Mat" };
                AssetDatabase.CreateAsset(mat, PLATE_MAT_PATH);
            }
            // 漆黒：深みのあるほぼ黒、鏡面仕上げ
            mat.color = new Color(0.05f, 0.04f, 0.04f, 1f);
            mat.SetFloat("_Glossiness", 0.96f);  // 漆器の鏡面仕上げ
            mat.SetFloat("_Metallic",   0.08f);
            mat.SetFloat("_Mode",       0f);     // Opaque
            mat.SetInt("_ZWrite",       1);
            mat.renderQueue = -1;
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.DisableKeyword("_ALPHABLEND_ON");
            EditorUtility.SetDirty(mat);

            // ── 4. Prefab生成 ──
            var go = new GameObject("KyotoPlate");
            go.AddComponent<MeshFilter>().sharedMesh     = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            // コライダーは薄いCapsuleで（MeshColliderはVRで重い）
            var col = go.AddComponent<CapsuleCollider>();
            col.radius    = 0.53f;
            col.height    = 0.10f;
            col.direction = 1;
            col.center    = new Vector3(0f, 0.05f, 0f);

            PrefabUtility.SaveAsPrefabAsset(go, PLATE_PREFAB_PATH);
            Object.DestroyImmediate(go);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[SpaceFoodVR] 京焼皿を生成しました: " + PLATE_PREFAB_PATH);
        }

        /// <summary>
        /// KyotoPlate prefab を取得する。未生成なら自動生成する。
        /// </summary>
        static GameObject GetOrCreateKyotoPlate()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PLATE_PREFAB_PATH);
            if (prefab == null)
            {
                GenerateKyotoPlate();
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PLATE_PREFAB_PATH);
            }
            return prefab;
        }

        // ─────────────────────────────────────────────────────────────────
        // うどん浮遊シーン セットアップ
        // ─────────────────────────────────────────────────────────────────

        private const string UDON_PREFAB_DIR = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs";
        private const string UDON_MAT_DIR    = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Materials";

        /// <summary>
        /// 体験３「無重力うどん」のPrefabをすべて生成し、シーンに配置する。
        /// 生成物: UdonNoodle Prefab / DashiDrop Prefab / UdonChopsticks Prefab / UdonBowl GO
        /// </summary>
        [MenuItem("SpaceFoodVR/Setup Udon Scene (体験３ うどん浮遊)", priority = 20)]
        public static void SetupUdonScene()
        {
            // ── 1. UdonNoodle Prefab ──
            string noodlePrefabPath = $"{UDON_PREFAB_DIR}/UdonNoodle.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(noodlePrefabPath) == null)
            {
                // 麺1本: 細長いCapsule (幅1.5cm, 長さ7cm)
                var noodleGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                noodleGo.name = "UdonNoodle";
                noodleGo.transform.localScale = new Vector3(0.015f, 0.035f, 0.015f);
                // CapsuleCollider はスクリプトの RequireComponent で管理
                Object.DestroyImmediate(noodleGo.GetComponent<CapsuleCollider>());
                noodleGo.AddComponent<UdonNoodle>();

                // 麺マテリアル（クリーム色・半透明）
                var noodleMat = new Material(Shader.Find("Standard"))
                {
                    name  = "UdonNoodle_Mat",
                    color = new Color(0.96f, 0.93f, 0.82f, 0.92f),
                };
                noodleMat.SetFloat("_Mode", 3);
                noodleMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                noodleMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                noodleMat.SetInt("_ZWrite", 0);
                noodleMat.EnableKeyword("_ALPHABLEND_ON");
                noodleMat.EnableKeyword("_EMISSION");
                noodleMat.SetFloat("_Glossiness", 0.55f);
                noodleMat.renderQueue = 3000;
                AssetDatabase.CreateAsset(noodleMat, $"{UDON_MAT_DIR}/UdonNoodle_Mat.mat");
                noodleGo.GetComponent<Renderer>().sharedMaterial = noodleMat;

                PrefabUtility.SaveAsPrefabAsset(noodleGo, noodlePrefabPath);
                Object.DestroyImmediate(noodleGo);
                Debug.Log("[SpaceFoodSetup] UdonNoodle Prefab を作成しました");
            }

            // ── 2. DashiDrop Prefab ──
            string dashiPrefabPath = $"{UDON_PREFAB_DIR}/DashiDrop.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dashiPrefabPath) == null)
            {
                var dashiGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dashiGo.name = "DashiDrop";
                dashiGo.transform.localScale = Vector3.one * 0.018f; // 直径1.8cmの雫
                Object.DestroyImmediate(dashiGo.GetComponent<SphereCollider>());
                dashiGo.AddComponent<DashiDrop>();

                // だしマテリアル（琥珀色・高光沢）
                var dashiMat = new Material(Shader.Find("Standard"))
                {
                    name  = "DashiDrop_Mat",
                    color = new Color(0.85f, 0.58f, 0.18f, 0.65f),
                };
                dashiMat.SetFloat("_Mode", 3);
                dashiMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                dashiMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                dashiMat.SetInt("_ZWrite", 0);
                dashiMat.EnableKeyword("_ALPHABLEND_ON");
                dashiMat.EnableKeyword("_EMISSION");
                dashiMat.SetFloat("_Glossiness", 0.95f);
                dashiMat.renderQueue = 3000;
                AssetDatabase.CreateAsset(dashiMat, $"{UDON_MAT_DIR}/DashiDrop_Mat.mat");
                dashiGo.GetComponent<Renderer>().sharedMaterial = dashiMat;

                PrefabUtility.SaveAsPrefabAsset(dashiGo, dashiPrefabPath);
                Object.DestroyImmediate(dashiGo);
                Debug.Log("[SpaceFoodSetup] DashiDrop Prefab を作成しました");
            }

            // ── 3. UdonChopsticks Prefab ──
            string chopsticksPrefabPath = $"{UDON_PREFAB_DIR}/UdonChopsticks.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(chopsticksPrefabPath) == null)
            {
                // 箸の根オブジェクト（Rigidbody + CapsuleCollider + スクリプト）
                var chopRoot = new GameObject("UdonChopsticks");
                var chopRb   = chopRoot.AddComponent<Rigidbody>();
                chopRb.useGravity = false;
                var chopCol = chopRoot.AddComponent<CapsuleCollider>();
                chopCol.radius    = 0.015f;
                chopCol.height    = 0.26f;
                chopCol.direction = 1;
                chopCol.center    = new Vector3(0f, 0.02f, 0f);
                chopRoot.AddComponent<UdonChopsticks>();

                // 竹色マテリアル
                var chopMat = new Material(Shader.Find("Standard"))
                {
                    name  = "Chopstick_Mat",
                    color = new Color(0.82f, 0.68f, 0.40f, 1f),
                };
                chopMat.SetFloat("_Glossiness", 0.55f);
                chopMat.EnableKeyword("_EMISSION");
                AssetDatabase.CreateAsset(chopMat, $"{UDON_MAT_DIR}/Chopstick_Mat.mat");

                // 箸A・箸B: 細い先細りのCylinder（子オブジェクト）
                for (int s = 0; s < 2; s++)
                {
                    float xOffset = (s == 0) ? -0.012f : 0.012f;
                    var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stick.name = s == 0 ? "ChopstickA" : "ChopstickB";
                    stick.transform.SetParent(chopRoot.transform, false);
                    stick.transform.localPosition  = new Vector3(xOffset, 0f, 0f);
                    stick.transform.localScale     = new Vector3(0.004f, 0.11f, 0.004f); // 直径4mm, 長さ22cm
                    stick.transform.localRotation  = Quaternion.Euler(0f, 0f, s == 0 ? 3f : -3f); // 外向きに微妙に開く
                    Object.DestroyImmediate(stick.GetComponent<Collider>());
                    stick.GetComponent<Renderer>().sharedMaterial = chopMat;
                }

                PrefabUtility.SaveAsPrefabAsset(chopRoot, chopsticksPrefabPath);
                Object.DestroyImmediate(chopRoot);
                Debug.Log("[SpaceFoodSetup] UdonChopsticks Prefab を作成しました");
            }

            // ── 4. シーンに UdonBowl GameObject を配置 ──
            var existingBowl = Object.FindFirstObjectByType<UdonBowl>();
            if (existingBowl == null)
            {
                // 丼ビジュアル: 既存の KyotoPlate 皿を深めに使う or シンプルな半球
                var bowlRoot = new GameObject("UdonBowl");
                bowlRoot.transform.position = new Vector3(0f, 1.10f, 0.50f); // 目線高さ・手の届く距離

                // 丼の外観: 深い球状（Sphere を縦長に）
                var bowlVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bowlVisual.name = "BowlVisual";
                bowlVisual.transform.SetParent(bowlRoot.transform, false);
                bowlVisual.transform.localScale    = new Vector3(0.18f, 0.10f, 0.18f); // 直径18cm, 高さ10cm
                bowlVisual.transform.localPosition = new Vector3(0f, -0.05f, 0f);      // 中心より少し下

                // 丼マテリアル（漆器・赤黒）
                var bowlMat = new Material(Shader.Find("Standard"))
                {
                    name  = "UdonBowl_Mat",
                    color = new Color(0.35f, 0.06f, 0.04f, 1f), // 朱色漆器
                };
                bowlMat.SetFloat("_Glossiness", 0.88f);
                bowlMat.SetFloat("_Metallic", 0.05f);
                AssetDatabase.CreateAsset(bowlMat, $"{UDON_MAT_DIR}/UdonBowl_Mat.mat");
                bowlVisual.GetComponent<Renderer>().sharedMaterial = bowlMat;
                Object.DestroyImmediate(bowlVisual.GetComponent<Collider>());

                // UdonBowl コンポーネントをアタッチ
                var udonBowl = bowlRoot.AddComponent<UdonBowl>();

                // Prefab 参照をアサイン
                var so = new SerializedObject(udonBowl);
                var noodlePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(noodlePrefabPath);
                var dashiPrefab  = AssetDatabase.LoadAssetAtPath<GameObject>(dashiPrefabPath);
                if (noodlePrefab != null)
                    so.FindProperty("m_noodlePrefab").objectReferenceValue = noodlePrefab.GetComponent<UdonNoodle>();
                if (dashiPrefab != null)
                    so.FindProperty("m_dashiDropPrefab").objectReferenceValue = dashiPrefab.GetComponent<DashiDrop>();
                so.ApplyModifiedProperties();

                // ── 5. 箸をシーンに配置（丼の横に浮遊） ──
                var chopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(chopsticksPrefabPath);
                if (chopPrefab != null)
                {
                    var chopInst = (GameObject)PrefabUtility.InstantiatePrefab(chopPrefab);
                    chopInst.transform.position = bowlRoot.transform.position + new Vector3(0.22f, 0.05f, 0f);
                    chopInst.transform.rotation = Quaternion.Euler(0f, 0f, 30f); // 斜めに浮遊
                }

                UnityEditor.Selection.activeGameObject = bowlRoot;
                Debug.Log("[SpaceFoodSetup] UdonBowl をシーンに配置しました");
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "体験３ うどん浮遊 セットアップ完了",
                "以下を生成・配置しました:\n\n" +
                "【Prefab】\n" +
                "・UdonNoodle.prefab (クリーム色の麺)\n" +
                "・DashiDrop.prefab  (琥珀色のだし雫)\n" +
                "・UdonChopsticks.prefab (竹箸)\n\n" +
                "【シーン配置】\n" +
                "・UdonBowl (Y=1.10m / Z=0.50m)\n" +
                "・UdonChopsticks (丼の右横に浮遊)\n\n" +
                "【ハンドトラッキング】\n" +
                "・麺・だし: 指で触ると弾き飛ぶ\n" +
                "・箸: 人差し指ピンチでつかめる\n\n" +
                "OVRCameraRig に Hand Tracking Building Block が必要です。",
                "OK");
        }

        // ─────────────────────────────────────────────────────────────────
        // うどん高品質メッシュ生成（麺チューブ + お椀）
        // ─────────────────────────────────────────────────────────────────

        private const string MESH_DIR = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Models";

        /// <summary>
        /// 高品質うどん麺メッシュ（スウェプトチューブ）と
        /// お椀メッシュ（高台付きラテ回転体）を生成し、Prefabに反映する。
        /// </summary>
        [MenuItem("SpaceFoodVR/Generate Udon Meshes (高品質麺+椀)", priority = 21)]
        public static void GenerateUdonMeshes()
        {
            if (!Directory.Exists(MESH_DIR)) Directory.CreateDirectory(MESH_DIR);

            // ── 1. うどん麺チューブメッシュ ──
            var noodleMesh = BuildNoodleTubeMesh();
            var existingNoodle = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonNoodleTube.mesh");
            if (existingNoodle != null)
            {
                EditorUtility.CopySerialized(noodleMesh, existingNoodle);
                AssetDatabase.SaveAssets();
            }
            else
            {
                AssetDatabase.CreateAsset(noodleMesh, $"{MESH_DIR}/UdonNoodleTube.mesh");
            }
            noodleMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonNoodleTube.mesh");

            // UdonNoodle Prefab のMeshFilter差し替え・スケール補正
            string noodlePrefabPath = $"{UDON_PREFAB_DIR}/UdonNoodle.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(noodlePrefabPath) != null)
            {
                using (var scope = new PrefabUtility.EditPrefabContentsScope(noodlePrefabPath))
                {
                    var root = scope.prefabContentsRoot;
                    root.transform.localScale = Vector3.one; // メッシュが実寸なのでスケール不要
                    var mf = root.GetComponent<MeshFilter>() ?? root.AddComponent<MeshFilter>();
                    mf.sharedMesh = noodleMesh;
                    var col = root.GetComponent<CapsuleCollider>();
                    if (col != null)
                    {
                        col.radius    = 0.005f;  // 断面半径より少し大きめ（接触検出余裕）
                        col.height    = 0.16f;   // 麺の長さに合わせる
                        col.direction = 1; // Y軸
                        col.center    = Vector3.zero;
                    }
                }
                Debug.Log("[SpaceFoodSetup] UdonNoodle Prefab を高品質メッシュに更新しました");
            }
            else
            {
                Debug.LogWarning("[SpaceFoodSetup] UdonNoodle.prefab が見つかりません。先に Setup Udon Scene を実行してください。");
            }

            // ── 2. お椀メッシュ ──
            var bowlMesh = BuildUdonBowlMesh();
            var existingBowl = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonBowl.mesh");
            if (existingBowl != null)
            {
                EditorUtility.CopySerialized(bowlMesh, existingBowl);
                AssetDatabase.SaveAssets();
            }
            else
            {
                AssetDatabase.CreateAsset(bowlMesh, $"{MESH_DIR}/UdonBowl.mesh");
            }
            bowlMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonBowl.mesh");

            // シーン内の UdonBowl の BowlVisual を差し替え
            var udonBowlComp = Object.FindFirstObjectByType<UdonBowl>();
            if (udonBowlComp != null)
            {
                var bowlVisual = udonBowlComp.transform.Find("BowlVisual");
                if (bowlVisual != null)
                {
                    var mf = bowlVisual.GetComponent<MeshFilter>() ?? bowlVisual.gameObject.AddComponent<MeshFilter>();
                    mf.sharedMesh = bowlMesh;
                    bowlVisual.localScale    = Vector3.one;       // メッシュが実寸
                    bowlVisual.localPosition = new Vector3(0f, -0.048f, 0f); // 椀中心を丼GOの下に
                    Debug.Log("[SpaceFoodSetup] UdonBowl の BowlVisual をお椀メッシュに更新しました");
                }
                else
                {
                    Debug.LogWarning("[SpaceFoodSetup] BowlVisual が見つかりません。シーンに UdonBowl を配置してください。");
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "うどんメッシュ生成完了",
                "・UdonNoodleTube.mesh - 正八角形断面スウェプトチューブ麺 (12cm)\n" +
                "・UdonBowl.mesh - 高台付きお椀 (直径19cm)\n\n" +
                "UdonNoodle Prefab と BowlVisual を更新しました。",
                "OK");
        }

        /// <summary>
        /// 正八角形断面のスウェプトチューブ麺メッシュ（全長12cm, 断面径3mm, 微妙にうねる）
        /// </summary>
        private static Mesh BuildNoodleTubeMesh()
        {
            const int   pathSegs   = 40;      // 長さ方向の分割数（滑らかな曲線に）
            const int   crossSides = 12;      // 断面の辺数（12角形でほぼ真円）
            const float length     = 0.16f;   // 全長 16cm
            const float radius     = 0.004f;  // 断面半径 4mm（直径8mm = リアルなうどん太さ）
            const float waveAmpX  = 0.014f;   // X方向うねり振幅 14mm（麺の大きなS字カーブ）
            const float waveAmpZ  = 0.009f;   // Z方向うねり振幅 9mm（奥行き方向にも曲がる）

            // ── パス生成（3次元S字カーブ）──
            // 実際のうどんのように大きくカーブし、各本がランダムに絡み合う形状
            var path = new Vector3[pathSegs + 1];
            for (int i = 0; i <= pathSegs; i++)
            {
                float t = (float)i / pathSegs;
                float y = -length * 0.5f + length * t;
                // X: 1.5周期のS字 + 小さい高周波重ね合わせ
                float x = Mathf.Sin(t * Mathf.PI * 1.5f) * waveAmpX
                        + Mathf.Sin(t * Mathf.PI * 3.8f) * waveAmpX * 0.25f;
                // Z: 位相ずれたS字で立体的なスパイラル感
                float z = Mathf.Cos(t * Mathf.PI * 1.2f + 0.9f) * waveAmpZ
                        + Mathf.Sin(t * Mathf.PI * 2.7f) * waveAmpZ * 0.4f;
                path[i] = new Vector3(x, y, z);
            }

            int vertsPerRing = crossSides + 1; // UVシーム用に+1
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();

            // ── 各パスポイントに断面リングを生成 ──
            for (int i = 0; i <= pathSegs; i++)
            {
                Vector3 tangent;
                if      (i == 0)        tangent = (path[1]          - path[0]          ).normalized;
                else if (i == pathSegs) tangent = (path[pathSegs]   - path[pathSegs-1] ).normalized;
                else                    tangent = (path[i+1]        - path[i-1]        ).normalized;

                // 断面平面の基底ベクトル
                Vector3 up    = Mathf.Abs(tangent.y) < 0.99f ? Vector3.up : Vector3.right;
                Vector3 right = Vector3.Cross(tangent, up).normalized;
                Vector3 fwd   = Vector3.Cross(right, tangent).normalized;

                float t = (float)i / pathSegs;
                for (int j = 0; j <= crossSides; j++)
                {
                    float angle  = (float)j / crossSides * Mathf.PI * 2f;
                    Vector3 nrm  = right * Mathf.Cos(angle) + fwd * Mathf.Sin(angle);
                    verts.Add(path[i] + nrm * radius);
                    norms.Add(nrm);
                    uvs.Add(new Vector2((float)j / crossSides, t));
                }
            }

            // ── 側面クワッド ──
            for (int i = 0; i < pathSegs; i++)
            {
                int baseA = i       * vertsPerRing;
                int baseB = (i + 1) * vertsPerRing;
                for (int j = 0; j < crossSides; j++)
                {
                    int a0 = baseA + j, a1 = baseA + j + 1;
                    int b0 = baseB + j, b1 = baseB + j + 1;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            }

            // ── 端面キャップ（共通ローカル関数） ──
            void AddCap(int pathIdx, bool flipNorm)
            {
                Vector3 tan = pathIdx == 0
                    ? (path[1] - path[0]).normalized
                    : (path[pathSegs] - path[pathSegs-1]).normalized;
                Vector3 capNorm = flipNorm ? -tan : tan;
                Vector3 up2    = Mathf.Abs(tan.y) < 0.99f ? Vector3.up : Vector3.right;
                Vector3 right2 = Vector3.Cross(tan, up2).normalized;
                Vector3 fwd2   = Vector3.Cross(right2, tan).normalized;

                int centerIdx = verts.Count;
                verts.Add(path[pathIdx]);
                norms.Add(capNorm);
                uvs.Add(new Vector2(0.5f, 0.5f));

                int rimStart = verts.Count;
                for (int j = 0; j < crossSides; j++)
                {
                    float angle = (float)j / crossSides * Mathf.PI * 2f;
                    Vector3 nrm = right2 * Mathf.Cos(angle) + fwd2 * Mathf.Sin(angle);
                    verts.Add(path[pathIdx] + nrm * radius);
                    norms.Add(capNorm);
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(angle) * 0.5f, 0.5f + Mathf.Sin(angle) * 0.5f));
                }
                for (int j = 0; j < crossSides; j++)
                {
                    int next = (j + 1) % crossSides;
                    if (flipNorm) { tris.Add(centerIdx); tris.Add(rimStart + next); tris.Add(rimStart + j); }
                    else          { tris.Add(centerIdx); tris.Add(rimStart + j);    tris.Add(rimStart + next); }
                }
            }

            AddCap(0,        true);
            AddCap(pathSegs, false);

            var mesh = new Mesh { name = "UdonNoodleTube" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.Optimize();
            return mesh;
        }

        /// <summary>
        /// 高台付きお椀メッシュ（直径19cm, 深さ10cm）
        /// プロファイルは右半断面 (r, y)。外壁→口縁→内壁のシェル形状。
        /// </summary>
        private static Mesh BuildUdonBowlMesh()
        {
            // 右半断面プロファイル (r=半径, y=高さ)
            // 外壁下端→高台→外壁→口縁→内壁→内底の順にトレース
            var profile = new Vector2[]
            {
                // 高台（足輪）
                new Vector2(0.028f, -0.004f), // 高台底外
                new Vector2(0.050f, -0.004f), // 高台底
                new Vector2(0.054f,  0.000f), // 外壁開始
                // 外壁（丸みを帯びて立ち上がる）
                new Vector2(0.068f,  0.024f),
                new Vector2(0.080f,  0.050f),
                new Vector2(0.088f,  0.074f),
                new Vector2(0.093f,  0.088f),
                // 口縁（わずかに外開き・丸み）
                new Vector2(0.096f,  0.093f),
                new Vector2(0.096f,  0.098f), // 口縁頂
                new Vector2(0.091f,  0.100f), // 口縁内端
                // 内壁（椀の内側）
                new Vector2(0.082f,  0.095f),
                new Vector2(0.070f,  0.074f),
                new Vector2(0.055f,  0.048f),
                new Vector2(0.038f,  0.022f),
                new Vector2(0.026f,  0.006f), // 内底
                // 高台内壁（足輪内側）
                new Vector2(0.024f,  0.000f),
                new Vector2(0.026f, -0.003f),
                new Vector2(0.028f, -0.004f), // 閉じる（高台底外と同点）
            };

            const int radial = 48; // 椀なので高解像度
            var verts = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();
            KinomeAppendLathe(verts, uvs, tris, profile, radial);

            var mesh = new Mesh { name = "UdonBowl" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); // スムーズな法線を自動計算
            mesh.RecalculateBounds();
            mesh.Optimize();
            return mesh;
        }

        // ─────────────────────────────────────────────────────────────────
        // うどん塊メッシュ生成（器に盛り付けたまま浮遊する見た目）
        // ─────────────────────────────────────────────────────────────────

        private const string CLUSTER_PREFAB_PATH = "Assets/PassthroughCameraApiSamples/SpaceFoodVR/Prefabs/UdonNoodleCluster.prefab";

        /// <summary>
        /// 12本の麺を事前配置したコンポジットメッシュを生成し、
        /// UdonNoodleCluster Prefab を作成・更新する。
        /// 「器に盛り付けたまま少し崩れたくらい」の見た目を実現。
        /// </summary>
        [MenuItem("SpaceFoodVR/Generate Udon Cluster Mesh (麺塊メッシュ)", priority = 22)]
        public static void GenerateUdonClusterMesh()
        {
            if (!Directory.Exists(MESH_DIR)) Directory.CreateDirectory(MESH_DIR);

            // ── 1. クラスターメッシュ生成・保存 ──
            var clusterMesh = BuildNoodleClusterMesh();
            var existingMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonNoodleCluster.mesh");
            if (existingMesh != null)
            {
                EditorUtility.CopySerialized(clusterMesh, existingMesh);
                AssetDatabase.SaveAssets();
            }
            else
            {
                AssetDatabase.CreateAsset(clusterMesh, $"{MESH_DIR}/UdonNoodleCluster.mesh");
            }
            clusterMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonNoodleCluster.mesh");

            // ── 2. マテリアル生成・更新（不透明アイボリー白、NoodleClusterシェーダー） ──
            // 既存アセットがあっても必ずシェーダーとプロパティを上書きする
            string matPath = $"{UDON_MAT_DIR}/UdonNoodleCluster_Mat.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            var noodleShader = Shader.Find("SpaceFoodVR/NoodleCluster");
            if (noodleShader == null)
            {
                Debug.LogWarning("[SpaceFoodSetup] SpaceFoodVR/NoodleCluster シェーダーが見つかりません。Standardを使用します。");
                noodleShader = Shader.Find("Standard");
            }
            if (mat == null)
            {
                mat = new Material(noodleShader) { name = "UdonNoodleCluster_Mat" };
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = noodleShader;
            }
            mat.SetColor("_Color",         new Color(0.97f, 0.96f, 0.91f, 1f));
            mat.SetColor("_SpecColor2",    new Color(0.6f,  0.6f,  0.55f, 1f));
            mat.SetFloat("_Shininess",     80f);
            mat.SetFloat("_SpecStr",       0.18f);
            mat.SetColor("_EmissionColor", Color.black);
            mat.SetFloat("_WobbleAmp",     0.008f);  // 8mm うねり
            mat.SetFloat("_WobbleSpeed",   0.45f);
            mat.renderQueue = 2000;
            EditorUtility.SetDirty(mat);

            // ── 3. だし汁ボリュームメッシュ・マテリアル ──
            var dashiVolMesh = BuildDashiVolumeMesh();
            var existingDV = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/DashiVolume.mesh");
            if (existingDV != null) { EditorUtility.CopySerialized(dashiVolMesh, existingDV); AssetDatabase.SaveAssets(); }
            else                      AssetDatabase.CreateAsset(dashiVolMesh, $"{MESH_DIR}/DashiVolume.mesh");
            dashiVolMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/DashiVolume.mesh");

            // ── DashiVolume マテリアル生成・更新（既存でも必ずシェーダー上書き） ──
            string dvMatPath = $"{UDON_MAT_DIR}/DashiVolume_Mat.mat";
            var dvMat = AssetDatabase.LoadAssetAtPath<Material>(dvMatPath);
            var dvShader = Shader.Find("SpaceFoodVR/DashiVolume");
            if (dvShader == null)
            {
                Debug.LogWarning("[SpaceFoodSetup] SpaceFoodVR/DashiVolume シェーダーが見つかりません。Standardを使用します。");
                dvShader = Shader.Find("Standard");
            }
            if (dvMat == null)
            {
                dvMat = new Material(dvShader) { name = "DashiVolume_Mat" };
                AssetDatabase.CreateAsset(dvMat, dvMatPath);
            }
            else
            {
                dvMat.shader = dvShader;
            }
            dvMat.SetColor("_CoreColor",     new Color(0.52f, 0.28f, 0.06f, 1f));
            dvMat.SetColor("_RimColor",      new Color(0.88f, 0.56f, 0.14f, 1f));
            dvMat.SetFloat("_FresnelPow",    2.0f);
            dvMat.SetFloat("_RimStr",        3.0f);
            dvMat.SetFloat("_Shininess",     320f);
            dvMat.SetFloat("_SpecStr",       2.5f);
            dvMat.SetFloat("_AlphaCenter",   0.25f);
            dvMat.SetFloat("_AlphaRim",      0.85f);
            dvMat.SetColor("_EmissionColor", Color.black);
            dvMat.SetFloat("_WobbleAmp",     0.072f);  // ±7.2cm半径に対して大きな変形
            dvMat.SetFloat("_WobbleSpeed",   0.75f);   // もっと速く動く
            dvMat.renderQueue = 3010;
            EditorUtility.SetDirty(dvMat);

            // ── 4. UdonNoodleCluster Prefab 生成・更新 ──
            var existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CLUSTER_PREFAB_PATH);
            if (existingPrefab == null)
            {
                var go = new GameObject("UdonNoodleCluster");
                go.AddComponent<MeshFilter>().sharedMesh = clusterMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                var rb = go.AddComponent<Rigidbody>();
                rb.useGravity = false;
                var col = go.AddComponent<SphereCollider>();
                col.radius = 0.10f;
                col.center = new Vector3(0f, 0.028f, 0f);
                go.AddComponent<UdonNoodleCluster>();

                // だし汁ボリューム（子オブジェクト）
                var dashiChild = new GameObject("DashiVolume");
                dashiChild.transform.SetParent(go.transform, false);
                dashiChild.AddComponent<MeshFilter>().sharedMesh = dashiVolMesh;
                dashiChild.AddComponent<MeshRenderer>().sharedMaterial = dvMat;

                PrefabUtility.SaveAsPrefabAsset(go, CLUSTER_PREFAB_PATH);
                Object.DestroyImmediate(go);
                Debug.Log("[SpaceFoodSetup] UdonNoodleCluster Prefab を作成しました: " + CLUSTER_PREFAB_PATH);
            }
            else
            {
                using (var scope = new PrefabUtility.EditPrefabContentsScope(CLUSTER_PREFAB_PATH))
                {
                    var root = scope.prefabContentsRoot;
                    var mf = root.GetComponent<MeshFilter>() ?? root.AddComponent<MeshFilter>();
                    mf.sharedMesh = clusterMesh;
                    var mr = root.GetComponent<MeshRenderer>() ?? root.AddComponent<MeshRenderer>();
                    if (mr.sharedMaterial == null) mr.sharedMaterial = mat;

                    // DashiVolume 子オブジェクトを更新 or 追加
                    var dvTr = root.transform.Find("DashiVolume");
                    if (dvTr == null)
                    {
                        var dvGO = new GameObject("DashiVolume");
                        dvGO.transform.SetParent(root.transform, false);
                        dvGO.AddComponent<MeshFilter>().sharedMesh = dashiVolMesh;
                        dvGO.AddComponent<MeshRenderer>().sharedMaterial = dvMat;
                    }
                    else
                    {
                        var dvMF = dvTr.GetComponent<MeshFilter>() ?? dvTr.gameObject.AddComponent<MeshFilter>();
                        dvMF.sharedMesh = dashiVolMesh;
                    }
                }
                Debug.Log("[SpaceFoodSetup] UdonNoodleCluster Prefab を更新しました（DashiVolume含む）");
            }

            // ── 5. シーン内の既存インスタンスも更新 ──
            var clusterInScene = Object.FindFirstObjectByType<UdonNoodleCluster>();
            if (clusterInScene != null)
            {
                var mf = clusterInScene.GetComponent<MeshFilter>();
                if (mf != null) mf.sharedMesh = clusterMesh;
                var dvTr = clusterInScene.transform.Find("DashiVolume");
                if (dvTr != null)
                {
                    var dvMF = dvTr.GetComponent<MeshFilter>();
                    if (dvMF != null) dvMF.sharedMesh = dashiVolMesh;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorUtility.DisplayDialog(
                "うどん塊メッシュ生成完了",
                "・UdonNoodleCluster.mesh (12本の麺コンポジット)\n" +
                "・DashiVolume.mesh (茶透明のだし汁ボリューム)\n" +
                "・UdonNoodleCluster.prefab を生成・更新しました。\n\n" +
                "シーンへの配置は:\n" +
                "SpaceFoodVR > Setup Udon Cluster Scene を実行してください。",
                "OK");
        }

        /// <summary>
        /// うどん塊シーンをセットアップ:
        /// UdonNoodleCluster + UdonBowl (だし雫のみ) + 箸 を配置。
        /// </summary>
        [MenuItem("SpaceFoodVR/Setup Udon Cluster Scene (体験３ 塊浮遊)", priority = 23)]
        public static void SetupUdonClusterScene()
        {
            // クラスターメッシュが未生成なら先に生成
            if (AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonNoodleCluster.mesh") == null)
                GenerateUdonClusterMesh();

            var clusterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CLUSTER_PREFAB_PATH);
            if (clusterPrefab == null)
            {
                EditorUtility.DisplayDialog("エラー",
                    "UdonNoodleCluster Prefab が見つかりません。\n先に Generate Udon Cluster Mesh を実行してください。", "OK");
                return;
            }

            // 既存のクラスターがあれば重複配置しない
            if (Object.FindFirstObjectByType<UdonNoodleCluster>() == null)
            {
                var clusterInst = (GameObject)PrefabUtility.InstantiatePrefab(clusterPrefab);
                // 丼の中心より少し上にスポーン（器から浮いた直後の位置）
                clusterInst.transform.position = new Vector3(0f, 1.20f, 0.50f);
                Debug.Log("[SpaceFoodSetup] UdonNoodleCluster をシーンに配置しました");
            }

            // DashiDrop prefab（まだなければ作成）
            string dashiPrefabPath = $"{UDON_PREFAB_DIR}/DashiDrop.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(dashiPrefabPath) == null)
            {
                var dashiGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dashiGo.name = "DashiDrop";
                dashiGo.transform.localScale = Vector3.one * 0.018f;
                Object.DestroyImmediate(dashiGo.GetComponent<SphereCollider>());
                dashiGo.AddComponent<DashiDrop>();
                PrefabUtility.SaveAsPrefabAsset(dashiGo, dashiPrefabPath);
                Object.DestroyImmediate(dashiGo);
            }

            // UdonBowl（既存があれば個別麺をゼロにリセット、なければ新規作成）
            var existingUdonBowl = Object.FindFirstObjectByType<UdonBowl>();
            if (existingUdonBowl != null)
            {
                // 旧セットアップの個別麺をゼロに → クラスターモードへ切り替え
                var so2 = new SerializedObject(existingUdonBowl);
                so2.FindProperty("m_noodleCount").intValue = 0;
                so2.FindProperty("m_dashiCount").intValue  = 5;
                so2.FindProperty("m_dashiSpreadRadius").floatValue = 0.18f;
                so2.FindProperty("m_noodlePrefab").objectReferenceValue = null;
                so2.ApplyModifiedProperties();
                Debug.Log("[SpaceFoodSetup] 既存 UdonBowl の麺数を 0 にリセットしました（クラスターモード）");
            }
            if (existingUdonBowl == null)
            {
                var bowlRoot = new GameObject("UdonBowl");
                bowlRoot.transform.position = new Vector3(0f, 1.10f, 0.50f);

                // 漆器椀ビジュアル（KyotoPlate皿メッシュを椀として流用 or シンプルSphere）
                var bowlVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bowlVisual.name = "BowlVisual";
                bowlVisual.transform.SetParent(bowlRoot.transform, false);
                bowlVisual.transform.localScale    = new Vector3(0.18f, 0.10f, 0.18f);
                bowlVisual.transform.localPosition = new Vector3(0f, -0.05f, 0f);

                // お椀メッシュが生成済みなら適用
                var bowlMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MESH_DIR}/UdonBowl.mesh");
                if (bowlMesh != null)
                {
                    bowlVisual.GetComponent<MeshFilter>().sharedMesh = bowlMesh;
                    bowlVisual.transform.localScale    = Vector3.one;
                    bowlVisual.transform.localPosition = new Vector3(0f, -0.048f, 0f);
                }

                if (!Directory.Exists(UDON_MAT_DIR)) Directory.CreateDirectory(UDON_MAT_DIR);
                string bowlMatPath = $"{UDON_MAT_DIR}/UdonBowl_Mat.mat";
                var bowlMat = AssetDatabase.LoadAssetAtPath<Material>(bowlMatPath);
                if (bowlMat == null)
                {
                    bowlMat = new Material(Shader.Find("Standard"))
                    {
                        name  = "UdonBowl_Mat",
                        color = new Color(0.12f, 0.04f, 0.02f, 1f), // 漆黒
                    };
                    bowlMat.SetFloat("_Glossiness", 0.90f);
                    bowlMat.SetFloat("_Metallic",   0.05f);
                    AssetDatabase.CreateAsset(bowlMat, bowlMatPath);
                }
                bowlVisual.GetComponent<Renderer>().sharedMaterial = bowlMat;
                Object.DestroyImmediate(bowlVisual.GetComponent<Collider>());

                var udonBowl = bowlRoot.AddComponent<UdonBowl>();
                var so = new SerializedObject(udonBowl);
                // だし雫のみ管理（麺は UdonNoodleCluster が担当）
                so.FindProperty("m_noodleCount").intValue = 0;
                so.FindProperty("m_dashiCount").intValue  = 5;
                so.FindProperty("m_dashiSpreadRadius").floatValue = 0.18f;
                var dashiPrefabObj = AssetDatabase.LoadAssetAtPath<GameObject>(dashiPrefabPath);
                if (dashiPrefabObj != null)
                    so.FindProperty("m_dashiDropPrefab").objectReferenceValue =
                        dashiPrefabObj.GetComponent<DashiDrop>();
                so.ApplyModifiedProperties();
                Debug.Log("[SpaceFoodSetup] UdonBowl をシーンに配置しました");
            }

            // 箸（まだなければ）
            string chopsticksPrefabPath = $"{UDON_PREFAB_DIR}/UdonChopsticks.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(chopsticksPrefabPath) != null
                && Object.FindFirstObjectByType<UdonChopsticks>() == null)
            {
                var chopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(chopsticksPrefabPath);
                var chopInst   = (GameObject)PrefabUtility.InstantiatePrefab(chopPrefab);
                chopInst.transform.position = new Vector3(0.22f, 1.15f, 0.50f);
                chopInst.transform.rotation = Quaternion.Euler(0f, 0f, 30f);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            // シーンを自動保存（Questビルドに反映させるため必須）
            EditorSceneManager.SaveOpenScenes();
            Debug.Log("[SpaceFoodSetup] シーンを保存しました");

            EditorUtility.DisplayDialog(
                "体験３ 塊浮遊 セットアップ完了",
                "【シーン配置】\n" +
                "・UdonNoodleCluster（麺の塊、Y=1.20m）\n" +
                "・UdonBowl（漆器椀 + だし雫×5、Y=1.10m）\n" +
                "・UdonChopsticks（丼の右横）\n\n" +
                "【演出】\n" +
                "・麺の塊が器に盛り付けたまま浮遊\n" +
                "・触ると塊全体がゆっくりと漂い始める\n" +
                "・だし雫が数滴、椀の周りを漂う\n\n" +
                "【重要】シーンは自動保存済みです。\n" +
                "【ハンドトラッキング注意】\n" +
                "UnityのPlay Modeでは動作しません。\n" +
                "MetaLink接続 or Questビルド後に確認してください。",
                "OK");
        }

        /// <summary>
        /// 麺クラスターを内包する茶透明のだし汁ボリュームメッシュを生成する。
        /// Lathe回転体で卵型の丸いボリュームを作成。
        /// 麺の外径（XZ≈8cm, H≈5.5cm）より10〜15%大きいサイズ。
        /// </summary>
        private static Mesh BuildDashiVolumeMesh()
        {
            // 右半断面プロファイル (r, y) - 卵型の丸いボリューム
            // 麺クラスター全体を包み込む形状（XZ半径9.5cm, 高さ8.5cm）
            var profile = new Vector2[]
            {
                new Vector2(0.000f, -0.015f), // 底中心
                new Vector2(0.040f, -0.013f), // 底の丸み開始
                new Vector2(0.076f,  0.000f), // 底から膨らむ
                new Vector2(0.093f,  0.016f), // 最大幅（下）
                new Vector2(0.096f,  0.030f), // 最大幅（中央）
                new Vector2(0.093f,  0.046f), // 最大幅（上）
                new Vector2(0.078f,  0.060f), // 上部の丸み
                new Vector2(0.044f,  0.070f), // 上部先細り
                new Vector2(0.000f,  0.072f), // 頂点
            };

            const int radial = 36; // 高解像度で滑らかに
            var verts = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();
            KinomeAppendLathe(verts, uvs, tris, profile, radial);

            var mesh = new Mesh { name = "DashiVolume" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.Optimize();
            return mesh;
        }

        /// <summary>
        /// お椀に盛り付けた状態の12本の麺コンポジットメッシュを生成する。
        /// Catmull-Rom スプラインで自然な曲線を描く各麺を合成。
        /// </summary>
        private static Mesh BuildNoodleClusterMesh()
        {
            const float noodleR   = 0.0040f; // 断面半径 4mm（直径8mm）
            const int   crossSides = 12;     // 断面辺数（12角形 ≈ 真円）
            const int   segsPerSpan = 14;    // Catmull-Romセグメント数/スパン

            // ── 12本の麺パス（Catmull-Romキーポイント）──
            // 全てお椀内（半径8cm, 高さ0〜5.5cm）に収まるように設計
            // 上の層ほど少しルーズに配置（少し崩れた自然な盛り付け）
            var noodlePaths = new Vector3[][]
            {
                // ── 底層 (y ≈ 0.003-0.008) ──
                new Vector3[] { // 右から左へ大きなアーク
                    new Vector3( 0.068f, 0.003f, -0.020f),
                    new Vector3( 0.020f, 0.004f,  0.040f),
                    new Vector3(-0.032f, 0.003f,  0.008f),
                    new Vector3(-0.070f, 0.004f, -0.010f),
                },
                new Vector3[] { // 手前から奥へのS字
                    new Vector3( 0.052f, 0.005f, -0.058f),
                    new Vector3( 0.000f, 0.004f, -0.008f),
                    new Vector3(-0.050f, 0.006f,  0.022f),
                    new Vector3(-0.062f, 0.005f,  0.050f),
                },
                new Vector3[] { // 斜め方向のアーク
                    new Vector3(-0.050f, 0.007f,  0.058f),
                    new Vector3( 0.012f, 0.006f,  0.024f),
                    new Vector3( 0.042f, 0.008f, -0.016f),
                    new Vector3( 0.040f, 0.007f, -0.062f),
                },
                // ── 第2層 (y ≈ 0.013-0.019) ──
                new Vector3[] { // 左から右への緩やかなアーク
                    new Vector3(-0.068f, 0.013f, -0.008f),
                    new Vector3(-0.010f, 0.012f, -0.048f),
                    new Vector3( 0.042f, 0.014f,  0.012f),
                    new Vector3( 0.062f, 0.013f,  0.048f),
                },
                new Vector3[] { // 短いS字
                    new Vector3( 0.060f, 0.016f, -0.040f),
                    new Vector3( 0.010f, 0.015f,  0.030f),
                    new Vector3(-0.040f, 0.017f,  0.060f),
                },
                new Vector3[] { // 複雑なS字カーブ
                    new Vector3(-0.040f, 0.018f, -0.060f),
                    new Vector3( 0.022f, 0.017f, -0.008f),
                    new Vector3( 0.010f, 0.020f,  0.060f),
                    new Vector3(-0.052f, 0.019f,  0.038f),
                },
                // ── 第3層 (y ≈ 0.023-0.030) ──
                new Vector3[] { // 幅広いアーク
                    new Vector3( 0.070f, 0.024f,  0.010f),
                    new Vector3( 0.000f, 0.023f, -0.042f),
                    new Vector3(-0.070f, 0.025f,  0.010f),
                    new Vector3(-0.052f, 0.024f,  0.058f),
                },
                new Vector3[] { // 対角線S字
                    new Vector3( 0.030f, 0.027f, -0.068f),
                    new Vector3(-0.028f, 0.026f,  0.012f),
                    new Vector3(-0.010f, 0.029f,  0.068f),
                },
                new Vector3[] { // 反対方向のアーク
                    new Vector3(-0.060f, 0.028f, -0.040f),
                    new Vector3( 0.010f, 0.030f,  0.020f),
                    new Vector3( 0.062f, 0.027f, -0.048f),
                },
                // ── 第4層 (y ≈ 0.034-0.044, 少し崩れ始め) ──
                new Vector3[] {
                    new Vector3( 0.042f, 0.036f,  0.060f),
                    new Vector3(-0.008f, 0.038f,  0.010f),
                    new Vector3(-0.052f, 0.035f, -0.040f),
                },
                new Vector3[] {
                    new Vector3(-0.030f, 0.040f, -0.058f),
                    new Vector3( 0.040f, 0.043f,  0.000f),
                    new Vector3( 0.054f, 0.040f,  0.050f),
                },
                // ── 最上層 (y ≈ 0.047-0.058, 一番ルーズ) ──
                new Vector3[] {
                    new Vector3( 0.022f, 0.048f,  0.062f),
                    new Vector3(-0.038f, 0.052f, -0.008f),
                    new Vector3(-0.050f, 0.048f, -0.040f),
                },
            };

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();

            foreach (var keyPoints in noodlePaths)
            {
                var path = CatmullRomSample(keyPoints, segsPerSpan);
                AppendNoodleTube(path, noodleR, crossSides, verts, norms, uvs, tris);
            }

            var mesh = new Mesh { name = "UdonNoodleCluster" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.Optimize();
            return mesh;
        }

        /// <summary>
        /// Catmull-Rom スプライン補間でキーポイント列を滑らかなパスに変換する。
        /// </summary>
        private static Vector3[] CatmullRomSample(Vector3[] keyPoints, int segsPerSpan)
        {
            int n = keyPoints.Length;
            // ファントムポイントを両端に追加して端点の速度を自然に
            var pts = new Vector3[n + 2];
            pts[0] = 2 * keyPoints[0] - keyPoints[1];
            for (int i = 0; i < n; i++) pts[i + 1] = keyPoints[i];
            pts[n + 1] = 2 * keyPoints[n - 1] - keyPoints[n - 2];

            int totalPoints = (n - 1) * segsPerSpan + 1;
            var path = new Vector3[totalPoints];
            int pi = 0;
            for (int span = 0; span < n - 1; span++)
            {
                Vector3 p0 = pts[span];
                Vector3 p1 = pts[span + 1];
                Vector3 p2 = pts[span + 2];
                Vector3 p3 = pts[span + 3];
                for (int s = 0; s < segsPerSpan; s++)
                {
                    float t = (float)s / segsPerSpan;
                    path[pi++] = CatmullRomEval(p0, p1, p2, p3, t);
                }
            }
            path[pi] = keyPoints[n - 1];
            return path;
        }

        private static Vector3 CatmullRomEval(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (
                2 * p1 +
                (-p0 + p2)               * t  +
                (2*p0 - 5*p1 + 4*p2 - p3) * t2 +
                (-p0 + 3*p1 - 3*p2 + p3)  * t3);
        }

        /// <summary>
        /// 指定パスに沿ってチューブメッシュを既存リストに追記する。
        /// BuildNoodleTubeMesh と同じアルゴリズムだが複数パスを合成できる。
        /// </summary>
        private static void AppendNoodleTube(
            Vector3[] path, float radius, int crossSides,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris)
        {
            int pathSegs     = path.Length - 1;
            int vertsPerRing = crossSides + 1;
            int vertOffset   = verts.Count;

            // ── 側面リング ──
            for (int i = 0; i <= pathSegs; i++)
            {
                Vector3 tangent;
                if      (i == 0)        tangent = (path[1]          - path[0]         ).normalized;
                else if (i == pathSegs) tangent = (path[pathSegs]   - path[pathSegs-1]).normalized;
                else                    tangent = (path[i+1]        - path[i-1]       ).normalized;

                Vector3 up    = Mathf.Abs(tangent.y) < 0.99f ? Vector3.up : Vector3.right;
                Vector3 right = Vector3.Cross(tangent, up).normalized;
                Vector3 fwd   = Vector3.Cross(right, tangent).normalized;

                float t = (float)i / pathSegs;
                for (int j = 0; j <= crossSides; j++)
                {
                    float   angle = (float)j / crossSides * Mathf.PI * 2f;
                    Vector3 nrm   = right * Mathf.Cos(angle) + fwd * Mathf.Sin(angle);
                    verts.Add(path[i] + nrm * radius);
                    norms.Add(nrm);
                    uvs.Add(new Vector2((float)j / crossSides, t));
                }
            }

            // ── 側面クワッド ──
            for (int i = 0; i < pathSegs; i++)
            {
                int baseA = vertOffset + i       * vertsPerRing;
                int baseB = vertOffset + (i + 1) * vertsPerRing;
                for (int j = 0; j < crossSides; j++)
                {
                    int a0 = baseA + j, a1 = baseA + j + 1;
                    int b0 = baseB + j, b1 = baseB + j + 1;
                    tris.Add(a0); tris.Add(b0); tris.Add(a1);
                    tris.Add(a1); tris.Add(b0); tris.Add(b1);
                }
            }

            // ── 端面キャップ ──
            AddTubeCap(path, 0,        radius, crossSides, true,  verts, norms, uvs, tris);
            AddTubeCap(path, pathSegs, radius, crossSides, false, verts, norms, uvs, tris);
        }

        private static void AddTubeCap(
            Vector3[] path, int pathIdx, float radius, int crossSides, bool flipNorm,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris)
        {
            int pathSegs = path.Length - 1;
            Vector3 tan = pathIdx == 0
                ? (path[1]        - path[0]        ).normalized
                : (path[pathSegs] - path[pathSegs-1]).normalized;
            Vector3 capNorm = flipNorm ? -tan : tan;
            Vector3 up2    = Mathf.Abs(tan.y) < 0.99f ? Vector3.up : Vector3.right;
            Vector3 right2 = Vector3.Cross(tan, up2).normalized;
            Vector3 fwd2   = Vector3.Cross(right2, tan).normalized;

            int centerIdx = verts.Count;
            verts.Add(path[pathIdx]);
            norms.Add(capNorm);
            uvs.Add(new Vector2(0.5f, 0.5f));

            int rimStart = verts.Count;
            for (int j = 0; j < crossSides; j++)
            {
                float   angle = (float)j / crossSides * Mathf.PI * 2f;
                Vector3 nrm   = right2 * Mathf.Cos(angle) + fwd2 * Mathf.Sin(angle);
                verts.Add(path[pathIdx] + nrm * radius);
                norms.Add(capNorm);
                uvs.Add(new Vector2(0.5f + Mathf.Cos(angle) * 0.5f,
                                    0.5f + Mathf.Sin(angle) * 0.5f));
            }
            for (int j = 0; j < crossSides; j++)
            {
                int next = (j + 1) % crossSides;
                if (flipNorm) { tris.Add(centerIdx); tris.Add(rimStart + next); tris.Add(rimStart + j); }
                else          { tris.Add(centerIdx); tris.Add(rimStart + j);    tris.Add(rimStart + next); }
            }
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
