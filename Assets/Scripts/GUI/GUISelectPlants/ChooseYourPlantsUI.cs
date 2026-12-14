using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ChooseYourPlantsUI : MonoBehaviour
{
    [Header("Chỉ cần gán 3 ô này")]
    public Texture2D pngAtlas;          // LOADINGIMAGES_TRANSLATION_960_ENUS_00.PNG
    public TextAsset cutJson;           // LoadingImages_Translation_960_ENUS.json (hoặc .txt)
    public GameObject plantSlotPrefab;  // Prefab UI (có RectTransform)

    [Header("Chỉnh GUI (kéo được cả khi đang Play)")]
    [Range(0.3f, 4f)] public float guiScale = 1f;            // độ lớn toàn bộ bảng
    [Range(200f, 900f)] public float panelHeight = 496f;     // chiều cao bảng (thấy nhiều/ít hàng)
    public Vector2 panelPosition = Vector2.zero;             // lệch so với tâm màn hình

    RectTransform panelRect;

    const int SlotCount = 52;           // 13 hàng x 4
    const int Columns = 4;
    const string HeaderId = "IMAGE_SEEDCHOOSER_BACKGROUND_TOP";

    const float PanelWidth = 494f;      // bằng bề rộng sprite tiêu đề
    const float HeaderHeight = 58f;
    static readonly Vector2 CellSize = new Vector2(105, 59);
    const float Spacing = 8f;

    /// Danh sách 50+ slot đã tạo, dùng để gắn dữ liệu cây sau này
    public readonly List<GameObject> Slots = new List<GameObject>();

    /// true khi đã tạo xong toàn bộ slot
    public bool IsReady { get; private set; }
    public event Action SlotsReady;

    readonly List<UnityEngine.Object> generated = new List<UnityEngine.Object>();

    [Serializable] class AtlasData { public Res[] resources; }
    [Serializable] class Res { public Attr attributes; public Cut atlasRect; }
    [Serializable] class Attr { public string id; public string aw; public string ah; }
    [Serializable] class Cut { public int x, y, width, height; }

    void Start()
    {
        if (pngAtlas == null || cutJson == null || plantSlotPrefab == null)
        {
            Debug.LogError("ChooseYourPlantsUI: hãy gán đủ PNG Atlas, Cut Json và Plant Slot Prefab.", this);
            return;
        }

        Sprite header = LoadSprite(HeaderId);
        if (header == null) return;

        EnsureEventSystem();
        BuildUI(header);

        IsReady = true;
        SlotsReady?.Invoke();
    }

    // ---------- ĐỌC JSON + CẮT ATLAS ----------
    Sprite LoadSprite(string id)
    {
        AtlasData data = JsonUtility.FromJson<AtlasData>(cutJson.text.TrimStart('\uFEFF'));
        if (data == null || data.resources == null)
        {
            Debug.LogError("ChooseYourPlantsUI: JSON không có mảng 'resources'.", this);
            return null;
        }

        // Kích thước gốc của atlas, phòng khi Unity thu nhỏ texture lúc import
        float sx = 1f, sy = 1f;
        foreach (Res r in data.resources)
        {
            if (r.attributes.id.StartsWith("ATLASIMAGE_"))
            {
                sx = pngAtlas.width / float.Parse(r.attributes.aw);
                sy = pngAtlas.height / float.Parse(r.attributes.ah);
                break;
            }
        }

        foreach (Res r in data.resources)
        {
            if (r.attributes.id.Split('|')[0] != id) continue;

            Cut c = r.atlasRect;
            // JSON tính gốc (0,0) ở góc TRÊN trái, Unity tính ở góc DƯỚI trái
            Rect rect = new Rect(c.x * sx, pngAtlas.height - (c.y + c.height) * sy,
                                 c.width * sx, c.height * sy);
            Sprite s = Sprite.Create(pngAtlas, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            generated.Add(s);
            return s;
        }

        Debug.LogError("ChooseYourPlantsUI: không tìm thấy sprite " + id, this);
        return null;
    }

    // ---------- DỰNG UI ----------
    void BuildUI(Sprite header)
    {
        // Canvas
        var canvasGO = new GameObject("ChooseYourPlantsCanvas",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(960, 600);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // Khung cha (trong suốt), chứa toàn bộ bảng
        RectTransform panel = NewImage("Panel", canvasGO.transform, null, Color.clear);
        panelRect = panel;
        ApplyLayout();

        // Thân khung: bắt đầu ngay dưới tiêu đề, màu viền lấy đúng theo từng pixel của tiêu đề
        RectTransform body = NewImage("Body", panel, BodySprite(), Color.white);
        Stretch(body, 0, 0, 0, HeaderHeight);

        // Tiêu đề CHOOSE YOUR PLANTS cắt từ atlas
        RectTransform top = NewImage("Header", panel, header, Color.white);
        top.anchorMin = top.anchorMax = top.pivot = new Vector2(0.5f, 1f);
        top.sizeDelta = new Vector2(PanelWidth, HeaderHeight);

        // Vùng cuộn (trong suốt nhưng nhận raycast để kéo được)
        RectTransform viewport = NewImage("Viewport", panel, null, Color.clear);
        Stretch(viewport, 17, 16, 33, 60);
        viewport.gameObject.AddComponent<RectMask2D>();

        // Content chứa lưới slot
        var content = new GameObject("Content", typeof(RectTransform),
            typeof(GridLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;

        var grid = content.GetComponent<GridLayoutGroup>();
        grid.cellSize = CellSize;
        grid.spacing = new Vector2(Spacing, Spacing);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Columns;
        grid.padding = new RectOffset(0, 0, 2, 2);
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        CreateSlots(content);

        // Thanh kéo bên phải
        Sprite bar = RoundedSprite(6, 0, Color.white, Color.white);
        RectTransform track = NewImage("Scrollbar", panel, bar, Col(50, 12, 0));
        track.anchorMin = new Vector2(1, 0);
        track.anchorMax = new Vector2(1, 1);
        track.pivot = new Vector2(1, 0.5f);
        track.offsetMin = new Vector2(-29, 18);
        track.offsetMax = new Vector2(-16, -60);

        var slidingArea = new GameObject("SlidingArea", typeof(RectTransform)).GetComponent<RectTransform>();
        slidingArea.SetParent(track, false);
        Stretch(slidingArea, 0, 0, 0, 0);

        RectTransform handle = NewImage("Handle", slidingArea, bar, Col(185, 145, 135));
        handle.sizeDelta = Vector2.zero;

        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = handle.GetComponent<Image>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;

        var scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        scroll.verticalScrollbar = scrollbar;

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        scroll.verticalNormalizedPosition = 1f; // bắt đầu từ trên cùng
    }

    void CreateSlots(RectTransform content)
    {
        // Khung ô trống: viền kem, ruột nâu đen
        Sprite frame = RoundedSprite(9, 4, Col(35, 8, 0), Col(190, 175, 130));

        for (int i = 0; i < SlotCount; i++)
        {
            RectTransform cell = NewImage("Slot_" + (i + 1).ToString("00"), content, frame, Color.white);
            GameObject item = Instantiate(plantSlotPrefab, cell, false);
            Slots.Add(item);

            var rt = item.transform as RectTransform;
            if (rt == null)
            {
                Debug.LogError("Prefab slot phải là UI (có RectTransform).", this);
                return;
            }

            if (rt.anchorMin == rt.anchorMax && rt.sizeDelta.x > 0 && rt.sizeDelta.y > 0)
            {
                // Prefab kích thước cố định: co giãn đều cho vừa ô
                float k = Mathf.Min(CellSize.x / rt.sizeDelta.x, CellSize.y / rt.sizeDelta.y);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = new Vector3(k, k, 1f);
            }
            else
            {
                Stretch(rt, 0, 0, 0, 0);
            }
        }
    }

    void Update() => ApplyLayout();

    void ApplyLayout()
    {
        if (panelRect == null) return;
        panelRect.sizeDelta = new Vector2(PanelWidth, panelHeight);
        panelRect.localScale = new Vector3(guiScale, guiScale, 1f);
        panelRect.anchoredPosition = panelPosition;
    }

    // Thân khung 9-slice: viền trái, phải, dưới; cạnh trên để phẳng cho khớp tiêu đề
    Sprite BodySprite()
    {
        // Mỗi phần tử = 2 pixel, đo từ mép ngoài vào trong trên sprite tiêu đề
        Color[] left = {
            Col(85, 34, 0), Col(170, 85, 34), Col(153, 68, 17), Col(136, 68, 17), Col(136, 51, 17),
            Col(119, 51, 17), Col(68, 17, 0), Col(51, 17, 0), Col(51, 17, 0), Col(68, 17, 0) };
        Color[] right = {
            Col(102, 34, 17), Col(119, 51, 17), Col(136, 51, 17), Col(153, 68, 17), Col(170, 68, 17),
            Col(136, 51, 17), Col(51, 17, 0), Col(51, 17, 0), Col(51, 17, 0), Col(68, 17, 0) };

        const int edge = 24, radius = 20, w = edge * 2 + 2, h = edge + 2;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                bool isLeft = px < w * 0.5f;
                float side = isLeft ? px : w - px;   // khoảng cách tới mép trái/phải
                float depth = Mathf.Min(side, py);
                if (side < radius && py < radius)    // góc dưới bo tròn
                    depth = radius - Vector2.Distance(new Vector2(side, py), new Vector2(radius, radius));

                Color[] profile = (isLeft && side <= py) ? left : right;
                Color c = profile[Mathf.Clamp((int)depth / 2, 0, profile.Length - 1)];
                c.a = Mathf.Clamp01(depth + 0.5f);
                tex.SetPixel(x, y, c);
            }
        tex.Apply();

        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(edge, edge, edge, 0));
        generated.Add(tex);
        generated.Add(s);
        return s;
    }

    // ---------- HÀM PHỤ ----------
    static Color Col(byte r, byte g, byte b) => new Color32(r, g, b, 255);

    static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        if (sprite != null && sprite.border != Vector4.zero) img.type = Image.Type.Sliced;
        return (RectTransform)go.transform;
    }

    static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    // Tạo sprite bo góc 9-slice bằng code (atlas không có sẵn khung này)
    Sprite RoundedSprite(int radius, int border, Color fill, Color edge)
    {
        int size = radius * 2 + 2;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float dx = px - Mathf.Clamp(px, radius, size - radius);
                float dy = py - Mathf.Clamp(py, radius, size - radius);
                float depth = radius - Mathf.Sqrt(dx * dx + dy * dy); // khoảng cách tới mép
                if (dx == 0 && dy == 0) depth = Mathf.Min(px, py, size - px, size - py);

                Color c = depth < border ? edge : fill;
                c.a = Mathf.Clamp01(depth + 0.5f);
                tex.SetPixel(x, y, c);
            }
        tex.Apply();

        var s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, Vector4.one * radius);
        generated.Add(tex);
        generated.Add(s);
        return s;
    }

    static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif
    }

    void OnDestroy()
    {
        foreach (var o in generated)
            if (o != null) Destroy(o);
    }
}