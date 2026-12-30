using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    /// <summary>Two painted looks on one skeleton. Receives the result of a change, never awards it.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(LODGroup))]
    public sealed class MarketOutfit : MonoBehaviour
    {
        [SerializeField] Mesh[] alternate;
        SkinnedMeshRenderer[] skins;
        Mesh[] original;

        public bool Changed { get; private set; }

        public void Confirm(bool changed)
        {
            if (Changed == changed) return;
            if (skins == null)
            {
                var levels = GetComponent<LODGroup>().GetLODs();
                if (alternate == null || levels.Length != alternate.Length)
                    throw new System.InvalidOperationException("Incomplete outfit on " + name);
                var binding = new SkinnedMeshRenderer[levels.Length];
                for (int i = 0; i < levels.Length; ++i)
                {
                    binding[i] = levels[i].renderers[0] as SkinnedMeshRenderer;
                    if (!binding[i] || !alternate[i] ||
                        binding[i].sharedMesh.bindposeCount != alternate[i].bindposeCount)
                        throw new System.InvalidOperationException("Incompatible outfit on " + name);
                }
                skins = binding;
                original = new Mesh[skins.Length];
                for (int i = 0; i < skins.Length; ++i)
                    original[i] = skins[i].sharedMesh;
            }

            // The import checks compare ordered bind poses at every distance. Keep
            // the animated bones, attachment transforms and the support correction.
            for (int i = 0; i < skins.Length; ++i)
                skins[i].sharedMesh = changed ? alternate[i] : original[i];
            Changed = changed;
        }
    }
}
