using DG.Tweening;
using UnityEngine;
using System;

public class Eraser_Controller : MonoBehaviour
{
    private bool isTap = false;
    public static bool isDragging = false;
    private Vector3 initialMousePos;
    [SerializeField] Vector3 offset;
    private Camera mainCamera;
    [SerializeField]
    public SpriteRenderer spriteRenderer;
    // Clamp drag position
    [Space(5)]
    [SerializeField] private float xBound = 100f;
    [SerializeField] private float yBound = 100f;
    [Space]
    [SerializeField] private float dragThreshold = 0.1f;

    // Actions for pick and release events
    [Space(5)]
    public Action onEraserPicked;
    public Action onEraserReleased;

    void Start()
    {
        // Cache the main camera for performance
        mainCamera = Camera.main;
        isDragging = false;
    }

    void Update()
    {
        if (Game_Manager.instance.haltInput || Game_Manager.instance.ui_Manager.IsUIScreenActive())
            return;

        // Check for mouse button down to start potential drag
        if (Input.GetMouseButtonDown(0))
        {
            Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(Input.mousePosition);

            isTap = true;
            isDragging = false;
            initialMousePos = mouseWorldPos;
            onEraserPicked?.Invoke(); // Trigger pick event
        }

        // Check if mouse movement exceeds drag threshold
        if (isTap && !isDragging)
        {
            Vector3 currentMousePos = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            float distance = Vector3.Distance(initialMousePos, currentMousePos);
            if (distance > dragThreshold)
            {
                isDragging = true;
            }
        }

        // Stop dragging when mouse button is released
        if (Input.GetMouseButtonUp(0))
        {
            isDragging = false;
            isTap = false;
            onEraserReleased?.Invoke(); // Trigger release event
        }

        // Update position while dragging
        if (isTap)
        {
            // Convert mouse position to world position
            Vector3 mouseWorldPos = mainCamera.ScreenToWorldPoint(Input.mousePosition);
            mouseWorldPos.z = transform.position.z; // Maintain the object's z position
            // Calculate new position with offset
            Vector3 newPosition = mouseWorldPos + offset;
            // Clamp position to stay within xBound and yBound
            newPosition.x = Mathf.Clamp(newPosition.x, -xBound, xBound);
            newPosition.y = Mathf.Clamp(newPosition.y, -yBound, yBound);
            // Update sprite position
            transform.position = newPosition;
        }
        spriteRenderer.gameObject.SetActive(isTap);
    }

}