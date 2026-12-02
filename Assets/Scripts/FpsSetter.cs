using UnityEngine;

public class FpsSetter : MonoBehaviour
{
    [SerializeField] private int targetFps = 30;

    void Awake()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = targetFps;
    }
}
