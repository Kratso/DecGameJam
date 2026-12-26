// Editor-only checks for the combined wooden playtest. No changes to the saved maps.
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.Editor
{
    internal sealed class CrowdAssets : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] added, string[] deleted, string[] moved,
            string[] oldPaths, bool reload)
        {
            if (!reload || !Application.isBatchMode || AssetDatabase.IsAssetImportWorkerProcess() ||
                SessionState.GetBool("CheckedPlazaCrowd", false))
                return;
            SessionState.SetBool("CheckedPlazaCrowd", true);
            Check();
        }

        [MenuItem("Humanos vs Palomas/Check plaza crowd")]
        static void Check()
        {
            const string root = "Assets/HumanosVsPalomas/Runtime/Crowds/Resources";
            var settings = AssetDatabase.LoadAssetAtPath<CrowdSettings>(root + "/PlazaCrowd.asset");
            if (!settings || settings.neighbours.Length != 12 || settings.neighbours.Distinct().Count() != 12 ||
                settings.neighbours.Any(p => !p || !p.GetComponent<Animator>()))
                throw new InvalidOperationException("The crowd must reference all twelve animated prefabs.");

            var enamel = AssetDatabase.LoadAssetAtPath<Material>("Assets/Characters/Neighbours/NeighbourEnamel.mat");
            foreach (string name in new[] { "OpenPaper", "FoldedPaper", "StampedLetter", "Crumb" })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{root}/ErrandProps/{name}.fbx");
                var filter = asset ? asset.GetComponentInChildren<MeshFilter>() : null;
                if (!filter || !filter.sharedMesh || filter.sharedMesh.vertexCount == 0 ||
                    filter.GetComponent<MeshRenderer>().sharedMaterial != enamel)
                    throw new InvalidOperationException($"Check the mesh and enamel material for {name}.");
            }

            MarketNeighbourChecks.Verify();
            Debug.Log("Plaza crowd passed. Twelve assigned neighbours and four hand props.");
        }
    }
}
