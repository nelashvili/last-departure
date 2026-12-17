using UnityEngine;
using System.Collections;
using System.IO;

public static class FrameCheck {
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin() {
        string path=System.Environment.GetEnvironmentVariable("VEYRA_WALK_CHECK");
        if(!string.IsNullOrEmpty(path)) Camera.main.GetComponentInParent<Walk>().StartCoroutine(Measure(path));
    }
    static IEnumerator Measure(string path) {
        Application.runInBackground=true;
        yield return null;
        var walk=Camera.main.GetComponentInParent<Walk>();
        walk.enabled=false;
        var body=walk.GetComponent<CharacterController>();
        for(int i=0;i<90;i++) yield return null;
        var samples=new System.Collections.Generic.List<float>();
        double t=Time.realtimeSinceStartupAsDouble;
        Vector3 start=body.transform.position;
        while(body.transform.position.z<11 && Time.realtimeSinceStartupAsDouble-t<12) {
            body.SimpleMove(Vector3.forward*2.3f);
            yield return null;
            samples.Add(Time.unscaledDeltaTime*1000);
        }
        double duration=Time.realtimeSinceStartupAsDouble-t;
        samples.Sort();
        string msg=$"{Screen.width}x{Screen.height}, {samples.Count} frames over {duration:F2}s, mean {samples.Count/duration:F1} fps, p95 {samples[(int)(samples.Count*.95f)]:F1} ms, start {start}, finish {body.transform.position}";
        File.WriteAllText(path,msg);
        Application.Quit();
    }
}
