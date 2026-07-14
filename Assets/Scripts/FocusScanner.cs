using UnityEngine;

// Handles the "聚焦/手电筒" scan mode used in Challenge 1 (观察类：视觉细节甄别).
// Hold the focus key (or right mouse button) to enter focus mode: a spotlight
// switches on and the camera narrows its field of view slightly, helping the
// player pick out the hidden lighting/shadow inconsistency among the decoy
// details scattered around the main editing area (主编辑区).
[RequireComponent(typeof(Camera))]
public class FocusScanner : MonoBehaviour
{
    [Header("Refs")]
    public Camera playerCamera;
    public Light focusLight;

    [Header("Settings")]
    public KeyCode focusKey = KeyCode.F;
    public float normalFOV = 60f;
    public float focusFOV = 45f;
    public float fovLerpSpeed = 8f;

    public bool IsFocusing { get; private set; }

    void Start()
    {
        if (playerCamera == null) playerCamera = GetComponent<Camera>();
        if (playerCamera == null) playerCamera = Camera.main;
        if (focusLight != null) focusLight.enabled = false;
        if (playerCamera != null) playerCamera.fieldOfView = normalFOV;
    }

    void Update()
    {
        IsFocusing = Input.GetKey(focusKey) || Input.GetMouseButton(1);

        if (focusLight != null && focusLight.enabled != IsFocusing)
            focusLight.enabled = IsFocusing;

        if (playerCamera != null)
        {
            float targetFOV = IsFocusing ? focusFOV : normalFOV;
            playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, targetFOV, Time.deltaTime * fovLerpSpeed);
        }
    }
}
