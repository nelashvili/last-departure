using System.Collections;
using System.IO;
using UnityEngine;

public static class UiCheck {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run() {
        var path=System.Environment.GetEnvironmentVariable("VEYRA_UI_CHECK");
        if(!string.IsNullOrEmpty(path)) Camera.main.GetComponentInParent<Walk>().StartCoroutine(Check(path));
    }
    static void Expect(bool ok,string test) {
        if(!ok) { Debug.LogError("FAILED "+test); Application.Quit(1); throw new System.Exception(test); }
        Debug.Log("PASS "+test);
    }
    static IEnumerator Snap(string folder,string name) {
        yield return null;
        yield return new WaitForEndOfFrame();
        var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        img.ReadPixels(new Rect(0,0,img.width,img.height),0,0);
        img.Apply();
        File.WriteAllBytes(Path.Combine(folder,name+".png"),img.EncodeToPNG());
        Object.Destroy(img);
    }
    static IEnumerator Check(string path) {
        Application.runInBackground=true;
        yield return null;
        var ui=Object.FindFirstObjectByType<DeckUI>();
        var walk=Camera.main.GetComponentInParent<Walk>();
        Expect(ui && !ui.Focused,"out of range");
        yield return Snap(path,"Arrival");
        for(int i=0;i<2;i++) {
            ui.Key(KeyCode.Escape);
            Expect(ui.Mode=="Pause" && !walk.enabled && Time.timeScale==0,"pause");
            yield return Snap(path,"Pause");
            ui.Key(KeyCode.DownArrow); ui.Key(KeyCode.Return);
            Expect(ui.Mode=="Settings","settings");
            yield return Snap(path,"Settings");
            float previous=walk.sensitivity;
            var dir=previous>=4 ? KeyCode.LeftArrow : KeyCode.RightArrow;
            ui.Key(dir);
            Expect(walk.sensitivity!=previous,"sensitivity adjustment");
            ui.Key(dir==KeyCode.LeftArrow?KeyCode.RightArrow:KeyCode.LeftArrow);
            ui.Key(KeyCode.DownArrow);
            float scale=PlayerPrefs.GetFloat("ui.scale",1);
            ui.Key(scale>=1.2f?KeyCode.LeftArrow:KeyCode.RightArrow);
            Expect(!Mathf.Approximately(scale,PlayerPrefs.GetFloat("ui.scale")),"UI scale adjustment");
            ui.Key(scale>=1.2f?KeyCode.RightArrow:KeyCode.LeftArrow);
            ui.Key(KeyCode.DownArrow);
            var motion=PlayerPrefs.GetInt("ui.motion");
            ui.Key(KeyCode.Return);
            Expect(PlayerPrefs.GetInt("ui.motion")!=motion,"motion toggle");
            ui.Key(KeyCode.Return);
            ui.Key(KeyCode.Escape); ui.Key(KeyCode.Escape);
            Expect(walk.enabled && Time.timeScale==1 && Cursor.lockState==CursorLockMode.Locked,"resume");
        }
        walk.enabled=false;
        var body=walk.GetComponent<CharacterController>();
        body.enabled=false;
        var p=GameObject.Find("PromptAnchor").transform.position;
        walk.transform.position=new Vector3(p.x,.05f,p.z-1.65f);
        Camera.main.transform.LookAt(p);
        Physics.SyncTransforms();
        yield return null; yield return null;
        Expect(ui.Focused,"focus");
        var rot=Camera.main.transform.rotation;
        Camera.main.transform.Rotate(0,90,0);
        yield return null; yield return null;
        Expect(!ui.Focused,"look away");
        Camera.main.transform.rotation=rot;
        yield return null; yield return null;
        yield return Snap(path,"Focus");
        var block=GameObject.CreatePrimitive(PrimitiveType.Cube);
        block.transform.position=Vector3.Lerp(Camera.main.transform.position,p,.5f);
        Physics.SyncTransforms();
        yield return null; yield return null;
        Expect(!ui.Focused,"occlusion");
        Object.Destroy(block);
        yield return null; yield return null;
        ui.Key(KeyCode.E);
        Expect(ui.Mode=="Inspect","inspect");
        ui.Key(KeyCode.Return);
        Expect(ui.Lit,"lamp on");
        yield return Snap(path,"Inspect");
        yield return new WaitForSecondsRealtime(1.8f);
        Expect(!ui.Lit,"lamp off");
        ui.Key(KeyCode.E);
        Expect(ui.Mode=="Explore","dismiss");
        Debug.Log("UI CHECK COMPLETE");
        Application.Quit();
    }
}
