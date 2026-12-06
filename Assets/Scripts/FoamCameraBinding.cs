using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class FoamCameraBinding : MonoBehaviour
{
    [SerializeField] public FoamInteraction FoamInteraction;
    [SerializeField] public MpmManager MpmManager;
}