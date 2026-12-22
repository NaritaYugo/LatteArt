using UnityEngine;
using UnityEngine.InputSystem;
using System.Runtime.InteropServices;
using UnityEngine.Rendering;

public class FoamInteraction : MonoBehaviour
{
    public GraphicsBuffer rayCastBuffer;
    [SerializeField] private FixedResolutionView view;
    
    private Camera mainCamera;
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
    private bool hasMouseUV;
    private Vector2Int windowSize;
    private int viewVersion;

    void Awake()
    {
        mainCamera = Camera.main;
        rayCastBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, Marshal.SizeOf(typeof(Vector4)));
        rayCastBuffer.SetData(new Vector4[2]);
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
        if (!hasMouseUV || !hasFoamHit) return false;
        _foamHitWS = foamHitWS;
        return true;
    }

    public bool TryGetMouseUV(out Vector2 mousePosVpS, out int version)
    {
        mousePosVpS = mouseUV;
        version = viewVersion;
        return hasMouseUV;
    }

    void Update()
    {
        var mouse = Mouse.current;
        var currentSize = new Vector2Int(Screen.width, Screen.height);
        bool resized = windowSize != currentSize;
        if (resized)
        {
            windowSize = currentSize;
            Canvas.ForceUpdateCanvases();
        }

        bool wasInside = hasMouseUV;
        hasMouseUV = mouse != null && view.TryGetViewportPoint(mouse.position.ReadValue(), out mouseUV);
        bool resetPointer = resized || wasInside != hasMouseUV;
        if (resetPointer)
        {
            ++viewVersion;
            hasFoamHit = false;
        }

        if (!hasMouseUV)
        {
            hasY0Hit = false;
            hasFoamPlaneHit = false;
            mouseVelY0Plane = Vector2.zero;
            return;
        }

        if (!waitingAsync) {
            AsyncGPUReadback.Request(rayCastBuffer, OnCompleteReadBack);
            waitingAsync = true;
        }

        isRightButtonPressed = mouse.rightButton.isPressed;
        wasRightPressedThisFrame = mouse.rightButton.wasPressedThisFrame;
        isLeftButtonPressed = mouse.leftButton.isPressed;
        if (wasRightPressedThisFrame || !wasInside)
            currFoamHeight = hasFoamHit ? foamHitWS.y : 0f;

        Ray ray = mainCamera.ViewportPointToRay(mouseUV);
        Vector2 prevMousePos = mousePosY0Plane;
        bool hadY0Hit = hasY0Hit;
        hasY0Hit = RayCastToXZPlane(ray, 0f, out mousePosY0Plane);
        hasFoamPlaneHit = RayCastToXZPlane(ray, currFoamHeight, out mousePosFoamPlane);
        mouseVelY0Plane = !resetPointer && hadY0Hit && hasY0Hit && isLeftButtonPressed &&
                          !mouse.leftButton.wasPressedThisFrame && Time.deltaTime > 0f
            ? (mousePosY0Plane - prevMousePos) / Time.deltaTime
            : Vector2.zero;
    }

    private static bool RayCastToXZPlane(Ray ray, float height, out Vector2 mousePos)
    {
        mousePos = Vector2.zero;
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
        if (request.hasError || !hasMouseUV) return;

        var data = request.GetData<Vector4>();
        if (data[1].x != viewVersion) return;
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
