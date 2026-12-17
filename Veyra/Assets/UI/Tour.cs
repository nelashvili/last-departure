using UnityEngine;
using System.Collections;
using System.IO;

public static class Tour {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin() {
        string folder=System.Environment.GetEnvironmentVariable("VEYRA_TOUR");
        if(!string.IsNullOrEmpty(folder)) Camera.main.GetComponentInParent<Walk>().StartCoroutine(Film(folder));
    }
    static IEnumerator Film(string folder) {
        Application.runInBackground=true;
        yield return null;
        var camera=Camera.main;
        var walk=camera.GetComponentInParent<Walk>();
        walk.enabled=false;
        walk.GetComponent<CharacterController>().enabled=false;
        Object.FindFirstObjectByType<DeckUI>().enabled=false;
        for(int i=0;i<25;i++) yield return null;
        var pixels=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        Time.captureFramerate=30;
        for(int i=0;i<330;i++) {
            float t=i/329f;
            float path=t*.6f+.4f*Mathf.SmoothStep(0,1,t);
            float turn=Mathf.Sin(2*Mathf.PI*t);
            Vector3 pos=new Vector3(.55f-.86f*Mathf.Sin(t*3.5f),1.53f+.13f*Mathf.Cos(t*6),-4.8f+path*16.75f);
            camera.transform.position=pos;
            camera.transform.rotation=Quaternion.Euler(3.4f*Mathf.Sin(5*t),-14*turn+4*Mathf.SmoothStep(0,1,t),0);
            yield return new WaitForEndOfFrame();
            pixels.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0,false);
            File.WriteAllBytes(Path.Combine(folder,i.ToString("D4")+".jpg"),pixels.EncodeToJPG(95));
        }
        Application.Quit();
    }
}
