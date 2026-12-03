using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;

public class ReadySetPlantAnimation : MonoBehaviour
{
    [Header("UI Images")]
    [SerializeField] private Image readyImage;
    [SerializeField] private Image setImage;
    [SerializeField] private Image plantImage;

    [Header("Scale Settings")]
    [SerializeField] private Vector3 targetScale = new Vector3(1.2f, 1.2f, 1f);

    [Header("Animation Settings")]
    [SerializeField] private float textDuration = 1f;
    [SerializeField] private float plantDuration = 1f;

    private Vector3 originalScale = Vector3.one;

    private void Awake()
    {
        originalScale = Vector3.one;

        // Ẩn toàn bộ ảnh khi bắt đầu
        readyImage.gameObject.SetActive(false);
        setImage.gameObject.SetActive(false);
        plantImage.gameObject.SetActive(false);
    }

    public IEnumerator PlayAnimation()
    {
        // READY...
        yield return StartCoroutine(PlayText(readyImage));

        // SET...
        yield return StartCoroutine(PlayText(setImage));

        // PLANT!
        plantImage.gameObject.SetActive(true);

        yield return new WaitForSeconds(plantDuration);

        plantImage.gameObject.SetActive(false);
    }

    private IEnumerator PlayText(Image image)
    {
        image.gameObject.SetActive(true);

        // Đưa scale về mặc định
        image.rectTransform.localScale = originalScale;

        // Tăng scale từ 1 lên targetScale trong đúng textDuration
        Tween scaleTween = image.rectTransform
            .DOScale(targetScale, textDuration)
            .SetEase(Ease.Linear)
            .SetUpdate(false);

        // Chờ tween hoàn thành
        yield return scaleTween.WaitForCompletion();

        // Ẩn ảnh sau khi hoàn thành
        image.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        // Tránh tween còn chạy khi object bị tắt
        DOTween.Kill(this);
    }
}
