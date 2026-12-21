using UnityEngine;

public class LatteArtController : MonoBehaviour
{
    public enum Phase
    {
        Foam,
        Paint
    }

    [SerializeField] private MpmManager mpmManager;
    [SerializeField] private FoamInteraction foamInteraction;

    private Phase phase = Phase.Foam;
    private bool wasPainting;

    // FoamInteraction.Update()で取得した入力を使用するためLateUpdate
    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        bool hasMouse = foamInteraction.TryGetMouseData(out var mouse);

        mpmManager.SetDrag(
            hasMouse && mouse.isLeftButtonPressed,
            mouse.mousePosY0Plane,
            mouse.mouseVelY0Plane);

        if (phase == Phase.Foam && hasMouse && mouse.isRightButtonPressed)
            mpmManager.SpawnFoam(mouse.mousePosFoamOrY0, deltaTime);

        mpmManager.StepSimulation(deltaTime);

        if (phase == Phase.Paint && hasMouse && mouse.isRightButtonPressed &&
            foamInteraction.TryGetFoamHit(out var hitWS))
        {
            bool startsStroke = !wasPainting || mouse.wasRightPressedThisFrame;
            mpmManager.PaintStroke(hitWS, startsStroke);
            wasPainting = true;
        }
        else
        {
            wasPainting = false;
        }
    }

    public void OnBeginPaint()
    {
        if (phase == Phase.Foam && mpmManager.TryBeginPaint())
            phase = Phase.Paint;
    }

    public void OnResetLatte()
    {
        mpmManager.ResetSimulation();
        phase = Phase.Foam;
        wasPainting = false;
    }
}
