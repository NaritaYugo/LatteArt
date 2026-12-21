using UnityEngine;

public class LatteArtController : MonoBehaviour
{
    public enum Phase
    {
        Foam,
        Paint
    }

    [SerializeField] private MpmManager mpmManager;

    private Phase phase = Phase.Foam;

    private void Update()
    {
        mpmManager.StepSimulation(phase);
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
    }
}
