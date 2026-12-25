using UnityEditor;
using UnityEngine;
namespace HumanosVsPalomas.Editor
{
    internal class TourVerification : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] a,string[] b,string[] c,string[] d,bool reload)
        {
            if(!reload || !Application.isBatchMode || AssetDatabase.IsAssetImportWorkerProcess() || SessionState.GetBool("CheckedTour",false))return;
            SessionState.SetBool("CheckedTour",true);
            MarketChecks.VerifySavedScenes();
            Debug.Log("All three saved wooden layouts passed.");
        }
    }
}
