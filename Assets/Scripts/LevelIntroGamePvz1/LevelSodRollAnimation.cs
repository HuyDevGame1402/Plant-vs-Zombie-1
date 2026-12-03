using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using System.Collections;

public class LevelSodRollAnimation : MonoBehaviour
{
    public enum GrassType
    {
        Sod3Row,
        Sod1Row,
        Sod5Row
    }

    const float RollEaseExponent = 1.8f;

    [Header("Cấu hình Thảm Cỏ")]
    public GrassType grassType = GrassType.Sod3Row;

    [Header("Tùy chỉnh Kích thước & Co giãn")]
    public float customWidthScale = 1.5f;
    public float customHeightScale = 1.2f;

    [Header("Dữ liệu Atlas (Sod1Row / Sod3Row)")]
    public Texture2D atlasTexture;
    public TextAsset atlasJson;

    [Header("Layout (Sod1Row / Sod3Row)")]
    public float pixelsPerUnit = 100f;
    public Vector2 grassOffset = Vector2.zero;
    public float maskOffsetY = 0f;
    public int sortingOrderBase = 0;

    [Header("Sod5Row - Background Map")]
    [Tooltip("GameObject chứa SpriteRenderer của Background 5 lane (có sẵn cỏ).")]
    public GameObject fiveLaneMapObject;

    [Tooltip("X tính từ mép trái Sprite (pixel).")]
    public float fiveLaneGrassX = 350f;

    [Tooltip("Y tính từ mép trên Sprite (pixel).")]
    public float fiveLaneGrassY = 60f;

    [Tooltip("Chiều rộng vùng cỏ tính theo pixel.")]
    public float fiveLaneGrassWidth = 810f;

    [Tooltip("Chiều cao vùng cỏ tính theo pixel.")]
    public float fiveLaneGrassHeight = 560f;

    [Tooltip("Kéo file SodReveal.shader vào đây (để chắc chắn được build).")]
    public Shader fiveLaneRevealShader;

    [Tooltip("Tắt = chạy tuyến tính như game gốc PvZ. Bật = dùng easing pow(p, 1.8).")]
    public bool fiveLaneUseEase = false;

    [Tooltip("Bật = mép cỏ nhảy theo pixel nguyên của ảnh gốc (giống game gốc). Tắt = mép mượt sub-pixel.")]
    public bool fiveLaneSnapToPixel = true;

    [Header("Sod5Row - Sorting")]
    [Tooltip("(Tuỳ chọn) Kéo SpriteRenderer 3 lane của bạn vào đây để cỏ 5 lane luôn nằm ngay TRÊN nó. Để trống = dùng Sorting của Background.")]
    public SpriteRenderer fiveLaneSod3Renderer;

    [Tooltip("Cộng thêm vào Sorting Order của cỏ 5 lane.")]
    public int fiveLaneRevealOrderAdd = 0;

    [Header("Tiến độ & Thời gian")]
    [Range(0f, 1f)]
    public float progress;

    public float smoothSpeed = 1.5f;
    public bool autoPlayDemo = true;
    public float demoDuration = 7f;

    [Header("Sod3Row")]
    public bool playSod3Row = false;
    public bool showSod3RowNow = false;

    public Vector2 sod3RowOffset = new Vector2(-4f, 124f);

    [Min(0.01f)]
    public float sod3RowDuration = 2f;

    public bool sod3RowUseEase = false;

    [Header("Điều khiển từ bên ngoài")]
    public bool externalControl = false;

    public float DisplayedProgress { get; private set; }

    public bool IsFinished => DisplayedProgress >= 0.9999f;

    /// <summary>
    /// Toạ độ X (world) của mép cỏ đang lộ ra ở Sod5Row. Dùng để đặt con lăn đất.
    /// </summary>
    public float EdgeWorldX
    {
        get
        {
            if (row5Sr == null)
                return transform.position.x;

            return row5Sr.transform
                .TransformPoint(new Vector3(row5ClipLocal, 0f, 0f)).x;
        }
    }

    public float WorldWidth
    {
        get
        {
            if (grassType == GrassType.Sod5Row &&
                grassSr != null && grassSr.sprite != null)
            {
                return fiveLaneGrassWidth *
                       grassSr.transform.lossyScale.x /
                       grassSr.sprite.pixelsPerUnit;
            }

            return grassW * customWidthScale / pixelsPerUnit;
        }
    }

