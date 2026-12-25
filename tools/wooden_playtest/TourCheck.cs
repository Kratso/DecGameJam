using System;
using System.Collections;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using HumanosVsPalomas;
using static HumanosVsPalomas.TeamTest;
public class TourCheck : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Check()
    {
        if (!Environment.GetCommandLineArgs().Contains("-tourCheck")) return;
        var go = new GameObject("Tour check");
        DontDestroyOnLoad(go);
        go.AddComponent<TourCheck>();
    }
    void Expect(bool ok,string detail)
    {
        if(ok)return;
        Debug.LogError("Tour failed "+detail);
        Application.Quit(2);
        throw new Exception(detail);
    }
    void Photo(string name)
    {
        var c=Camera.main;
        var rt=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
        var prev=RenderTexture.active;
        c.targetTexture=rt;
        c.Render();
        RenderTexture.active=rt;
        var t=new Texture2D(960,540,TextureFormat.RGBA32,false);
        t.ReadPixels(new Rect(0,0,960,540),0,0,false);
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),name+".960x540.raw"),t.GetRawTextureData());
        Destroy(t);
        c.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
    }
    IEnumerator Start()
    {
        Application.runInBackground=true;
        Time.captureDeltaTime=1f/60;
        yield return null;
        yield return null;
        var driver=FindAnyObjectByType<TeamTest>();
        Expect(driver&&driver.MenuOpen,"team menu");
        driver.Travel(2);
        for(int i=0;i<5;i++)yield return null;
        driver=FindAnyObjectByType<TeamTest>();
        Expect(driver&&driver.MenuOpen&&driver.gameObject.scene.buildIndex==2,"menu travel");
        driver.Travel(0);
        for(int i=0;i<5;i++)yield return null;
        for(int i=0;i<3;i++){
            driver=FindAnyObjectByType<TeamTest>();
            string map=SceneManager.GetActiveScene().name;
            Expect(driver&&driver.gameObject.scene.buildIndex==i,"scene "+i);
            Expect(FindObjectsByType<TeamTest>().Length==1,"one selector");
            if(i!=0)Expect(driver.Current==Team.Paloma&&!driver.MenuOpen,"carry pigeon");
            var meshes=FindObjectsByType<MeshRenderer>().Where(r=>r.enabled).ToArray();
            Expect(meshes.All(r=>r.sharedMaterial&&r.sharedMaterial.shader.isSupported),"materials");
            int wood=meshes.Count(r=>r.sharedMaterial.name=="PaintedWood");
            Expect(wood==new[]{246,140,139}[i],"wood "+wood);
            var view=Camera.main.GetComponent<ThirdPersonCamera>();
            foreach(var team in new[]{Team.Human,Team.Paloma}){
                driver.Choose(team);
                yield return null;
                var p=driver.Player;
                Expect(p&&p.GetComponent<Animator>().runtimeAnimatorController&&p.GetComponentsInChildren<Renderer>().Any(r=>r.enabled&&r.sharedMaterial),"animated "+team);
                var start=p.transform.position;
                var dir=view.ToWorld(0,1);
                Expect(!Camera.main.orthographic&&!driver.MenuOpen,"orbit mode");
                if(team==Team.Human){
                    p.GetComponent<HumanControls>().enabled=false;
                    p.GetComponent<HumanMotor>().Move(dir,true);
                }else{
                    p.GetComponent<PigeonControls>().enabled=false;
                    var m=p.GetComponent<PigeonMotor>();
                    Expect(m.Current==PigeonMotor.Mode.Perch,"perch");
                    m.TakeOff();
                    m.Move(dir,1,false);
                }
                yield return null;
                for(int f=0;f<56;f++)yield return null;
                var dist=(p.transform.position-start).magnitude;
                Debug.Log($"Tour {map} {wood} wooden placements, {team} moved {dist:F2} m from {start} to {p.transform.position}, camera {Camera.main.transform.position}");
                Expect(dist>(team==Team.Human?.3f:2f),"movement "+team);
                Expect(Vector3.Distance(view.Pivot,Camera.main.transform.position)<4f,"tracking");
                if(team==Team.Paloma)Expect(p.GetComponent<PigeonMotor>().Current==PigeonMotor.Mode.Fly,"flying");
                var animator=p.GetComponent<Animator>();
                Expect(animator.GetCurrentAnimatorClipInfo(0).Length>0,"active animation");
                Debug.Log("Tour active clip "+animator.GetCurrentAnimatorClipInfo(0)[0].clip.name);
                Photo(map+"-"+team);
                if(team==Team.Paloma){
                    var m=p.GetComponent<PigeonMotor>();
                    m.Move(dir,-1,false);
                    for(int f=0;f<250&&m.Current==PigeonMotor.Mode.Fly;f++)yield return null;
                    Expect(m.Current==PigeonMotor.Mode.Ground,"landing "+map);
                    Debug.Log("Tour landed on "+map+" at "+p.transform.position);
                    m.TakeOff();
                    m.Move(dir,1,false);
                    for(int f=0;f<20;f++)yield return null;
                    Expect(m.Current==PigeonMotor.Mode.Fly,"second takeoff");
                }
            }
            driver.Travel((i+1)%3);
            for(int f=0;f<5;f++)yield return null;
        }
        driver=FindAnyObjectByType<TeamTest>();
        driver.Choose(Team.Human);
        yield return null;
        driver.Travel(1);
        for(int f=0;f<6;f++)yield return null;
        driver=FindAnyObjectByType<TeamTest>();
        Expect(driver.Current==Team.Human&&!driver.MenuOpen,"carry human");
        Debug.Log("Tour PASS. All six combinations, menu and both team transfers.");
        Application.Quit(0);
    }
}
