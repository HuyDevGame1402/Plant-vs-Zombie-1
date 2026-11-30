using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Hiệu ứng trải thảm cỏ trong Level PvZ 1:
/// - Sod1Row: 1 đường, chạy dần bằng SpriteMask.
/// - Sod3Row: SOD1ROW hiện sẵn đầy đủ, SOD3ROW chạy đè lên từ mép trái (cắt theo số nguyên pixel).
///            Khi được Mover điều khiển thì dùng cùng đường cong p^1.8 với cuộn đất.
///            Có thêm chế độ "Show Sod3 Row Now": hiện ngay ảnh 3 lane, không animation, ẩn lane giữa.
/// - Có thể được điều khiển từ bên ngoài (LevelSodRollMover) qua ForceProgress.
/// </summary>
public class LevelSodRollAnimation : MonoBehaviour
{
    public enum GrassType
    {
        Sod3Row, // 1 đường hiện sẵn + 3 đường chạy đè lên khi được gọi
        Sod1Row  // 1 đường chạy dần
    }

    // Cùng hệ số easing với LevelSodRollMover.AnimateRoll (p^1.8)
    const float RollEaseExponent = 1.8f;

    [Header("Cấu hình Thảm Cỏ")]
    public GrassType grassType = GrassType.Sod3Row;

    [Header("Tùy chỉnh Kích thước & Co giãn (Scale)")]
    public float customWidthScale = 1.5f;
    public float customHeightScale = 1.2f;

    [Header("Dữ liệu")]
    public Texture2D atlasTexture;          // DelayLoad_BackgroundUnsodded_SodRows_960_00.png
    public TextAsset atlasJson;             // DelayLoad_BackgroundUnsodded_SodRows_960.json

    [Header("Layout (đơn vị: pixel của ảnh 960, trục y hướng xuống)")]
    public float pixelsPerUnit = 100f;
    public Vector2 grassOffset = new Vector2(0f, 0f);

    [Tooltip("Độ dịch chuyển theo chiều dọc của Mask (pixel). Chỉ dùng cho Sod1Row.")]
    public float maskOffsetY = 0f;

    public int sortingOrderBase = 0;

    [Header("Tiến độ & Thời gian (Sod1Row)")]
    [Range(0f, 1f)] public float progress;
    public float smoothSpeed = 1.5f;
    public bool autoPlayDemo = true;
    public float demoDuration = 7f;

    [Header("Sod3Row (chỉ dùng khi Grass Type = Sod3Row)")]
    [Tooltip("TICK vào (khi đang Play) để chạy cỏ 3 đường đè lên. Tự bỏ tick sau khi chạy. Không có tác dụng khi Mover đang điều khiển.")]
    public bool playSod3Row = false;
    [Tooltip("TICK: hiện NGAY ảnh 3 lane (không chạy 0→1, không hiện lane giữa). BỎ TICK: ẩn 3 lane, quay về lane giữa.")]
    public bool showSod3RowNow = false;
    [Tooltip("Vị trí SOD3ROW so với SOD1ROW, pixel atlas (trục Y hướng lên). Game gốc đo được (-4, +124).")]
    public Vector2 sod3RowOffset = new Vector2(-4f, 124f);
    [Tooltip("Thời gian chạy khi chạy độc lập (giây). Bị bỏ qua khi Mover điều khiển.")]
    [Min(0.01f)] public float sod3RowDuration = 2f;
    [Tooltip("Chỉ áp dụng khi chạy độc lập: bật = p^1.8, tắt = tuyến tính. Khi Mover điều khiển thì luôn là p^1.8.")]
    public bool sod3RowUseEase = false;

    [Header("Điều khiển từ bên ngoài")]
    [Tooltip("Bật: script này không tự chạy, chỉ đi theo progress do LevelSodRollMover truyền vào.")]
    public bool externalControl = false;

    public float DisplayedProgress { get; private set; }
    public bool IsFinished => DisplayedProgress >= 0.9999f;

    /// <summary>Chiều rộng thảm cỏ sau khi scale, đơn vị Unity.
    /// (Sod3Row: tính theo bề rộng ảnh 3 lane.)</summary>
    public float WorldWidth => grassW * customWidthScale / pixelsPerUnit;

    readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
    Transform maskTf;
    float grassW, grassH;
    float demoTime;
    SpriteRenderer grassSr;   // Sod1Row: ảnh 1 đường (có mask). Sod3Row: ảnh lane giữa.

    // --- Sod3Row ---
    SpriteRenderer row3Sr;
    Rect row3Rect;
    int row3FullW;
    int row3LastWidth = -1;
    bool sod3Playing;
    float sod3Time;
    bool lastShowSod3RowNow = false;
    readonly Dictionary<int, Sprite> row3Cache = new Dictionary<int, Sprite>();

    private Coroutine blinkCoroutine;

    private readonly Color normalColor = Color.white;
    private readonly Color darkColor = new Color(105f / 255f, 105f / 255f, 105f / 255f, 1f);

    void Awake()
    {
        BuildSprites();
        BuildStatic();
        Apply(0f);

        // Tick "Show Sod 3 Row Now" có thể đã bật sẵn từ Inspector -> áp dụng ngay
        if (grassType == GrassType.Sod3Row && showSod3RowNow)
            SetSod3RowVisible(true);
    }

    // ---------- 1. Cắt sprite từ atlas ----------
    public void BuildSprites()
    {
        var root = JObject.Parse(atlasJson.text);
        foreach (var r in (JArray)root["resources"])
        {
            var rect = r["atlasRect"];
            if (rect == null) continue;
            string id = (string)r["attributes"]["id"];
            id = id.Split('|')[0].ToUpperInvariant();
            float x = (float)rect["x"], y = (float)rect["y"];
            float w = (float)rect["width"], h = (float)rect["height"];
            var uRect = new Rect(x, atlasTexture.height - y - h, w, h);
            sprites[id] = Sprite.Create(atlasTexture, uRect, new Vector2(0f, 1f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
    }

    SpriteRenderer MakeSR(string name, Sprite s, Vector2 pos960, int order, Vector2 pivot = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(pos960.x, -pos960.y, 0f) / pixelsPerUnit;
        var sr = go.AddComponent<SpriteRenderer>();

        if (pivot != default && s != null)
        {
            Rect r = s.rect;
            sr.sprite = Sprite.Create(s.texture, r, pivot, pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
        else
        {
            sr.sprite = s;
        }

        sr.sortingOrder = sortingOrderBase + order;
        return sr;
    }

    // ---------- 2. Tạo Thảm Cỏ ----------
    public void BuildStatic()
    {
        if (grassType == GrassType.Sod3Row)
        {
            BuildSod3Row();
            return;
        }

        BuildSod1Row();
    }

    void BuildSod1Row()
    {
        const string grassKey = "IMAGE_SOD1ROW";

        if (!sprites.ContainsKey(grassKey))
        {
            Debug.LogError($"Không tìm thấy key {grassKey} trong Atlas JSON!");
            return;
        }

        grassSr = MakeSR("Grass", sprites[grassKey], grassOffset, 1);
        grassSr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;

        grassW = grassSr.sprite.rect.width;
        grassH = grassSr.sprite.rect.height;

        grassSr.transform.localScale = new Vector3(customWidthScale, customHeightScale, 1f);

        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        var white = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0f, 0.5f), 1f);

        var m = new GameObject("GrassMask");
        m.transform.SetParent(transform, false);

        float basePosY = -(grassOffset.y + grassH * 0.5f + maskOffsetY);
        m.transform.localPosition = new Vector3(grassOffset.x, basePosY / pixelsPerUnit, 0f);

        var mask = m.AddComponent<SpriteMask>();
        mask.sprite = white;
        maskTf = m.transform;
    }

    void BuildSod3Row()
    {
        const string row1Key = "IMAGE_SOD1ROW";
        const string row3Key = "IMAGE_SOD3ROW";

        if (!sprites.ContainsKey(row1Key) || !sprites.ContainsKey(row3Key))
        {
            Debug.LogError($"Không tìm thấy key {row1Key} hoặc {row3Key} trong Atlas JSON!");
            return;
        }

        Sprite row1Sprite = sprites[row1Key];
        row3Rect = sprites[row3Key].rect;
        row3FullW = Mathf.RoundToInt(row3Rect.width);

        // Container: scale chung cho cả 2 ảnh
        var container = new GameObject("Sod3RowContainer");
        container.transform.SetParent(transform, false);
        container.transform.localPosition = new Vector3(grassOffset.x, -grassOffset.y, 0f) / pixelsPerUnit;
        container.transform.localScale = new Vector3(customWidthScale, customHeightScale, 1f);

        // Lane giữa: hiện đủ
        var row1Go = new GameObject("Sod1Row");
        row1Go.transform.SetParent(container.transform, false);
        grassSr = row1Go.AddComponent<SpriteRenderer>();
        grassSr.sprite = row1Sprite;
        grassSr.sortingOrder = sortingOrderBase + 1;

        // 3 lane: lệch theo offset game gốc, bắt đầu chưa hiện
        var row3Go = new GameObject("Sod3Row");
        row3Go.transform.SetParent(container.transform, false);
        row3Go.transform.localPosition = new Vector3(sod3RowOffset.x, sod3RowOffset.y, 0f) / pixelsPerUnit;
        row3Sr = row3Go.AddComponent<SpriteRenderer>();
        row3Sr.sortingOrder = sortingOrderBase + 2;
        row3Sr.enabled = false;

        grassW = row3FullW;
        grassH = row3Rect.height;
        row3LastWidth = -1;
    }

    Sprite GetRow3Sprite(int widthPx)
    {
        if (!row3Cache.TryGetValue(widthPx, out Sprite s))
        {
            s = Sprite.Create(
                atlasTexture,
                new Rect(row3Rect.x, row3Rect.y, widthPx, row3Rect.height),
                new Vector2(0f, 1f),     // pivot trái-trên: đổi width không làm xê dịch
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect);
            row3Cache[widthPx] = s;
        }
        return s;
    }

    // ---------- 3. Chạy cập nhật animation ----------
    void Update()
    {
        if (grassType == GrassType.Sod3Row)
        {
            UpdateSod3Row();
            return;
        }

        if (externalControl) return;

        if (autoPlayDemo)
        {
            demoTime += Time.deltaTime;
            progress = Mathf.Clamp01(demoTime / demoDuration);
        }
        DisplayedProgress = Mathf.MoveTowards(DisplayedProgress, progress, smoothSpeed * Time.deltaTime);
        Apply(DisplayedProgress);
    }

    void UpdateSod3Row()
    {
        // Ô tick "hiện ngay": đổi trạng thái thì áp dụng
        if (showSod3RowNow != lastShowSod3RowNow)
            SetSod3RowVisible(showSod3RowNow);

        // Ô tick "chạy 0 -> 1"
        if (playSod3Row)
        {
            playSod3Row = false;
            PlaySod3Row();
        }

        // Mover điều khiển: Mover gọi ForceProgress mỗi frame, không tự chạy ở đây
        if (externalControl || !sod3Playing) return;

        sod3Time += Time.deltaTime;
        progress = Mathf.Clamp01(sod3Time / sod3RowDuration);
        DisplayedProgress = progress;
        Apply(progress);

        if (progress >= 1f) sod3Playing = false;
    }

    public void Apply(float rawProgress)
    {
        if (grassType == GrassType.Sod3Row)
        {
            ApplySod3Row(rawProgress);
            return;
        }

        float p = Mathf.Pow(rawProgress, RollEaseExponent);

        if (maskTf != null)
        {
            float basePosY = -(grassOffset.y + grassH * 0.5f + maskOffsetY);
            maskTf.localPosition = new Vector3(grassOffset.x, basePosY / pixelsPerUnit, 0f);

            float currentWidth = Mathf.Lerp(0f, grassW * customWidthScale, p);
            maskTf.localScale = new Vector3(currentWidth / pixelsPerUnit, (grassH * customHeightScale) / pixelsPerUnit, 1f);
        }
    }

    void ApplySod3Row(float rawProgress)
    {
        if (row3Sr == null) return;

        // Đang ép hiện full 3 lane thì không cho animation / Mover ghi đè
        if (showSod3RowNow) return;

        // Có Mover điều khiển -> luôn dùng p^1.8 để khớp với vị trí cuộn đất.
        bool ease = externalControl || sod3RowUseEase;
        float p = ease ? Mathf.Pow(Mathf.Clamp01(rawProgress), RollEaseExponent) : Mathf.Clamp01(rawProgress);

        // Width là số nguyên pixel, 0 -> bề rộng ảnh 3 lane
        int widthPx = (p >= 1f) ? row3FullW : Mathf.Clamp(Mathf.FloorToInt(p * row3FullW), 0, row3FullW);

        if (widthPx == row3LastWidth) return;
        row3LastWidth = widthPx;

        if (widthPx > 0)
        {
            row3Sr.sprite = GetRow3Sprite(widthPx);
            row3Sr.enabled = true;
        }
        else
        {
            row3Sr.sprite = null;
            row3Sr.enabled = false;
        }
    }

    public void SetProgress(float p) => progress = Mathf.Clamp01(p);

    /// <summary>
    /// Đặt progress và cập nhật ngay (không làm mượt, không trễ frame).
    /// LevelSodRollMover gọi mỗi frame để cỏ khớp với cuộn đất.
    /// </summary>
    public void ForceProgress(float p)
    {
        progress = Mathf.Clamp01(p);
        DisplayedProgress = progress;
        Apply(DisplayedProgress);
    }

    // ---------- Sod3Row API ----------

    /// <summary>Chạy cỏ 3 đường đè lên lane giữa (0 -> 1).</summary>
    public void PlaySod3Row()
    {
        if (grassType != GrassType.Sod3Row) return;

        // Nếu đang ép hiện full thì tắt đi để animation chạy được
        if (showSod3RowNow) SetSod3RowVisible(false);

        sod3Time = 0f;
        sod3Playing = true;
    }

    /// <summary>
    /// true: hiện ngay ảnh 3 lane đầy đủ (không animation), ẩn lane giữa.
    /// false: ẩn 3 lane, hiện lại lane giữa như lúc bắt đầu.
    /// </summary>
    public void SetSod3RowVisible(bool visible)
    {
        if (grassType != GrassType.Sod3Row || row3Sr == null) return;

        sod3Playing = false;
        sod3Time = 0f;
        showSod3RowNow = visible;
        lastShowSod3RowNow = visible;

        if (visible)
        {
            row3Sr.sprite = GetRow3Sprite(row3FullW);
            row3Sr.enabled = true;
            row3LastWidth = row3FullW;
            if (grassSr != null) grassSr.enabled = false;   // chỉ show 3 lane
            progress = 1f;
            DisplayedProgress = 1f;
        }
        else
        {
            row3Sr.sprite = null;
            row3Sr.enabled = false;
            row3LastWidth = -1;
            if (grassSr != null) grassSr.enabled = true;    // quay về lane giữa
            progress = 0f;
            DisplayedProgress = 0f;
        }
    }

    /// <summary>Ẩn 3 lane, quay về chỉ còn lane giữa.</summary>
    public void ResetSod3Row()
    {
        SetSod3RowVisible(false);
    }

    // ---------- Blink ----------

    void SetGrassColor(Color c)
    {
        if (grassSr != null) grassSr.color = c;
        if (row3Sr != null) row3Sr.color = c;
    }

    public void StartBlinkDark()
    {
        if (grassSr == null) return;

        if (blinkCoroutine != null)
            StopCoroutine(blinkCoroutine);

        blinkCoroutine = StartCoroutine(BlinkDarkCoroutine());
    }

    private System.Collections.IEnumerator BlinkDarkCoroutine()
    {
        while (true)
        {
            float timer = 0f;
            while (timer < 0.75f)
            {
                timer += Time.deltaTime;
                SetGrassColor(Color.Lerp(normalColor, darkColor, Mathf.Clamp01(timer / 0.75f)));
                yield return null;
            }

            timer = 0f;
            while (timer < 0.75f)
            {
                timer += Time.deltaTime;
                SetGrassColor(Color.Lerp(darkColor, normalColor, Mathf.Clamp01(timer / 0.75f)));
                yield return null;
            }
        }
    }

    public void ResetGrassColor()
    {
        if (blinkCoroutine != null)
        {
            StopCoroutine(blinkCoroutine);
            blinkCoroutine = null;
        }

        SetGrassColor(Color.white);
    }
}