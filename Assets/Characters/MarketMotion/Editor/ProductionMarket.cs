using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    // Inspect the saved assets without closing an artist's current scene or prefab stage.
    public static class ProductionMarket
    {
        const string Game = "Assets/HumanosVsPalomas/";
        const string Scene = Game + "Scenes/ElMercado.unity";
        const string Art = Game + "Market/Prefabs/";
        const string Cast = "Assets/Characters/";

        [MenuItem("Humanos vs Palomas/Check production market")]
        public static void Verify()
        {
            var profile = AssetDatabase.LoadAssetAtPath<BuildProfile>(Game + "Editor/Market Development.asset");
            Require(profile && !profile.overrideGlobalScenes, "Market Development must use the global scene list.");
            Require(EditorBuildSettings.globalScenes.FirstOrDefault(s => s.enabled)?.path == Scene,
                "ElMercado must be the first enabled scene.");

            var assets = AssetDatabase.GetDependencies(Scene);
            foreach (var piece in new[] { "Buildings/E01 Ayuntamiento", "Dressing/Paving", "Shops/K01 Quiosco",
                         "Street/M01 Buzon", "Street/M02 Banco", "Stalls/CoveredStalls", "Stalls/Stall Base",
                         "Hands/Crumb", "Hands/FoldedPaper", "Hands/OpenPaper", "Hands/StampedLetter" })
                Require(assets.Contains(Art + piece + ".prefab"), "Missing market asset " + piece);
            foreach (var path in assets)
                Require(!path.StartsWith(Game + "Woodwork/") && !path.StartsWith(Game + "Prefabs/Props/") &&
                        !path.StartsWith(Game + "Prefabs/Dressing/") && path != Game + "Prefabs/CoveredStalls.prefab",
                    "Legacy artwork in ElMercado at " + path);

            var entry = Resources.Load<TeamTest>("TeamTest");
            Require(entry, "Missing TeamTest entry prefab.");
            using var bindings = new SerializedObject(entry);
            foreach (bool bird in new[] { false, true })
            {
                string role = bird ? "Pigeon" : "Human";
                var slot = bindings.FindProperty(bird ? "pigeon" : "human");
                var local = slot?.objectReferenceValue as Component;
                Require(local && AssetDatabase.GetAssetPath(local) == Game + "Prefabs/Players/" + role + ".prefab",
                    "Check the " + role + " spawn reference on TeamTest.");
                CheckActor(local.gameObject, bird);
                CheckActor(Resources.Load<GameObject>("Online" + role), bird);
            }
            var crowd = Resources.Load<CrowdSettings>("PlazaCrowd");
            Require(crowd && crowd.neighbours.Distinct().Count() >= 12, "Missing market neighbours.");
            foreach (var actor in crowd.neighbours)
            {
                Require(actor && AssetDatabase.GetAssetPath(actor).StartsWith(Cast + "Live/"),
                    "PlazaCrowd must use the live cast.");
                CheckActor(actor, false);
            }
            Debug.Log($"ElMercado passed with both roles, online players and {crowd.neighbours.Length} neighbours.");
        }

        static void CheckActor(GameObject actor, bool bird)
        {
            Require(actor, "Missing player prefab.");
            var animator = actor.GetComponent<Animator>();
            Require(animator && AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) == Take.Controller(bird),
                "Check the live controller on " + actor.name);
            var lods = actor.GetComponent<LODGroup>();
            Require(lods && lods.lodCount == 3, "Missing painted LODs on " + actor.name);
            foreach (var lod in lods.GetLODs())
            {
                var skin = lod.renderers.SingleOrDefault() as SkinnedMeshRenderer;
                Require(skin && skin.sharedMesh &&
                        AssetDatabase.GetAssetPath(skin.sharedMesh).StartsWith(Cast + "PaintedCast/Models/"),
                    "Check the painted mesh on " + actor.name);
            }
        }

        static void Require(bool ok, string issue)
        {
            if (!ok) throw new InvalidOperationException(issue);
        }
    }
}
