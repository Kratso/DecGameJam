using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HumanosVsPalomas.Editor
{
    public static class MarketChecks
    {
        const string FirstScene = "Assets/HumanosVsPalomas/Scenes/ElMercado.unity";
        static readonly string[] ScenePaths =
        {
            FirstScene,
            "Assets/HumanosVsPalomas/Scenes/LaRotonda.unity",
            "Assets/HumanosVsPalomas/Scenes/LasGemelas.unity",
        };

        public static void VerifySavedScenes()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Use the menu command to check the open scene.");

            var first = EditorBuildSettings.scenes.FirstOrDefault(scene => scene.enabled);
            Require(first?.path == FirstScene, "ElMercado must be the first enabled build scene.");
            foreach (var path in ScenePaths)
            {
                EditorSceneManager.OpenScene(path);
                VerifyOpenScene();
            }
        }

        [MenuItem("Humanos vs Palomas/Check map layout")]
        static void VerifyOpenScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            Require(ScenePaths.Contains(scene.path), "Open one of the map scenes before checking the layout.");
            var objects = scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true)).ToArray();
            foreach (var item in objects)
            {
                Require(!PrefabUtility.IsPrefabAssetMissing(item.gameObject), $"Missing prefab on {item.name}.");
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject) == 0,
                    $"Missing script on {item.name}.");
                if (item.TryGetComponent<Renderer>(out var renderer))
                    Require(renderer.sharedMaterials.All(m => m && m.shader && m.shader.isSupported),
                        $"Missing or unsupported material on {item.name}.");
            }

            var layouts = objects.Select(t => t.GetComponent<MarketLayout>()).Where(layout => layout).ToArray();
            Require(layouts.Length == 1, "Expected one MarketLayout.");
            var market = layouts[0];
            Require(market.HumanStarts.Count >= 4 && market.PigeonPerches.Count >= 1,
                "The first playtest needs four human starts and at least one pigeon perch.");

            Physics.SyncTransforms();
            var used = new HashSet<Vector3>();
            var errands = new[] { market.Newsstand, market.Mailbox, market.Bench, market.ShopWindow };
            foreach (var pose in market.HumanStarts.Concat(market.PigeonPerches).Concat(errands))
            {
                Require(pose && pose.gameObject.activeInHierarchy && pose.gameObject.scene == scene,
                    "Unassigned, inactive or external market pose.");
                var point = pose.position;
                Require(used.Add(point), $"Duplicate position at {pose.name}.");
                Require(Physics.Raycast(point + Vector3.up * 0.1f, Vector3.down, 0.2f),
                    $"No surface below {pose.name} at {point}.");
                Require(!Physics.CheckCapsule(point + Vector3.up * 0.4f, point + Vector3.up * 1.5f, 0.3f),
                    $"Blocked pose at {pose.name} ({point}).");
            }
            Debug.Log($"{scene.name} passed with {market.HumanStarts.Count} human starts, " +
                $"{market.PigeonPerches.Count} perches and {errands.Length} errands.");
        }

        static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
