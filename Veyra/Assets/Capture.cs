using UnityEngine;
using System.Collections;
using System.IO;
public static class Capture {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run() {
        string path=System.Environment.GetEnvironmentVariable("VEYRA_PREVIEW");
        if (!string.IsNullOrEmpty(path)) Camera.main.GetComponentInParent<Walk>().StartCoroutine(Save(path));
    }
    static IEnumerator Save(string path) {
        Camera.main.GetComponentInParent<Walk>().enabled=false;
        for (int i=0;i<35;i++) yield return null;
        yield return new WaitForEndOfFrame();
        var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        shot.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);
        shot.Apply();
        File.WriteAllBytes(path,shot.EncodeToPNG());
        Application.Quit();
    }
}
