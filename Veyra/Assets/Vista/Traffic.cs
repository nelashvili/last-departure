using UnityEngine;
public class Traffic:MonoBehaviour {
    public float speed, range, offset;
    public bool stopped;
    Vector3 start;
    void Awake(){ start=transform.localPosition; }
    void Update(){
        if(!stopped) offset+=Time.deltaTime*speed;
        transform.localPosition=start+new Vector3(Mathf.Repeat(offset+range,2*range)-range,Mathf.Sin(offset*.08f)*.3f,0);
    }
}
