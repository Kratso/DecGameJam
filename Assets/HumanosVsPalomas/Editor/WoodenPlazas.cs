using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas.Editor
{
    /// <summary>Fit the scene-owned errands and optional map dressing in one undoable edit.</summary>
    public static class WoodenPlazas
    {
        const string Menu = "Humanos vs Palomas/Legacy/Fit wooden models";
        const string Root = "Assets/HumanosVsPalomas/";
        const string Props = Root + "Prefabs/Props/";
        const string Structures = Root + "Prefabs/Structures/";

        // Look up prefab assets, not instance names (e.g. "North-east awning").
        static readonly Dictionary<string, string> Frames = new Dictionary<string, string>
        {
            { "Awning", "AwningFrame" },
            { "AwningWide", "WideFrame" },
            { "Gallery", "GalleryFrame" },
            { "CentralBlock", "CentralBlockTrim" },
            { "Garden", "Garden" }
        };

        [MenuItem(Menu, true)]
        static bool CanFit() => !EditorApplication.isPlayingOrWillChangePlaymode
            && PrefabStageUtility.GetCurrentPrefabStage() == null
            && SceneManager.GetActiveScene().path != Root + "Scenes/ElMercado.unity";

        [MenuItem(Menu)]
        public static void FitOpenScene()
        {
            if (!CanFit())
                return;

            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            var layouts = roots.SelectMany(r => r.GetComponentsInChildren<MarketLayout>(true)).ToArray();
            if (layouts.Length != 1)
            {
                Debug.LogWarning("Open one plaza with a MarketLayout before fitting wooden models.");
                return;
            }

            var layout = layouts[0];
            var poses = new[] { layout.Newsstand, layout.Mailbox, layout.ShopWindow };
            if (poses.Any(pose => !pose || !pose.parent || pose.gameObject.scene != scene))
            {
                Debug.LogWarning("Check the newsstand, mailbox and shop window poses before fitting wooden models.");
                return;
            }

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fit wooden models");
            try
            {
                int count = Fit(layout.Newsstand.parent, "Newsstand")
                          + Fit(layout.Mailbox.parent, "Mailbox")
                          + Fit(layout.ShopWindow.parent, "ShopWindow");

                foreach (var t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
                {
                    if (!PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
                        continue;

                    string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                    if (string.IsNullOrEmpty(path))
                        continue;

                    string name = Path.GetFileNameWithoutExtension(path);
                    if (path.StartsWith(Props, StringComparison.Ordinal))
                    {
                        if (name == "ParkedCar" && t.Find("Body")?.GetComponent<Renderer>()?.sharedMaterial?.name == "Paprika")
                            name = "ParkedCarRed";
                        count += Fit(t, name, path);
                    }
                    else if (path.StartsWith(Structures, StringComparison.Ordinal) && Frames.TryGetValue(name, out string frame))
                        count += Fit(t, frame, path);
                }

                Undo.CollapseUndoOperations(group);
                Debug.Log(count == 0 ? $"No new wooden models to fit in {scene.name}."
                    : $"{scene.name} fitted {count} wooden models. Save the scene to keep the changes.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        static int Fit(Transform root, string model, string source = null)
        {
            var go = root.gameObject;
            if (go.TryGetComponent<MeshFilter>(out _) || go.TryGetComponent<Renderer>(out _))
                return 0;

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Woodwork/Models/" + model + ".fbx");
            if (!asset && source != null && source.StartsWith(Props, StringComparison.Ordinal))
                return 0; // A later layout can introduce more props.
            if (!asset || !asset.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh
                || !asset.TryGetComponent<MeshRenderer>(out var wood) || !wood.sharedMaterial)
                throw new InvalidOperationException($"Check the wooden model and material for {model}.");

            // Leave all colliders, nested prefabs, fabric and facade overrides in place.
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                // Restrict the swap to Unity primitives. Keep hand-placed models visible.
                if (!renderer.enabled || !renderer.TryGetComponent<MeshFilter>(out var block)
                    || AssetDatabase.GetAssetPath(block.sharedMesh) != "Library/unity default resources")
                    continue;
                if (source == null ? renderer.transform.parent != root
                                   : PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(renderer.gameObject) != source)
                    continue;
                if (model.EndsWith("Frame", StringComparison.Ordinal) && renderer.name != "Post")
                    continue;
                if (model == "CentralBlockTrim" && renderer.name == "Facade")
                    continue;

                Undo.RecordObject(renderer, "Hide blockout");
                renderer.enabled = false;
                if (source != null)
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            Undo.AddComponent<MeshFilter>(go).sharedMesh = filter.sharedMesh;
            Undo.AddComponent<MeshRenderer>(go).sharedMaterial = wood.sharedMaterial;
            return 1;
        }
    }
}
