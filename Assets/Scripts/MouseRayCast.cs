using UnityEngine;
using UnityEngine.InputSystem;

public class MouseRayCast : MonoBehaviour
{
    private Camera mainCamera;
    private Vector2 prevMousePos;
    public Vector2 MousePos {get; private set;} = new(-1f, -1f);
    public Vector2 MouseVel {get; private set;} = Vector2.zero;

    void Start()
    {
        mainCamera = Camera.main;
    }

    void Update()
    {
        if (Mouse.current == null) return;
        
        if (Mouse.current.leftButton.isPressed)
        {
            Vector2 screenPosition = Mouse.current.position.ReadValue();
            Ray ray = mainCamera.ScreenPointToRay(screenPosition);

            Plane plane = new(Vector3.up, Vector3.zero);

            if (plane.Raycast(ray, out float enter))
            {
                Vector3 hit = ray.GetPoint(enter);
                MousePos = new Vector2(hit.x, hit.z);
            }

            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                MouseVel = Vector2.zero;
            } else {
                MouseVel = (MousePos - prevMousePos) / Time.deltaTime;
            }

            prevMousePos = MousePos;
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            MousePos = new(-1f, -1f);
            MouseVel = Vector2.zero;
        }
    }
}
