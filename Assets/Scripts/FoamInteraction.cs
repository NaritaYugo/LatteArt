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
    private Vector2 mousePosFoamPlane;
    private float currFoamHeight;
    private Vector2 mouseVelY0Plane;
    private Vector2 mouseUV;
    private Vector3 foamHitWS;
    private bool isLeftButtonPressed;
    private bool isRightButtonPressed;
    private bool wasRightPressedThisFrame;
    private bool hasFoamHit;
    private bool hasFoamPlaneHit;
    private bool hasY0Hit;
    private bool waitingAsync;

    void Awake()
    {
        mainCamera = Camera.main;
        rayCastBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, Marshal.SizeOf(typeof(Vector4)));
    }

    public class MouseData
    {
        public bool isRightButtonPressed;
        public bool wasRightPressedThisFrame;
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

        if (!hasY0Hit || !hasFoamPlaneHit) return false;

        mouseData.mousePosY0Plane = mousePosY0Plane;
        mouseData.mousePosFoamOrY0 = new Vector3(mousePosFoamPlane.x, currFoamHeight, mousePosFoamPlane.y);
        mouseData.isRightButtonPressed = isRightButtonPressed;
        mouseData.wasRightPressedThisFrame = wasRightPressedThisFrame;
        mouseData.isLeftButtonPressed = isLeftButtonPressed;

        return true;
    }

    public bool TryGetFoamHit(out Vector3 _foamHitWS)
    {
        _foamHitWS = new();
        if (!hasFoamHit) return false;
        _foamHitWS = foamHitWS;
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

        if (!waitingAsync) {
            AsyncGPUReadback.Request(rayCastBuffer, OnCompleteReadBack);
            waitingAsync = true;
        }

        mouseUV = mainCamera.ScreenToViewportPoint(Mouse.current.position.ReadValue());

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

        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            currFoamHeight = hasY0Hit ? foamHitWS.y : 0; // クリック時の高さを保存
        }

        isRightButtonPressed = Mouse.current.rightButton.isPressed;
        wasRightPressedThisFrame = Mouse.current.rightButton.wasPressedThisFrame;
        isLeftButtonPressed = Mouse.current.leftButton.isPressed;

        hasY0Hit = RayCastToXZPlane(0f, out mousePosY0Plane);
        hasFoamPlaneHit = RayCastToXZPlane(currFoamHeight, out mousePosFoamPlane);
    }

    private bool RayCastToXZPlane(float height, out Vector2 mousePos)
    {
        mousePos = Vector2.zero;
        Vector2 screenPosition = Mouse.current.position.ReadValue();
        Ray ray = mainCamera.ScreenPointToRay(screenPosition);

        Plane plane = new(Vector3.up, new Vector3(0, height, 0));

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
        waitingAsync = false;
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
