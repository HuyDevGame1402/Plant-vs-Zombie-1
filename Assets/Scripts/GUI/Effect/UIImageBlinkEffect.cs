using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

[RequireComponent(typeof(Image))]
public class UIImageBlinkEffect : MonoBehaviour
{
    private Image image;
    private Tween currentTween;

    [Header("Blink Settings")]
    [SerializeField] private float duration = 0.5f;

    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color blinkColor = new Color32(125, 125, 125, 255);

    private void Awake()
    {
        image = GetComponent<Image>();
    }

    /// <summary>
    /// Chạy hiệu ứng đưa màu Image trở về White.
    /// </summary>
    public void PlayWhite()
    {
        StopCurrentTween();

        currentTween = image.DOColor(normalColor, duration)
            .SetEase(Ease.OutQuad);
    }

    /// <summary>
    /// Chạy hiệu ứng nhấp nháy liên tục giữa White và #7D7D7D.
    /// </summary>
    public void PlayBlink()
    {
        StopCurrentTween();

        image.color = normalColor;

        currentTween = image.DOColor(blinkColor, duration)
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo);
    }

    /// <summary>
    /// Dừng hiệu ứng hiện tại.
    /// </summary>
    public void StopEffect()
    {
        StopCurrentTween();
    }

    private void StopCurrentTween()
    {
        if (currentTween != null && currentTween.IsActive())
        {
            currentTween.Kill();
        }

        currentTween = null;
    }

    private void OnDestroy()
    {
        StopCurrentTween();
    }
}
