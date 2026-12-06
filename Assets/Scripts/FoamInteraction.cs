using UnityEngine;
using UnityEngine.InputSystem;
using System.Runtime.InteropServices;
using UnityEngine.Rendering;
using Unity.Collections;

public class FoamInteraction : MonoBehaviour
{
    public GraphicsBuffer rayCastBuffer;
    
    private Camera mainCamera;
    private Vector2 prevMousePosY0Plane;
    private Vector2 mousePosY0Plane;
    private Vector2 mouseVelY0Plane;
    private Vector2 mouseUV;
    private Vector3 foamHitWS;
    private bool isLeftButtonPressed;
    private bool isRightButtonPressed;
    private bool hasFoamHit;
    private bool hasY0Hit;

    void Awake()
    {
        mainCamera = Camera.main;
        rayCastBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf(typeof(Vector4)));
    }

    public class MouseData
    {
        public bool isRightButtonPressed;
        public bool isLeftButtonPressed;
        public Vector3 mousePosFoamOrY0;
        public Vector2 mousePosY0Plane;
        public Vector2 mouseVelY0Plane;
    }

    public bool TryGetMouseData(out MouseData mouseData)
    {
        mouseData = new();
        if (Mouse.current == null) return false;

        mouseData.mouseVelY0Plane = mouseVelY0Plane;

        if (!hasY0Hit) return false;

        mouseData.mousePosY0Plane = mousePosY0Plane;
        mouseData.mousePosFoamOrY0 = hasFoamHit ? foamHitWS : new Vector3(mousePosY0Plane.x, 0, mousePosY0Plane.y);
        mouseData.isRightButtonPressed = isRightButtonPressed;
        mouseData.isLeftButtonPressed = isLeftButtonPressed;

        return true;
    }

    public bool TryGetMouseUV(out Vector2 mousePosVpS)
    {
        mousePosVpS = new ();
        if (Mouse.current == null) return false;

        mousePosVpS = mouseUV;
        return true;
    }

    void Update()
    {
        if (Mouse.current == null) return;

        AsyncGPUReadback.Request(rayCastBuffer, OnCompleteReadBack);

        mouseUV = mainCamera.ScreenToViewportPoint(Mouse.current.position.ReadValue());

        hasY0Hit = RayCastToY0Plane(out mousePosY0Plane);
        if (Mouse.current.leftButton.isPressed)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                mouseVelY0Plane = Vector2.zero;
            } else {
                mouseVelY0Plane = (mousePosY0Plane - prevMousePosY0Plane) / Time.deltaTime;
            }

            prevMousePosY0Plane = mousePosY0Plane;
        }

        if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            mouseVelY0Plane = Vector2.zero;
        }

        isRightButtonPressed = Mouse.current.rightButton.isPressed;
        isLeftButtonPressed = Mouse.current.leftButton.isPressed;

    }

    private bool RayCastToY0Plane(out Vector2 mousePos)
    {
        mousePos = Vector2.zero;
        Vector2 screenPosition = Mouse.current.position.ReadValue();
        Ray ray = mainCamera.ScreenPointToRay(screenPosition);

        Plane plane = new(Vector3.up, Vector3.zero);

        if (plane.Raycast(ray, out float enter))
        {
            Vector3 hit = ray.GetPoint(enter);
            mousePos = new Vector2(hit.x, hit.z);
            return true;
        }
        return false;
    }

    void OnCompleteReadBack(AsyncGPUReadbackRequest request)
    {
        if (request.hasError) return;

        NativeArray<Vector4> data = request.GetData<Vector4>();
        foamHitWS = data[0];
        hasFoamHit = data[0].w > 0.5;
    }

    void OnDrawGizmos()
    {
        if (!hasFoamHit) return;

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(foamHitWS, 0.08f);
    }

    void OnDestroy()
    {
        rayCastBuffer?.Release();
    }

}
