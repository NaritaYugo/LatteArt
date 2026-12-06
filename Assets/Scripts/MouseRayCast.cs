using UnityEngine;
using UnityEngine.InputSystem;

public class MouseRayCast : MonoBehaviour
{
    private Camera mainCamera;
    private Vector2 prevMousePos;
    public Vector2 MousePos {get; private set;} = new(-1e10f, -1e10f);
    public Vector2 MouseUV {get; private set;} = new(-1e10f, -1e10f);
    public Vector2 MouseVel {get; private set;} = Vector2.zero;
    public bool IsMouseRightPressed {get; private set;} = false;

    void Start()
    {
        mainCamera = Camera.main;
    }

    void Update()
    {
        if (Mouse.current == null) return;

        MouseUV = mainCamera.ScreenToViewportPoint(Mouse.current.position.ReadValue());
        
        if (Mouse.current.leftButton.isPressed)
        {
            MousePos = GetMousePos();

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
            MousePos = new(-1e10f, -1e10f);
            MouseVel = Vector2.zero;
        }

        if (Mouse.current.rightButton.isPressed)
        {
            MousePos = GetMousePos();
            IsMouseRightPressed = true;
        } else
        {
            IsMouseRightPressed = false;
        }
    }

    public Vector2 GetMousePos()
    {
        var mousePos = new Vector2(-1f, -1f);
        Vector2 screenPosition = Mouse.current.position.ReadValue();
        Ray ray = mainCamera.ScreenPointToRay(screenPosition);

        Plane plane = new(Vector3.up, Vector3.zero);

        if (plane.Raycast(ray, out float enter))
        {
            Vector3 hit = ray.GetPoint(enter);
            mousePos = new Vector2(hit.x, hit.z);
        }
        return mousePos;
    }
}
