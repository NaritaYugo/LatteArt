using UnityEngine;
using UnityEngine.UI;

public class FixedResolutionView : MonoBehaviour
{
    private const int Width = 1920;
    private const int Height = 1080;

    [SerializeField] private Camera sceneCamera;
    [SerializeField] private Canvas canvas;

    private RenderTexture sceneTexture;
    private RectTransform displayRect;
    private Camera outputCamera;

    private void Awake()
    {
        sceneTexture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32)
        {
            name = "LatteArt Scene",
            filterMode = FilterMode.Bilinear
        };
        sceneCamera.targetTexture = sceneTexture;
        sceneCamera.aspect = (float)Width / Height;

        var display = new GameObject("Scene View", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        displayRect = (RectTransform)display.transform;
        displayRect.SetParent(canvas.transform, false);
        displayRect.SetAsFirstSibling();

        var image = display.GetComponent<RawImage>();
        image.texture = sceneTexture;
        image.raycastTarget = false;

        var fitter = display.GetComponent<AspectRatioFitter>();
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fitter.aspectRatio = (float)Width / Height;

        outputCamera = new GameObject("Output Camera").AddComponent<Camera>();
        outputCamera.transform.SetParent(transform, false);
        outputCamera.cullingMask = 0;
        outputCamera.clearFlags = CameraClearFlags.SolidColor;
        outputCamera.backgroundColor = Color.black;
        outputCamera.allowHDR = false;
        outputCamera.allowMSAA = false;
    }

    public bool TryGetViewportPoint(Vector2 screenPosition, out Vector2 viewportPoint)
    {
        viewportPoint = default;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(displayRect, screenPosition, null, out var local))
            return false;

        Rect rect = displayRect.rect;
        if (!rect.Contains(local)) return false;

        viewportPoint = (local - rect.min) / rect.size;
        return true;
    }

    private void OnDestroy()
    {
        if (sceneCamera != null && sceneCamera.targetTexture == sceneTexture)
        {
            sceneCamera.targetTexture = null;
            sceneCamera.ResetAspect();
        }
        if (displayRect != null) Destroy(displayRect.gameObject);
        if (outputCamera != null) Destroy(outputCamera.gameObject);
        if (sceneTexture != null)
        {
            sceneTexture.Release();
            Destroy(sceneTexture);
        }
    }
}
