using UnityEngine;
using UnityEngine.UI;

public class BrushUI : MonoBehaviour
{
    [SerializeField] private Slider red, green, blue, size;
    [SerializeField] private Image colorPreview;
    [SerializeField] private MpmManager mpmManager;

    private void Start() => Refresh();

    public void Refresh()
    {
        Color color = new Color(red.value, green.value, blue.value);
        colorPreview.color = color;
        mpmManager.SetBrush(color, size.value);
    }
}