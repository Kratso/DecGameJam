using UnityEngine;
using UnityEngine.SceneManagement;

namespace HumanosVsPalomas
{
    /// <summary>Scene-specific artwork at the same hand origins as the original errand pieces.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(MarketLayout))]
    public sealed class MarketHandProps : MonoBehaviour
    {
        [SerializeField] GameObject foldedPaper;
        [SerializeField] GameObject openPaper;
        [SerializeField] GameObject stampedLetter;
        [SerializeField] GameObject crumb;

        internal static MarketHandProps In(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent<MarketHandProps>(out var art))
                    return art;
            return null;
        }

        internal static GameObject Resolve(Scene scene, string key)
        {
            var art = In(scene);
            if (art) return art.Model(key);
#if UNITY_EDITOR
            // An isolated Animator preview has no scene layout to supply the four hand props.
            if (UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(scene))
                return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/HumanosVsPalomas/Market/Prefabs/Hands/" + key + ".prefab");
#endif
            // The comparison plazas still use the original set.
            return Resources.Load<GameObject>("ErrandProps/" + key);
        }

        internal GameObject Model(string key) => key switch
        {
            "FoldedPaper" => foldedPaper,
            "OpenPaper" => openPaper,
            "StampedLetter" => stampedLetter,
            "Crumb" => crumb,
            _ => null
        };
    }
}
