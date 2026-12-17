using System.Collections;
using System.IO;
using UnityEngine;

// A batch-only contact sheet pass. Use the same rigs, materials and props as the game.
public sealed partial class Departure {
    IEnumerator Portraits(string output){
        bool test=System.Environment.GetEnvironmentVariable("DEPARTURE_SCREEN_TEST")=="1";
        bool hairTest=System.Environment.GetEnvironmentVariable("DEPARTURE_HAIR_TEST")=="1";
        int width=test?720:480,height=test?800:560,layer=30;
        var stageRoot=new GameObject("Portrait studio").transform;
        stageRoot.position=new Vector3(125,30,125);
        var cam=new GameObject("Portrait camera").AddComponent<Camera>();
        cam.enabled=false;cam.cullingMask=1<<layer;
        cam.clearFlags=CameraClearFlags.SolidColor;
        cam.backgroundColor=new Color(.172f,.219f,.245f);
        cam.fieldOfView=23;cam.nearClipPlane=.05f;cam.farClipPlane=4;
        var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
        var photo=new Texture2D(width,height,TextureFormat.RGB24,false);
        cam.targetTexture=target;
        var unprojected=new MaterialPropertyBlock();
        unprojected.SetFloat("_Projection",0);
        int count=0;
        foreach(string id in File.ReadAllLines(Path.Combine(output,"ids.txt"))){
            if(id.Length==0)continue;
            AssertState(Resources.Load<GameObject>("People/"+id)!=null,"portrait prefab "+id);
            var rig=StationActor.Build(new Persona{id=id,hero=true},stageRoot);
            foreach(var t in rig.root.GetComponentsInChildren<Transform>())t.gameObject.layer=layer;
            var skin=rig.body.GetComponent<SkinnedMeshRenderer>();
            AssertState(skin.sharedMesh.GetBlendShapeIndex("viseme_PP")>=0 &&
                skin.sharedMesh.GetBlendShapeIndex("eyeSquintLeft")>=0,"facial controls "+id);
            skin.SetPropertyBlock(unprojected);skin.updateWhenOffscreen=true;
            var focus=rig.anchor.position;
            cam.transform.position=focus+(test?new Vector3(.035f,-.03f,.908f):new Vector3(.136f,-.076f,1.45f));
            cam.transform.LookAt(focus+Vector3.down*(test?.05f:.13f));
            string line=id=="ryn"?"ryn_first":id=="courier"?"courier_plea":id+"_open";
            int frames=!test?1:id=="sava"?64:id=="ivo"?212:id=="talla"?237:id=="officer"?65:id=="ryn"?125:62;
            if(hairTest)frames=150;
            var rest=rig.head.localRotation;
            yield return null;
            if(test && !hairTest)Voice.Play(line);
            for(int i=0;i<frames;i++){
                float t=i/30f;
                float turn=test?Mathf.SmoothStep(0,1,(t-.13f)/.51f)-Mathf.SmoothStep(0,1,(t-1.06f)/.57f):0;
                float glance=test && frames>180?Mathf.SmoothStep(0,1,(t-2.2f)/.68f)-Mathf.SmoothStep(0,1,(t-3.44f)/.64f):0;
                float angle=turn*29-glance*23;
                float blink=test?Mathf.Max(0,1-Mathf.Abs(t-1.13f)/.088f)*98:0;
                if(hairTest){
                    float Smooth(float a,float b)=>Mathf.SmoothStep(0,1,(t-a)/(b-a));
                    // Front three-quarter, profile, rear three-quarter. The camera
                    // holds still through each change in head direction.
                    float orbit=18+67*Smooth(1.4f,1.95f)+51*Smooth(3.07f,3.55f);
                    if(id=="talla" || id=="ref4")orbit=-orbit;
                    var centre=focus+new Vector3(0,-.084f,-.083f);
                    cam.transform.position=centre+Quaternion.Euler(0,orbit,0)*new Vector3(0,.06f,1.21f);
                    cam.transform.LookAt(centre);
                    turn=Smooth(.18f,.59f)-Smooth(1.03f,1.45f);
                    glance=Smooth(1.94f,2.29f)-Smooth(2.68f,3.14f);
                    angle=-31*turn+39*glance-36*(Smooth(3.51f,3.86f)-Smooth(4.02f,4.44f));
                    if(id=="talla" || id=="ref4")angle=-angle;
                }
                rig.face.Animate(1f/30,1+t,blink,test && !hairTest?Voice.Envelope:0,5-angle*.5f,-1);
                rig.head.localRotation=rest*Quaternion.Euler(5*turn+(hairTest?13*glance:0),angle,turn*5-glance*4);
                yield return new WaitForEndOfFrame();
                var old=RenderTexture.active;
                cam.Render();RenderTexture.active=target;
                photo.ReadPixels(new Rect(0,0,width,height),0,0);photo.Apply();
                RenderTexture.active=old;
                if(test)File.WriteAllBytes(Path.Combine(output,id+"_"+i.ToString("D4")+".jpg"),photo.EncodeToJPG(97));
                else File.WriteAllBytes(Path.Combine(output,id+".png"),photo.EncodeToPNG());
            }
            if(test){
                var hair=rig.root.GetComponent<HairMotion>();
                if(id=="sava" || id=="talla" || (hairTest && (id=="mira" || id=="ref4"))){
                    AssertState(hair && hair.PeakSwing>1 && hair.PeakSwing<(hairTest?39f:35f),"hair limits "+id);
                    Debug.Log("HAIR "+id+" peak "+hair.PeakSwing+" final "+hair.Swing+" peakMm "+hair.PeakOffset+" finalMm "+hair.TipOffset);
                }
                if(!hairTest){
                Debug.Log("TAKE "+id+" "+Voice.LineTime+" seconds");
                AssertState(Mathf.Abs(Voice.LineTime-frames/30f)<.08f,"take timing "+id);
                Voice.Stop();
                }
            }
            Debug.Log("PORTRAIT "+id+" shapes "+skin.sharedMesh.blendShapeCount);
            Destroy(rig.root.gameObject);
            if(++count%20==0){yield return null;yield return Resources.UnloadUnusedAssets();}
        }
        cam.targetTexture=null;RenderTexture.ReleaseTemporary(target);
        Destroy(photo);Destroy(cam.gameObject);Destroy(stageRoot.gameObject);
        Debug.Log("PORTRAITS COMPLETE "+count);
    }
}
