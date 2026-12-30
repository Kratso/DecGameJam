using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    // Optional G1 fitting samples. This is a visual receipt of a decision, not a local award.
    // Bind all three meshes to the current rig before touching any renderer.
    public sealed class Fitting
    {
        public const string Folder = "Assets/Characters/MarketFittings/";
        static readonly string[] Tags = { "_Near", "_Mid", "_Far" };
        static string Wardrobe(string look) => look switch
        {
            "Alba" or "Hugo" or "Iris" or "Nico" or "Violeta" => "Track",
            "Bruno" or "Paco" => "SailCap",
            "Lena" or "Rosa" => "TrackStraw",
            "Dani" or "Ines" or "Leo" => "Sail",
            _ => null
        };

        readonly List<(SkinnedMeshRenderer skin, Mesh original, Transform[] rest, Mesh changed, Transform[] fitted)>
            parts = new();

        public bool Available => parts.Count == Tags.Length;
        public bool Changed { get; private set; }

        public Fitting(GameObject model, string look)
        {
            string item = Wardrobe(look);
            if (item == null || !model.GetComponentInChildren<LODGroup>()) return;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + look + "_" + item + ".fbx");
            if (!source) return;

            var body = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var variants = source.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var joints = model.GetComponentsInChildren<Transform>(true);
            foreach (string tag in Tags)
            {
                var old = body.Single(s => s.name.EndsWith(tag, StringComparison.Ordinal));
                var variant = variants.Single(s => s.name.EndsWith(tag, StringComparison.Ordinal));
                var bones = variant.bones.Select(b => joints.Single(j => j.name == b.name)).ToArray();
                if (bones.Length != variant.sharedMesh.bindposes.Length)
                    throw new InvalidOperationException("Incomplete fitting for " + look + tag);
                parts.Add((old, old.sharedMesh, old.bones, variant.sharedMesh, bones));
            }
        }

        public void Confirm(bool equipped)
        {
            if (!Available || Changed == equipped) return;
            foreach (var p in parts)
            {
                p.skin.bones = equipped ? p.fitted : p.rest;
                p.skin.sharedMesh = equipped ? p.changed : p.original;
            }
            Changed = equipped;
        }
    }
}