    // =========================================================
    // COMMON VARIABLES
    // =========================================================

    readonly Dictionary<string, Sprite> sprites =
        new Dictionary<string, Sprite>();

    // Rect của từng ảnh trong atlas (toạ độ Unity, gốc dưới-trái).
    readonly Dictionary<string, Rect> atlasRects =
        new Dictionary<string, Rect>();

    Transform maskTf;

    float grassW;
    float grassH;
    float demoTime;

    SpriteRenderer grassSr;

    // =========================================================
    // SOD 3 ROW VARIABLES
    // =========================================================

    SpriteRenderer row3Sr;

    Rect row3Rect;

    int row3FullW;
    int row3LastWidth = -1;

    bool sod3Playing;
    float sod3Time;

    bool lastShowSod3RowNow;

    readonly Dictionary<int, Sprite> row3Cache =
        new Dictionary<int, Sprite>();

    // =========================================================
    // SOD 5 ROW VARIABLES
    // =========================================================

    SpriteRenderer row5Sr;
    Material row5Mat;

    int row5X, row5Y, row5W, row5H;

    // Mép trái / phải vùng cỏ và mép đang lộ ra, theo local space của Background sprite.
    float row5LeftLocal;
    float row5RightLocal;
    float row5ClipLocal;

    static readonly int ClipXId = Shader.PropertyToID("_ClipX");

    float fiveLanePPU;

    bool sod5Playing;
    float sod5Time;

    // =========================================================
    // BLINK VARIABLES
    // =========================================================

    Coroutine blinkCoroutine;

    readonly Color normalColor = Color.white;

    readonly Color darkColor =
        new Color(105f / 255f, 105f / 255f, 105f / 255f, 1f);

    // =========================================================
    // AWAKE
    // =========================================================

    void Awake()
    {
        Debug.Log("[LevelSodRollAnimation] Awake!");

        if (grassType != GrassType.Sod5Row)
        {
            BuildSprites();
        }

        BuildStatic();

        Apply(0f);

        if (grassType == GrassType.Sod3Row && showSod3RowNow)
        {
            SetSod3RowVisible(true);
        }
    }

    // =========================================================
    // 1. BUILD SPRITES
    // =========================================================

