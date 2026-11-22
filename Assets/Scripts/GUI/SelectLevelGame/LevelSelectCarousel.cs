using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

/// <summary>
/// Carousel chọn level kiểu PvZ:
/// - Level ở giữa phóng to (centerScale), xa dần về 1.
/// - Khoảng cách (gap) giữa các level luôn cố định dù scale thay đổi (không bị lấn nhau).
/// - Kéo quá đầu/cuối được một chút rồi bật về lại (rubber band).
/// - Thả tay luôn snap về đúng 1 level ở giữa.
/// - Vuốt nhanh rồi thả (flick) -> trượt theo lực; giữ kéo rồi thả chậm -> snap level gần nhất.
/// </summary>
public class LevelSelectCarousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Header("Items")]
    [Tooltip("Để trống thì tự lấy toàn bộ con của Content theo thứ tự")]
    [SerializeField] private RectTransform content;
    [SerializeField] private List<RectTransform> items = new List<RectTransform>();
    [SerializeField] private int startIndex = 0;

    [Header("Layout")]
    [Tooltip("Khoảng trống (px) giữa mép các level - luôn cố định")]
    [SerializeField] private float gap = 40f;
    [SerializeField] private float centerScale = 1.5f;
    [SerializeField] private float sideScale = 1f;
    [Tooltip("Cách tâm bao nhiêu level thì scale về sideScale")]
    [SerializeField] private float scaleRange = 1f;

    [Header("Overscroll (kéo quá đầu/cuối)")]
    [Tooltip("Tối đa kéo lố bao nhiêu level (0.4 = 40% một level)")]
    [SerializeField] private float maxOverscroll = 0.4f;

    [Header("Flick (vuốt rồi thả)")]
    [Tooltip("Vận tốc tối thiểu (level/giây) để tính là vuốt")]
    [SerializeField] private float minFlickVelocity = 1.2f;
    [Tooltip("Càng lớn vuốt càng đi xa")]
    [SerializeField] private float flickProjectionTime = 0.22f;
    [SerializeField] private int maxLevelsPerFlick = 4;
    [Tooltip("Thời gian snap; càng nhỏ càng nhanh")]
    [SerializeField] private float snapSmoothTime = 0.22f;

    [Header("Play Button")]
    [Tooltip("Tên object nút Play nằm trong mỗi MapLevel (có CanvasGroup)")]
    [SerializeField] private string playButtonName = "ButtonPlay";

    [Header("Events")]
    public UnityEvent<int> onCenterChanged;

    private float pos;              // vị trí hiện tại theo đơn vị "index" (có thể lẻ)
    private float target;           // index đích khi snap
    private float velocity;         // dùng cho SmoothDamp
    private bool dragging;
    private float dragDeltaPx;      // tổng px kéo trong frame
    private float flickVelocity;    // level/giây (đã làm mượt)
    private int lastCenter = -1;
    private bool interactable = true;

    private float[] scales;
    private float[] xs;
    private CanvasGroup[] playGroups;

    public int CurrentIndex => Mathf.Clamp(Mathf.RoundToInt(pos), 0, items.Count - 1);

    private void Awake()
    {
        if (content == null) content = transform as RectTransform;

        if (items.Count == 0)
        {
            foreach (Transform child in content)
                if (child.gameObject.activeSelf) items.Add(child as RectTransform);
        }

        foreach (var it in items)
        {
            it.anchorMin = it.anchorMax = it.pivot = new Vector2(0.5f, 0.5f);
        }

        scales = new float[items.Count];
        xs = new float[items.Count];
        CachePlayButtons();

        pos = target = Mathf.Clamp(startIndex, 0, Mathf.Max(0, items.Count - 1));
        ApplyLayout();
    }

    // Tìm CanvasGroup của ButtonPlay trong từng MapLevel
    private void CachePlayButtons()
    {
        playGroups = new CanvasGroup[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            foreach (Transform tr in items[i].GetComponentsInChildren<Transform>(true))
            {
                if (tr.name != playButtonName) continue;

                CanvasGroup cg = tr.GetComponent<CanvasGroup>();
                if (cg == null) cg = tr.gameObject.AddComponent<CanvasGroup>();
                playGroups[i] = cg;
                break;
            }
        }
    }

    // Số px tương ứng 1 level (khoảng cách tâm level giữa -> level kề bên)
    private float PixelsPerIndex()
    {
        float w = items.Count > 0 ? items[0].rect.width : 100f;
        return gap + w * (centerScale + sideScale) * 0.5f;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!interactable) return;

        dragging = true;
        dragDeltaPx = 0f;
        flickVelocity = 0f;
        velocity = 0f;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging) return;

        float d = -e.delta.x / PixelsPerIndex(); // kéo sang phải -> index giảm
        int max = items.Count - 1;

        // Rubber band: càng lố càng khó kéo
        bool outLeft = pos < 0f && d < 0f;
        bool outRight = pos > max && d > 0f;
        if (outLeft || outRight)
        {
            float over = pos < 0f ? -pos : pos - max;
            float factor = Mathf.Clamp01(1f - over / maxOverscroll);
            d *= factor * 0.6f;
        }

        pos = Mathf.Clamp(pos + d, -maxOverscroll, max + maxOverscroll);
        dragDeltaPx += e.delta.x;
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;

        dragging = false;
        int max = items.Count - 1;

        float v = flickVelocity;
        float projected = pos;

        if (Mathf.Abs(v) >= minFlickVelocity)
        {
            float jump = Mathf.Clamp(v * flickProjectionTime, -maxLevelsPerFlick, maxLevelsPerFlick);
            projected = pos + jump;
        }

        target = Mathf.Clamp(Mathf.Round(projected), 0, max);

        // Giữ vận tốc ban đầu nếu cùng hướng với đích để cảm giác trượt mượt
        float dir = target - pos;
        velocity = (Mathf.Abs(v) >= minFlickVelocity && Mathf.Sign(dir) == Mathf.Sign(v)) ? v : 0f;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt <= 0f) return;

        if (dragging)
        {
            // Đo vận tốc kéo; nếu giữ yên (không có drag event) vận tốc tự về 0
            float inst = (-dragDeltaPx / PixelsPerIndex()) / dt;
            flickVelocity = Mathf.Lerp(flickVelocity, inst, 0.35f);
            dragDeltaPx = 0f;
        }
        else
        {
            pos = Mathf.SmoothDamp(pos, target, ref velocity, snapSmoothTime, Mathf.Infinity, dt);
            if (Mathf.Abs(pos - target) < 0.0005f && Mathf.Abs(velocity) < 0.001f)
            {
                pos = target;
                velocity = 0f;
            }
        }

        ApplyLayout();

        int c = CurrentIndex;
        if (c != lastCenter)
        {
            lastCenter = c;
            onCenterChanged?.Invoke(c);
        }
    }

    private void ApplyLayout()
    {
        int n = items.Count;
        if (n == 0) return;

        // 1) Scale từng item theo khoảng cách tới tâm
        for (int i = 0; i < n; i++)
        {
            float t = Mathf.Clamp01(1f - Mathf.Abs(i - pos) / scaleRange);
            t = t * t * (3f - 2f * t); // smoothstep
            scales[i] = Mathf.Lerp(sideScale, centerScale, t);
            items[i].localScale = new Vector3(scales[i], scales[i], 1f);

            // ButtonPlay: alpha dùng đúng cùng tiến trình t với scale
            // -> phóng to bao lâu thì hiện bấy lâu, thu nhỏ bao lâu thì mờ bấy lâu,
            //    và nếu bị ngắt giữa chừng thì alpha vẫn khớp với scale hiện tại.
            CanvasGroup cg = playGroups[i];
            if (cg != null)
            {
                cg.alpha = t;
                bool canClick = interactable && i == CurrentIndex && t > 0.5f;
                cg.interactable = canClick;
                cg.blocksRaycasts = canClick;
            }
        }

        // 2) Xếp vị trí: khoảng cách mép-mép luôn = gap -> không bị lấn dù phóng to
        xs[0] = 0f;
        for (int i = 1; i < n; i++)
        {
            float wPrev = items[i - 1].rect.width * scales[i - 1];
            float wCur = items[i].rect.width * scales[i];
            xs[i] = xs[i - 1] + (wPrev + wCur) * 0.5f + gap;
        }

        // 3) Điểm nằm giữa màn hình = nội suy theo pos (cho phép lố đầu/cuối)
        float cx;
        if (n == 1)
        {
            cx = 0f;
        }
        else
        {
            int i0 = Mathf.Clamp(Mathf.FloorToInt(pos), 0, n - 2);
            float t = pos - i0; // có thể <0 hoặc >1 khi overscroll
            cx = xs[i0] + (xs[i0 + 1] - xs[i0]) * t;
        }

        for (int i = 0; i < n; i++)
        {
            Vector2 p = items[i].anchoredPosition;
            p.x = xs[i] - cx;
            items[i].anchoredPosition = p;
        }
    }

    /// <summary>Nhảy/trượt tới level index (0 = Level 1). Dùng cho nút tới/lui hoặc click vào level.</summary>
    public void SnapToIndex(int index, bool instant = false)
    {
        target = Mathf.Clamp(index, 0, items.Count - 1);
        velocity = 0f;
        if (instant)
        {
            pos = target;
            ApplyLayout();
        }
    }

    /// <summary>Bật/tắt khả năng kéo (tắt khi đang chuyển cảnh Day/Night/Pool...).</summary>
    public void SetInteractable(bool value)
    {
        interactable = value;
        if (!value && dragging)
        {
            dragging = false;
            flickVelocity = 0f;
            velocity = 0f;
            target = Mathf.Clamp(Mathf.Round(pos), 0, items.Count - 1);
        }
    }

    /// <summary>Đưa danh sách về level đầu tiên (Level 1 nằm giữa) ngay lập tức.</summary>
    public void ResetToFirst()
    {
        dragging = false;
        dragDeltaPx = 0f;
        flickVelocity = 0f;
        SnapToIndex(0, true);
    }
}