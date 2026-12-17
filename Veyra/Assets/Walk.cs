using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class Walk : MonoBehaviour {
    CharacterController body;
    float yaw, pitch;
    public float sensitivity = 2;
    public float turnSpeed = 120;
    Vector3 spawn;
    void Start() {
        spawn = transform.position;
        body = GetComponent<CharacterController>();
        Cursor.lockState = CursorLockMode.Locked;
        Application.targetFrameRate = 60;
    }
    // Pick up any view set by a cutscene or dialogue framing while the walker was disabled.
    void OnEnable() {
        yaw = transform.eulerAngles.y;
        var cam = Camera.main;
        if (cam && cam.transform.parent == transform) pitch = Mathf.Clamp(Mathf.DeltaAngle(0, cam.transform.localEulerAngles.x), -78, 78);
    }
    void Update() {
        if (Input.GetKeyDown(KeyCode.Escape)) return;
        if (Input.GetMouseButtonDown(0)) Cursor.lockState = CursorLockMode.Locked;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (Input.GetKeyDown(KeyCode.R)) {
            body.enabled = false;
            transform.position = spawn;
            body.enabled = true;
            yaw = pitch = 0;
        }
        yaw += Input.GetAxisRaw("Mouse X") * sensitivity;
        // Keyboard turning (accessibility, trackpads, automated play): left/right arrows.
        float turn = (Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
        yaw += turn * turnSpeed * Time.deltaTime;
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * sensitivity, -78, 78);
        transform.rotation = Quaternion.Euler(0,yaw,0);
        Camera.main.transform.localRotation = Quaternion.Euler(pitch,0,0);
        Vector3 v = new Vector3(Input.GetAxisRaw("Horizontal"),0,Input.GetAxisRaw("Vertical"));
        body.SimpleMove(transform.TransformDirection(Vector3.ClampMagnitude(v,1)) *
            (Input.GetKey(KeyCode.LeftShift) ? 5.2f : 2.8f));
    }
}
