using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SimpleCameraController : MonoBehaviour
{
    [Header("Zoom Settings")]
    [SerializeField] private float minZoom = 5f;
    [SerializeField] private float maxZoom = 20f;
    [SerializeField] private float zoomSpeed = 1f;
    [SerializeField] private float zoomSmoothTime = 0.2f;
    
    // Camera reference
    private Camera mainCamera;
    
    // Smoothing variables
    private float targetZoom;
    private float zoomVelocity;
    
    private void Start()
    {
        mainCamera = GetComponent<Camera>();
        targetZoom = mainCamera.orthographicSize;
    }
    
    private void Update()
    {
        // Zoom with mouse wheel
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (scroll != 0)
        {
            targetZoom -= scroll * zoomSpeed;
            targetZoom = Mathf.Clamp(targetZoom, minZoom, maxZoom);
        }
        
        // Apply smooth zoom
        mainCamera.orthographicSize = Mathf.SmoothDamp(
            mainCamera.orthographicSize,
            targetZoom,
            ref zoomVelocity,
            zoomSmoothTime
        );
        
        // Simple keyboard controls for testing
        float horizontal = Input.GetAxis("Horizontal");
        float vertical = Input.GetAxis("Vertical");
        
        if (horizontal != 0 || vertical != 0)
        {
            float moveSpeed = mainCamera.orthographicSize * 0.5f * Time.deltaTime;
            transform.position += new Vector3(horizontal * moveSpeed, vertical * moveSpeed, 0);
        }
    }
    
    // Method that can be called from other scripts to set zoom level
    public void SetZoomLevel(float zoom)
    {
        targetZoom = Mathf.Clamp(zoom, minZoom, maxZoom);
    }
    
    // Method that can be called to zoom in/out by a delta amount
    public void AdjustZoom(float delta)
    {
        targetZoom = Mathf.Clamp(targetZoom + delta, minZoom, maxZoom);
    }
}