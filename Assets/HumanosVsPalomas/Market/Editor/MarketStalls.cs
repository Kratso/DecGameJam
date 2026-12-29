using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.Editor
{
    /// <summary>Edit a face of a fitted stall without unpacking it or cloning materials.</summary>
    public sealed class MarketStalls : EditorWindow
    {
        const string Root = "Assets/HumanosVsPalomas/Market/";
        static readonly string[] Faces = { "South", "North" };
        static readonly string[] Finishes = { "Olive", "Rose", "Saffron", "Indigo", "Lagoon", "Paprika", "Teal" };
        static readonly string[] Displays = {
            "P01 Fruit display", "P02 Flowers display", "P03 Bread display", "P05 Ceramics display", "P06 Cheese display"
        };

        int face;

        [MenuItem("Humanos vs Palomas/Edit market stall")]
        static void Open() => GetWindow<MarketStalls>("Market stall");

        void OnSelectionChange() => Repaint();
        void OnEnable() => Undo.undoRedoPerformed += Repaint;
        void OnDisable() => Undo.undoRedoPerformed -= Repaint;

        static Transform Bay()
        {
            for (var t = Selection.activeTransform; t; t = t.parent)
            {
                if (!t.gameObject.scene.IsValid()) return null;
                if (t.Find("Roof/Roller") && t.Find("South/Display") && t.Find("North/Display")) return t;
                if (t.TryGetComponent<MarketAwning>(out _)) return t.Find("Bay 1");
            }
            return null;
        }

        void OnGUI()
        {
            var bay = Bay();
            if (!bay || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUILayout.HelpBox("In Edit Mode, select a stall or one of its meshes in the scene.", MessageType.Info);
                return;
            }

            var row = bay.GetComponentInParent<MarketAwning>();
            if (row)
            {
                EditorGUILayout.LabelField($"CoveredStalls {row.Stall}", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                    for (int i = 0; i < 3; ++i)
                    {
                        var other = row.transform.Find("Bay " + i);
                        if (GUILayout.Toggle(other == bay, other.name, "Button") && other != bay)
                            Selection.activeTransform = other;
                    }
            }
            else
                EditorGUILayout.LabelField(bay.name, EditorStyles.boldLabel);

            face = GUILayout.Toolbar(face, Faces);
            var side = bay.Find(Faces[face]);
            var wing = bay.Find("Roof/" + Faces[face]);
            var paint = wing.GetComponentInChildren<MeshRenderer>().sharedMaterial;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Canvas and hem", paint.name);
            for (int i = 0; i < Finishes.Length; i += 4)
            {
                using var strip = new EditorGUILayout.HorizontalScope();
                for (int j = i; j < Mathf.Min(i + 4, Finishes.Length); ++j)
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/" + Finishes[j] + ".mat");
                    if (!mat) continue;
                    bool chosen = GUILayout.Toggle(paint == mat, mat.name, "Button", GUILayout.Height(30));
                    var rect = GUILayoutUtility.GetLastRect();
                    rect.yMin = rect.yMax - 6;
                    rect.xMin += 2;
                    rect.xMax -= 2;
                    EditorGUI.DrawRect(rect, mat.GetColor("_Stripe"));
                    if (chosen && mat != paint) Paint(wing, mat);
                }
            }

            EditorGUILayout.Space();
            var display = side.Find("Display");
            if (!side.Find("Counter").gameObject.activeSelf || display.childCount > 1)
            {
                EditorGUILayout.HelpBox("This face holds a service point, a clothes rack or a custom arrangement. Its contents are kept in place.", MessageType.Info);
                return;
            }

            var old = display.childCount > 0 ? display.GetChild(0).gameObject : null;
            bool inherited = old && PrefabUtility.IsPartOfPrefabInstance(display) &&
                !PrefabUtility.IsAddedGameObjectOverride(old);
            EditorGUILayout.LabelField("Counter", old ? old.name : "Empty");
            if (inherited)
            {
                EditorGUILayout.HelpBox("Edit the counter in the source prefab variant.", MessageType.Info);
                return;
            }
            foreach (var name in Displays)
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/Goods/" + name + ".prefab");
                if (!asset || !GUILayout.Button(name)) continue;
                if (old && PrefabUtility.GetCorrespondingObjectFromSource(old) == asset) return;
                Replace(display, old, asset);
                return;
            }
        }

        static void Replace(Transform display, GameObject old, GameObject asset)
        {
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            var next = (GameObject)PrefabUtility.InstantiatePrefab(asset, display);
            Undo.RegisterCreatedObjectUndo(next, "Set market goods");
            if (old) Undo.DestroyObjectImmediate(old);
            Undo.CollapseUndoOperations(group);
        }

        static void Paint(Transform wing, Material mat)
        {
            var parts = wing.GetComponentsInChildren<MeshRenderer>(true);
            var roller = wing.parent.Find("Roller").GetComponentsInChildren<MeshRenderer>(true);
            if (roller[0].sharedMaterial == parts[0].sharedMaterial)
            {
                int first = parts.Length;
                System.Array.Resize(ref parts, first + roller.Length);
                roller.CopyTo(parts, first);
            }
            Undo.RecordObjects(parts, "Change canopy colour");
            foreach (var part in parts)
            {
                part.sharedMaterial = mat;
                PrefabUtility.RecordPrefabInstancePropertyModifications(part);
            }
        }
    }
}