    public void BuildSprites()
    {
        if (atlasTexture == null || atlasJson == null)
        {
            Debug.LogError(
                "[Sod] Thiếu Atlas Texture hoặc Atlas JSON!"
            );
            return;
        }

        sprites.Clear();
        atlasRects.Clear();

        var root = JObject.Parse(atlasJson.text);

        foreach (var r in (JArray)root["resources"])
        {
            var rect = r["atlasRect"];

            if (rect == null)
                continue;

            string id = (string)r["attributes"]["id"];

            id = id.Split('|')[0].ToUpperInvariant();

            float x = (float)rect["x"];
            float y = (float)rect["y"];

            float w = (float)rect["width"];
            float h = (float)rect["height"];

            var uRect = new Rect(
                x,
                atlasTexture.height - y - h,
                w,
                h
            );

            atlasRects[id] = uRect;

            sprites[id] = Sprite.Create(
                atlasTexture,
                uRect,
                new Vector2(0f, 1f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect
            );
        }
    }

    // =========================================================
    // CẮT SPRITE TỪ ATLAS (dùng lại được ở chỗ khác)
    // =========================================================

    /// <summary>
    /// Cắt một ảnh bất kỳ từ Atlas PNG + JSON theo id (ví dụ "IMAGE_SOD3ROW").
    /// ppu &lt;= 0 thì dùng pixelsPerUnit của component. Pivot mặc định là góc trái-trên.
    /// Trả về null nếu không tìm thấy.
    /// </summary>
    public Sprite CutAtlasSprite(string id, float ppu = -1f, Vector2? pivot = null)
    {
        if (atlasRects.Count == 0)
            BuildSprites();

        if (!atlasRects.TryGetValue(id.ToUpperInvariant(), out Rect rect))
        {
            Debug.LogError($"[Sod] Không tìm thấy ảnh '{id}' trong Atlas JSON!");
            return null;
        }

        return Sprite.Create(
            atlasTexture,
            rect,
            pivot ?? new Vector2(0f, 1f),
            ppu > 0f ? ppu : pixelsPerUnit,
            0,
            SpriteMeshType.FullRect
        );
    }

    /// <summary>Cắt sprite ảnh cỏ 3 lane (IMAGE_SOD3ROW) từ Atlas.</summary>
    public Sprite CutSod3RowSprite(float ppu = -1f, Vector2? pivot = null)
    {
        return CutAtlasSprite("IMAGE_SOD3ROW", ppu, pivot);
    }

    /// <summary>Cắt sprite ảnh cỏ 1 lane (IMAGE_SOD1ROW) từ Atlas.</summary>
    public Sprite CutSod1RowSprite(float ppu = -1f, Vector2? pivot = null)
    {
        return CutAtlasSprite("IMAGE_SOD1ROW", ppu, pivot);
    }

    SpriteRenderer MakeSR(
        string name,
        Sprite s,
        Vector2 pos960,
        int order,
        Vector2 pivot = default)
    {
        var go = new GameObject(name);

        go.transform.SetParent(transform, false);

        go.transform.localPosition =
            new Vector3(pos960.x, -pos960.y, 0f)
            / pixelsPerUnit;

        var sr = go.AddComponent<SpriteRenderer>();

        if (pivot != default && s != null)
        {
            Rect r = s.rect;

            sr.sprite = Sprite.Create(
                s.texture,
                r,
                pivot,
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect
            );
        }
        else
        {
            sr.sprite = s;
        }

        sr.sortingOrder = sortingOrderBase + order;

        return sr;
    }

    // =========================================================
    // 2. BUILD STATIC
    // =========================================================

    public void BuildStatic()
    {
        switch (grassType)
        {
            case GrassType.Sod1Row:
                BuildSod1Row();
                break;

            case GrassType.Sod3Row:
                BuildSod3Row();
                break;

            case GrassType.Sod5Row:
                BuildSod5Row();
                break;
        }
    }

    // =========================================================
    // SOD 1 ROW
    // =========================================================

    void BuildSod1Row()
    {
        const string grassKey = "IMAGE_SOD1ROW";

        if (!sprites.ContainsKey(grassKey))
        {
            Debug.LogError(
                $"Không tìm thấy key {grassKey}!"
            );
            return;
        }

        grassSr = MakeSR(
            "Grass",
            sprites[grassKey],
            grassOffset,
            1
        );

        grassSr.maskInteraction =
            SpriteMaskInteraction.VisibleInsideMask;

        grassW = grassSr.sprite.rect.width;
        grassH = grassSr.sprite.rect.height;

        grassSr.transform.localScale = new Vector3(
            customWidthScale,
            customHeightScale,
            1f
        );

        Sprite white = CreateWhiteMaskSprite();

        var m = new GameObject("GrassMask");

        m.transform.SetParent(transform, false);

        float basePosY =
            -(grassOffset.y + grassH * 0.5f + maskOffsetY);

        m.transform.localPosition =
            new Vector3(
                grassOffset.x,
                basePosY / pixelsPerUnit,
                0f
            );

        var mask = m.AddComponent<SpriteMask>();

        mask.sprite = white;

        maskTf = m.transform;
    }

    // =========================================================
    // SOD 3 ROW
    // =========================================================

    void BuildSod3Row()
    {
        const string row1Key = "IMAGE_SOD1ROW";
        const string row3Key = "IMAGE_SOD3ROW";

        if (!sprites.ContainsKey(row1Key) ||
            !sprites.ContainsKey(row3Key))
        {
            Debug.LogError(
                "Không tìm thấy sprite Sod1Row hoặc Sod3Row!"
            );
            return;
        }

        Sprite row1Sprite = sprites[row1Key];

        row3Rect = sprites[row3Key].rect;

        row3FullW = Mathf.RoundToInt(row3Rect.width);

        var container = new GameObject("Sod3RowContainer");

        container.transform.SetParent(transform, false);

        container.transform.localPosition =
            new Vector3(
                grassOffset.x,
                -grassOffset.y,
                0f
            ) / pixelsPerUnit;

        container.transform.localScale = new Vector3(
            customWidthScale,
            customHeightScale,
            1f
        );

        var row1Go = new GameObject("Sod1Row");

        row1Go.transform.SetParent(
            container.transform,
            false
        );

        grassSr = row1Go.AddComponent<SpriteRenderer>();

        grassSr.sprite = row1Sprite;

        grassSr.sortingOrder = sortingOrderBase + 1;

        var row3Go = new GameObject("Sod3Row");

        row3Go.transform.SetParent(
            container.transform,
            false
        );

        row3Go.transform.localPosition =
            new Vector3(
                sod3RowOffset.x,
                sod3RowOffset.y,
                0f
            ) / pixelsPerUnit;

        row3Sr = row3Go.AddComponent<SpriteRenderer>();

        row3Sr.sortingOrder = sortingOrderBase + 2;

        row3Sr.enabled = false;

        grassW = row3FullW;
        grassH = row3Rect.height;

        row3LastWidth = -1;
    }

    // =========================================================
    // SOD 5 ROW
    // Cắt trực tiếp texture Background thành sprite widthPx x H
    // (giống cách Sod3Row làm), không dùng SpriteMask.
    // =========================================================

    void BuildSod5Row()
    {
        if (fiveLaneMapObject == null)
        {
            Debug.LogError("[Sod5Row] Chưa gán Five Lane Map Object!");
            return;
        }

        grassSr = fiveLaneMapObject.GetComponent<SpriteRenderer>();

        if (grassSr == null || grassSr.sprite == null)
        {
            Debug.LogError("[Sod5Row] Thiếu SpriteRenderer hoặc Sprite!");
            return;
        }

        Shader sh = fiveLaneRevealShader != null
            ? fiveLaneRevealShader
            : Shader.Find("Custom/SodReveal");

        if (sh == null)
        {
            Debug.LogError("[Sod5Row] Không tìm thấy shader Custom/SodReveal! " +
                           "Hãy kéo SodReveal.shader vào Five Lane Reveal Shader.");
            return;
        }

        Sprite src = grassSr.sprite;
        fiveLanePPU = src.pixelsPerUnit;

        if (fiveLanePPU <= 0f)
        {
            Debug.LogError("[Sod5Row] Pixels Per Unit không hợp lệ!");
            return;
        }

        Rect r = src.rect;

        row5X = Mathf.RoundToInt(fiveLaneGrassX);
        row5Y = Mathf.RoundToInt(fiveLaneGrassY);
        row5W = Mathf.RoundToInt(fiveLaneGrassWidth);
        row5H = Mathf.RoundToInt(fiveLaneGrassHeight);

        if (row5X < 0 || row5Y < 0 || row5W <= 0 || row5H <= 0 ||
            row5X + row5W > r.width || row5Y + row5H > r.height)
        {
            Debug.LogError(
                "[Sod5Row] Vùng cỏ vượt khỏi Sprite!\n" +
                $"Sprite: {r.width} x {r.height}\n" +
                $"Grass: {row5X}, {row5Y}, {row5W}, {row5H}");
            return;
        }

        // Mép trái / phải vùng cỏ theo local space của sprite (gốc là pivot).
        row5LeftLocal = (row5X - src.pivot.x) / fiveLanePPU;
        row5RightLocal = (row5X + row5W - src.pivot.x) / fiveLanePPU;
        row5ClipLocal = row5LeftLocal;

        // Background gốc (có cỏ) chỉ là nguồn sprite, không vẽ trực tiếp.
        grassSr.maskInteraction = SpriteMaskInteraction.None;
        grassSr.enabled = false;

        // Lớp reveal: cùng sprite, cùng transform, shader cắt mép phải.
        var go = new GameObject("Sod5Row_Reveal");
        go.transform.SetParent(grassSr.transform, false);

        row5Sr = go.AddComponent<SpriteRenderer>();
        row5Sr.sprite = src;
        row5Sr.flipX = grassSr.flipX;
        row5Sr.flipY = grassSr.flipY;
        row5Sr.sortingLayerID = grassSr.sortingLayerID;
        row5Sr.sortingOrder = grassSr.sortingOrder;

        row5Mat = new Material(sh);
        row5Sr.sharedMaterial = row5Mat;
        row5Mat.SetFloat(ClipXId, row5LeftLocal);

        row5Sr.enabled = false;

        grassW = row5W;
        grassH = row5H;

        SyncRevealSorting();

        Debug.Log(
            $"[Sod5Row] BUILD OK: {row5X},{row5Y} {row5W}x{row5H} PPU {fiveLanePPU}");
    }

    /// <summary>
    /// Sorting: cỏ 5 lane nằm ngay trên sprite 3 lane của bạn (nếu có gán).
    /// </summary>
    void SyncRevealSorting()
    {
        if (grassSr == null || row5Sr == null)
            return;

        int layer = grassSr.sortingLayerID;
        int order = grassSr.sortingOrder;

        if (fiveLaneSod3Renderer != null)
        {
            layer = fiveLaneSod3Renderer.sortingLayerID;
            order = fiveLaneSod3Renderer.sortingOrder + 1;
        }

        row5Sr.sortingLayerID = layer;
        row5Sr.sortingOrder = order + fiveLaneRevealOrderAdd;
    }

    void OnDestroy()
    {
        if (row5Mat != null)
            Destroy(row5Mat);
    }

    // =========================================================
    // CREATE WHITE MASK SPRITE (dùng cho Sod1Row)
    // =========================================================

    Sprite CreateWhiteMaskSprite()
    {
        Texture2D tex = new Texture2D(
            1,
            1,
            TextureFormat.RGBA32,
            false
        );

        tex.SetPixel(0, 0, Color.white);

        tex.Apply();

        return Sprite.Create(
            tex,
            new Rect(0, 0, 1, 1),
            new Vector2(0.5f, 0.5f),
            1f
        );
    }

    // =========================================================
    // 3. UPDATE
    // =========================================================

    void Update()
    {
        if (grassType == GrassType.Sod3Row)
        {
            UpdateSod3Row();
            return;
        }

        if (grassType == GrassType.Sod5Row)
        {
            UpdateSod5Row();
            return;
        }

        // Sod1Row.
        if (externalControl)
            return;

        if (autoPlayDemo)
        {
            demoTime += Time.deltaTime;

            progress = Mathf.Clamp01(
                demoTime / Mathf.Max(0.01f, demoDuration)
            );
        }

        DisplayedProgress = Mathf.MoveTowards(
            DisplayedProgress,
            progress,
            smoothSpeed * Time.deltaTime
        );

        Apply(DisplayedProgress);
    }

    // =========================================================
    // UPDATE SOD 3 ROW
    // =========================================================

    void UpdateSod3Row()
    {
        if (showSod3RowNow != lastShowSod3RowNow)
        {
            SetSod3RowVisible(showSod3RowNow);
        }

        if (playSod3Row)
        {
            playSod3Row = false;

            PlaySod3Row();
        }

        if (externalControl || !sod3Playing)
            return;

        sod3Time += Time.deltaTime;

        progress = Mathf.Clamp01(
            sod3Time / Mathf.Max(0.01f, sod3RowDuration)
        );

        DisplayedProgress = progress;

        Apply(progress);

        if (progress >= 1f)
        {
            sod3Playing = false;
        }
    }

    // =========================================================
    // UPDATE SOD 5 ROW
    // =========================================================

    void UpdateSod5Row()
    {
        // Mover đang điều khiển.
        if (externalControl)
            return;

        // Chạy animation thủ công.
        if (sod5Playing)
        {
            sod5Time += Time.deltaTime;

            progress = Mathf.Clamp01(
                sod5Time / Mathf.Max(0.01f, demoDuration)
            );

            DisplayedProgress = progress;

            ApplySod5Row(DisplayedProgress);

            if (progress >= 1f)
            {
                sod5Playing = false;

                Debug.Log("[Sod5Row] ANIMATION FINISHED!");
            }

            return;
        }

        // Chạy demo tự động nếu được bật.
        if (autoPlayDemo)
        {
            demoTime += Time.deltaTime;

            progress = Mathf.Clamp01(
                demoTime / Mathf.Max(0.01f, demoDuration)
            );

            DisplayedProgress = progress;

            ApplySod5Row(DisplayedProgress);
        }
    }

    // =========================================================
    // 4. APPLY
    // =========================================================

    public void Apply(float rawProgress)
    {
        if (grassType == GrassType.Sod3Row)
        {
            ApplySod3Row(rawProgress);
            return;
        }

        if (grassType == GrassType.Sod5Row)
        {
            ApplySod5Row(rawProgress);
            return;
        }

        // Sod1Row.
        float p = Mathf.Pow(
            Mathf.Clamp01(rawProgress),
            RollEaseExponent
        );

        if (maskTf != null)
        {
            float basePosY =
                -(grassOffset.y + grassH * 0.5f + maskOffsetY);

            maskTf.localPosition = new Vector3(
                grassOffset.x,
                basePosY / pixelsPerUnit,
                0f
            );

            float currentWidth =
                Mathf.Lerp(
                    0f,
                    grassW * customWidthScale,
                    p
                );

            maskTf.localScale = new Vector3(
                currentWidth / pixelsPerUnit,
                (grassH * customHeightScale) / pixelsPerUnit,
                1f
            );
        }
    }

    // =========================================================
    // APPLY SOD 3 ROW
    // =========================================================

    void ApplySod3Row(float rawProgress)
    {
        if (row3Sr == null)
            return;

        if (showSod3RowNow)
            return;

        bool ease = externalControl || sod3RowUseEase;

        float p = ease
            ? Mathf.Pow(
                Mathf.Clamp01(rawProgress),
                RollEaseExponent
            )
            : Mathf.Clamp01(rawProgress);

        int widthPx = p >= 1f
            ? row3FullW
            : Mathf.Clamp(
                Mathf.FloorToInt(p * row3FullW),
                0,
                row3FullW
            );

        if (widthPx == row3LastWidth)
            return;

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

    // =========================================================
    // APPLY SOD 5 ROW
    // =========================================================

    void ApplySod5Row(float rawProgress)
    {
        if (row5Sr == null || row5Mat == null)
            return;

        float raw = Mathf.Clamp01(rawProgress);

        // Game gốc: tuyến tính, không easing.
        float p = fiveLaneUseEase
            ? Mathf.Pow(raw, RollEaseExponent)
            : raw;

        if (p <= 0f)
        {
            row5ClipLocal = row5LeftLocal;
            row5Sr.enabled = false;
            return;
        }

        // Game gốc: chiều rộng crop là số nguyên pixel của ảnh gốc.
        float f = fiveLaneSnapToPixel
            ? Mathf.Floor(p * row5W) / row5W
            : p;

        row5ClipLocal = Mathf.Lerp(row5LeftLocal, row5RightLocal, f);

        row5Sr.enabled = true;

        // Xong hẳn thì bỏ giới hạn để hiện nguyên cỏ, kể cả răng cưa nhô ra ngoài vùng cỏ.
        row5Mat.SetFloat(
            ClipXId,
            p >= 1f ? 100000f : row5ClipLocal
        );
    }

    // =========================================================
    // 5. SPRITE CACHE
    // =========================================================

    Sprite GetRow3Sprite(int widthPx)
    {
        if (!row3Cache.TryGetValue(widthPx, out Sprite s))
        {
            s = Sprite.Create(
                atlasTexture,
                new Rect(
                    row3Rect.x,
                    row3Rect.y,
                    widthPx,
                    row3Rect.height
                ),
                new Vector2(0f, 1f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect
            );

            row3Cache[widthPx] = s;
        }

        return s;
    }

    // =========================================================
    // 6. EXTERNAL CONTROL
    // =========================================================

    public void SetProgress(float p)
    {
        progress = Mathf.Clamp01(p);
    }

    public void ForceProgress(float p)
    {
        progress = Mathf.Clamp01(p);

        DisplayedProgress = progress;

        if (grassType == GrassType.Sod5Row)
        {
            sod5Playing = false;

            ApplySod5Row(DisplayedProgress);
        }
        else
        {
            Apply(DisplayedProgress);
        }
    }

    // =========================================================
    // 7. SOD 3 ROW API
    // =========================================================

    public void PlaySod3Row()
    {
        if (grassType != GrassType.Sod3Row)
            return;

        if (showSod3RowNow)
        {
            SetSod3RowVisible(false);
        }

        sod3Time = 0f;

        sod3Playing = true;
    }

    public void SetSod3RowVisible(bool visible)
    {
        if (grassType != GrassType.Sod3Row ||
            row3Sr == null)
            return;

        sod3Playing = false;

        sod3Time = 0f;

        showSod3RowNow = visible;

        lastShowSod3RowNow = visible;

        if (visible)
        {
            row3Sr.sprite = GetRow3Sprite(row3FullW);

            row3Sr.enabled = true;

            row3LastWidth = row3FullW;

            if (grassSr != null)
                grassSr.enabled = false;

            progress = 1f;

            DisplayedProgress = 1f;
        }
        else
        {
            row3Sr.sprite = null;

            row3Sr.enabled = false;

            row3LastWidth = -1;

            if (grassSr != null)
                grassSr.enabled = true;

            progress = 0f;

            DisplayedProgress = 0f;
        }
    }

    public void ResetSod3Row()
    {
        SetSod3RowVisible(false);
    }

    // =========================================================
    // 8. SOD 5 ROW API
    // =========================================================

    /// <summary>
    /// Chạy animation Sod5Row từ trái sang phải.
    /// </summary>
    public void PlaySod5Row()
    {
        if (grassType != GrassType.Sod5Row)
        {
            Debug.LogError("[Sod5Row] Grass Type không phải Sod5Row!");
            return;
        }

        if (row5Sr == null)
        {
            Debug.LogError(
                "[Sod5Row] Reveal chưa được tạo! Kiểm tra BuildSod5Row."
            );
            return;
        }

        externalControl = false;

        autoPlayDemo = false;

        demoTime = 0f;

        sod5Time = 0f;

        progress = 0f;

        DisplayedProgress = 0f;

        SyncRevealSorting();

        ApplySod5Row(0f);

        sod5Playing = true;

        Debug.Log("[Sod5Row] START ANIMATION!");
    }

    /// <summary>
    /// Hiện đầy đủ cỏ 5 lane ngay lập tức.
    /// </summary>
    public void ShowSod5RowNow()
    {
        if (grassType != GrassType.Sod5Row)
            return;

        if (row5Sr == null)
        {
            Debug.LogError("[Sod5Row] Reveal chưa được tạo!");
            return;
        }

        sod5Playing = false;

        sod5Time = 0f;

        progress = 1f;

        DisplayedProgress = 1f;

        ApplySod5Row(1f);

        Debug.Log("[Sod5Row] SHOW FULL!");
    }

    /// <summary>
    /// Reset Sod5Row về trạng thái ban đầu.
    /// </summary>
    public void ResetSod5Row()
    {
        if (grassType != GrassType.Sod5Row)
            return;

        sod5Playing = false;

        sod5Time = 0f;

        demoTime = 0f;

        progress = 0f;

        DisplayedProgress = 0f;

        ApplySod5Row(0f);

        Debug.Log("[Sod5Row] RESET!");
    }

    // =========================================================
    // 9. BLINK
    // =========================================================

    void SetGrassColor(Color c)
    {
        if (grassSr != null)
            grassSr.color = c;

        if (row3Sr != null)
            row3Sr.color = c;

        if (row5Sr != null)
            row5Sr.color = c;

    }

    public void StartBlinkDark()
    {
        if (grassSr == null)
            return;

        if (blinkCoroutine != null)
        {
            StopCoroutine(blinkCoroutine);
        }

        blinkCoroutine = StartCoroutine(
            BlinkDarkCoroutine()
        );
    }

    IEnumerator BlinkDarkCoroutine()
    {
        while (true)
        {
            float timer = 0f;

            while (timer < 0.75f)
            {
                timer += Time.deltaTime;

                SetGrassColor(
                    Color.Lerp(
                        normalColor,
                        darkColor,
                        Mathf.Clamp01(timer / 0.75f)
                    )
                );

                yield return null;
            }

            timer = 0f;

            while (timer < 0.75f)
            {
                timer += Time.deltaTime;

                SetGrassColor(
                    Color.Lerp(
                        darkColor,
                        normalColor,
                        Mathf.Clamp01(timer / 0.75f)
                    )
                );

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