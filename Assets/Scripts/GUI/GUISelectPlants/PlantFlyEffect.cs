using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bay một "bóng" thẻ cây giữa hai RectTransform, kể cả khác canvas.</summary>
public class PlantFlyEffect : MonoBehaviour
{
    [SerializeField] private float duration = 0.3f;

    private readonly Dictionary<PlantData, GameObject> flying = new();
    private Transform layer;
    private readonly Vector3[] corners = new Vector3[4];

    private Transform Layer
    {
        get
        {
            if (layer == null)
            {
                var go = new GameObject("PlantFlyCanvas", typeof(Canvas));
                var canvas = go.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 1000; // luôn nằm trên 2 canvas kia
                layer = go.transform;
            }
            return layer;
        }
    }

    public bool IsFlying(PlantData data) => flying.ContainsKey(data);

    public void Fly(PlantData key, PlantSlot visual, RectTransform from,
                    Func<RectTransform> to, Action onArrive)
    {
        Cancel(key);
        RectTransform ghost = visual.CreateGhost(Layer);
        flying[key] = ghost.gameObject;
        StartCoroutine(FlyRoutine(key, ghost, from, to, onArrive));
    }

    private IEnumerator FlyRoutine(PlantData key, RectTransform ghost, RectTransform from,
                                   Func<RectTransform> to, Action onArrive)
    {
        GetScreenRect(from, out Vector2 startPos, out float startWidth);
        float baseWidth = Mathf.Max(1f, ghost.rect.width);
        ghost.position = startPos;
        ghost.localScale = Vector3.one * (startWidth / baseWidth);

        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, duration))
        {
            yield return null;
            if (ghost == null) yield break; // đã bị huỷ

            RectTransform target = to();
            if (target == null) break;

            // Đọc vị trí đích mỗi frame vì ô đích có thể dồn lên khi đang bay
            GetScreenRect(target, out Vector2 endPos, out float endWidth);

            // Muốn tốc độ đều (không ease) thì đổi dòng dưới thành: float k = t;
            float k = Mathf.SmoothStep(0f, 1f, t);

            // Bay thẳng: chỉ nội suy tuyến tính vị trí, không cộng thêm độ cong
            ghost.position = Vector2.Lerp(startPos, endPos, k);
            ghost.localScale = Vector3.one * (Mathf.Lerp(startWidth, endWidth, k) / baseWidth);
        }

        if (ghost == null) yield break;
        flying.Remove(key);
        Destroy(ghost.gameObject);
        onArrive?.Invoke();
    }

    private void GetScreenRect(RectTransform rt, out Vector2 center, out float width)
    {
        Canvas canvas = rt.GetComponentInParent<Canvas>(true).rootCanvas;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        rt.GetWorldCorners(corners);
        Vector2 min = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 max = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        center = (min + max) * 0.5f;
        width = Mathf.Abs(max.x - min.x);
    }

    public void Cancel(PlantData key)
    {
        if (!flying.TryGetValue(key, out GameObject ghost)) return;
        flying.Remove(key);
        if (ghost != null) Destroy(ghost);
    }

    public void CancelAll()
    {
        foreach (GameObject ghost in flying.Values)
            if (ghost != null) Destroy(ghost);
        flying.Clear();
    }

    private void OnDestroy()
    {
        if (layer != null) Destroy(layer.gameObject);
    }
}