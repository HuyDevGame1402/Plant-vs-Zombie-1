using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PvZ1-style conveyor belt (thanh trượt dọc) cho Unity UGUI + spawn card cây chạy trên băng chuyền.
/// Gắn vào 1 GameObject nằm trong Canvas, kéo vào:
///   - Atlas Texture : LOADINGIMAGES_PLANTSZOMBIES_2_960_00.PNG
///   - Cut Json      : LoadingImages_PlantsZombies_2_960.json  (đổi đuôi .json -> .txt nếu Unity không nhận TextAsset)
///   - Card Prefab   : prefab GUI của card cây (phải có RectTransform)
/// Card đi từ điểm spawn (dưới đáy) lên điểm cao nhất, xếp chồng cách nhau cardSpacing.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class PvzConveyorBeltUI : MonoBehaviour
{
    [Header("Input (chỉ cần kéo 2 cái này)")]
    public Texture2D atlasTexture;
    public TextAsset cutJson;

    [Header("Tên sprite trong JSON (không cần đổi)")]
    public string frameId = "IMAGE_CONVEYORBELT_BACKDROP";
    public string beltId = "IMAGE_CONVEYORBELT_BELT";

    [Header("Animation băng chuyền")]
    [Tooltip("Tốc độ cuộn, đơn vị pixel của sprite gốc / giây. Dương = chạy từ dưới lên, âm = chạy từ trên xuống.")]
    public float speed = 60f;
    [Tooltip("Thời gian tăng / giảm tốc khi Play / Stop (giây). 0 = tức thì.")]
    public float easeTime = 0.35f;
    public bool playOnStart = true;
    [Tooltip("Cho chạy ngay cả khi Time.timeScale = 0 (pause menu).")]
    public bool useUnscaledTime = false;

    [Header("Layout (theo pixel của sprite gốc, mặc định đã khớp PvZ)")]
    [Tooltip("Vùng băng chuyền nằm trong khung: rộng 110px / khung rộng 124px.")]
    public float beltAreaWidth = 110f;

    [Header("Khung bên phải")]
    [Tooltip("Dịch khung phải theo pixel sprite gốc. Âm = lùi vào trong (về phía băng chuyền), dương = ra ngoài.")]
    public float rightFrameOffset = 0f;

    [Header("Khung bên trái (bản lật của khung phải)")]
    public bool mirrorLeftFrame = true;
    [Tooltip("Dịch khung trái sang trái bao nhiêu pixel sprite gốc (âm = sang trái).")]
    public float leftFrameOffset = -18f;

    [Header("Card cây trên băng chuyền")]
    [Tooltip("Prefab GUI mặc định của card. Cũng có thể truyền prefab khác vào SpawnCard(prefab).")]
    public GameObject cardPrefab;
    [Tooltip("Khoảng cách trục Y giữa 2 card (đơn vị UI, không scale).")]
    public float cardSpacing = 120f;
    [Tooltip("Khoảng cách từ MÉP TRÊN của băng chuyền xuống TÂM card trên cùng (điểm cao nhất). Tăng = card dừng thấp hơn.")]
    public float topOffset = 65f;
    [Tooltip("Khoảng cách từ MÉP DƯỚI của băng chuyền xuống TÂM card lúc spawn. Dương = spawn bên dưới đáy (ẩn), 0 = tâm card đúng mép đáy.")]
    public float spawnOffset = 70f;
    [Tooltip("Lệch ngang của card so với tâm băng chuyền.")]
    public float cardXOffset = 0f;
    [Tooltip("Nhân tốc độ card so với tốc độ băng chuyền (1 = dính đúng với băng chuyền).")]
    public float cardSpeedMultiplier = 1f;
    [Tooltip("Cắt card ở mép băng chuyền (card trượt vào từ đáy trông như chui ra từ dưới khung).")]
    public bool clipCards = true;
    [Tooltip("Bật: card đi qua vạch cyan (switchToTopY) thì được chuyển lên layer CAO HƠN 2 khung. Card chưa qua vạch vẫn nằm DƯỚI khung.")]
    public bool moveToTopLayer = true;
    [Tooltip("Khoảng cách từ MÉP DƯỚI băng chuyền lên tới vạch chuyển layer (tính theo TÂM card). Card có tâm vượt vạch này sẽ lên layer trên khung. Vạch hiển thị màu cyan trong Scene view.")]
    public float switchToTopY = 320f;
    [Tooltip("Tự spawn card cho mục đích test, giây/lần. 0 = tắt.")]
    public float autoSpawnInterval = 0f;
    public bool drawGizmos = true;

    // ---- events ----
    public event Action<RectTransform> OnCardSpawned;
    public event Action<RectTransform> OnCardRemoved;

    // ---- runtime ----
    RectTransform _root, _mask, _cardLayer, _topLayer;
    Image[] _tiles = new Image[0];
    Image _frame, _frameLeft;
    Sprite _frameSprite, _beltSprite;
    Vector2 _frameSize, _beltSize;
    float _offset;          // quãng đã cuộn (đơn vị sprite gốc)
    float _currentSpeed;
    float _sy = 1f;         // tỉ lệ sprite gốc -> UI theo trục Y
    bool _playing;
    float _autoTimer;

    readonly List<RectTransform> _cards = new List<RectTransform>();   // [0] = card trên cùng (cũ nhất)
    readonly Queue<GameObject> _queue = new Queue<GameObject>();

    // ---------- JSON model (JsonUtility bỏ qua field thừa) ----------
    [Serializable] class CutFile { public Res[] resources; }
    [Serializable] class Res { public Attr attributes; public AtlasRect atlasRect; }
    [Serializable] class Attr { public string id; }
    [Serializable] class AtlasRect { public int x, y, width, height; }

    // =====================================================================
    //  API băng chuyền
    // =====================================================================
    public void Play() { _playing = true; if (easeTime <= 0f) _currentSpeed = speed; }
    public void Stop() { _playing = false; if (easeTime <= 0f) _currentSpeed = 0f; }
    public void SetSpeed(float s) { speed = s; }

    // =====================================================================
    //  API card
    // =====================================================================
    /// <summary>Danh sách card đang có trên băng chuyền. [0] = trên cùng.</summary>
    public IReadOnlyList<RectTransform> Cards => _cards;
    public int Count => _cards.Count;
    /// <summary>Số card đang chờ được spawn (vì chưa đủ chỗ / chưa đủ khoảng cách).</summary>
    public int PendingCount => _queue.Count;
    /// <summary>Số card tối đa xếp được trên băng chuyền với topOffset / cardSpacing hiện tại.</summary>
    public int Capacity => _cardLayer == null ? 0 : Mathf.Max(0, Mathf.FloorToInt((CardTopY - 0f) / cardSpacing) + 1);
    public bool IsFull => _cards.Count + _queue.Count >= Capacity;

    /// <summary>Xếp 1 card vào hàng đợi spawn. Prefab null = dùng cardPrefab. Card sẽ xuất hiện khi đủ khoảng cách.</summary>
    public void SpawnCard(GameObject prefab = null)
    {
        prefab = prefab != null ? prefab : cardPrefab;
        if (prefab == null) { Debug.LogWarning("[PvzConveyorBeltUI] Chưa có cardPrefab."); return; }
        _queue.Enqueue(prefab);
    }

    public int IndexOf(RectTransform card) => _cards.IndexOf(card);
    public RectTransform GetCard(int index) => (index >= 0 && index < _cards.Count) ? _cards[index] : null;

    /// <summary>Xoá 1 card khỏi băng chuyền (vd khi người chơi chọn cây). Các card phía sau tự dồn lên.</summary>
    public bool RemoveCard(RectTransform card, bool destroy = true)
    {
        if (card == null || !_cards.Remove(card)) return false;
        OnCardRemoved?.Invoke(card);
        if (destroy) Destroy(card.gameObject);
        return true;
    }

    public bool RemoveCardAt(int index, bool destroy = true) => RemoveCard(GetCard(index), destroy);

    public void ClearCards(bool destroy = true)
    {
        for (int i = _cards.Count - 1; i >= 0; i--) RemoveCard(_cards[i], destroy);
        _queue.Clear();
    }

    // Toạ độ Y trong CardLayer, gốc ở ĐÁY layer, trục Y hướng lên
    float CardTopY => _cardLayer.rect.height - topOffset;
    float CardSpawnY => -spawnOffset;
    float SlotY(int index) => CardTopY - index * cardSpacing;

    // =====================================================================
    //  Unity
    // =====================================================================
    void Start()
    {
        Build();
        _playing = playOnStart;
        _currentSpeed = _playing ? speed : 0f;
    }

    void OnEnable()
    {
        if (!Application.isPlaying) Build();
    }

    void OnValidate()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () => { if (this != null && !Application.isPlaying) Build(); };
#endif
    }

    [ContextMenu("Rebuild")]
    public void Build()
    {
        if (atlasTexture == null || cutJson == null) return;

        _root = (RectTransform)transform;

        if (!TryGetSprite(frameId, out _frameSprite) || !TryGetSprite(beltId, out _beltSprite))
        {
            Debug.LogError("[PvzConveyorBeltUI] Không tìm thấy sprite trong JSON. Kiểm tra lại frameId / beltId.");
            return;
        }

        _frameSize = _frameSprite.rect.size;   // 124 x 640
        _beltSize = _beltSprite.rect.size;     // 110 x 220

        if (_root.rect.width < 1f || _root.rect.height < 1f)
            _root.sizeDelta = _frameSize;

        // dọn con cũ (card cũng bị xoá theo CardLayer)
        for (int i = _root.childCount - 1; i >= 0; i--)
        {
            var c = _root.GetChild(i);
            if (c.name == "BeltMask" || c.name == "CardLayer" || c.name == "CardLayerTop" || c.name == "Frame" || c.name == "FrameLeft")
            {
                if (Application.isPlaying) Destroy(c.gameObject);
                else DestroyImmediate(c.gameObject);
            }
        }
        _cards.Clear();
        _queue.Clear();

        float areaMaxX = beltAreaWidth / _frameSize.x;

        // 1) Băng chuyền (dưới cùng)
        var maskGo = new GameObject("BeltMask", typeof(RectTransform), typeof(RectMask2D));
        maskGo.hideFlags = HideFlags.DontSave;
        _mask = (RectTransform)maskGo.transform;
        _mask.SetParent(_root, false);
        _mask.anchorMin = new Vector2(0f, 0f);
        _mask.anchorMax = new Vector2(areaMaxX, 1f);
        _mask.offsetMin = _mask.offsetMax = Vector2.zero;

        // 2) Layer chứa card (giữa: trên băng chuyền, dưới khung)
        var layerGo = new GameObject("CardLayer", typeof(RectTransform), typeof(RectMask2D));
        layerGo.hideFlags = HideFlags.DontSave;
        _cardLayer = (RectTransform)layerGo.transform;
        _cardLayer.SetParent(_root, false);
        _cardLayer.anchorMin = new Vector2(0f, 0f);
        _cardLayer.anchorMax = new Vector2(areaMaxX, 1f);
        _cardLayer.offsetMin = _cardLayer.offsetMax = Vector2.zero;
        layerGo.GetComponent<RectMask2D>().enabled = clipCards;

        // 3) Khung phải (trên cùng)
        var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frameGo.hideFlags = HideFlags.DontSave;
        var fr = (RectTransform)frameGo.transform;
        fr.SetParent(_root, false);
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
        fr.offsetMin = fr.offsetMax = Vector2.zero;
        _frame = frameGo.GetComponent<Image>();
        _frame.sprite = _frameSprite;
        _frame.raycastTarget = false;

        // 4) Khung trái: bản copy lật scale X = -1
        _frameLeft = null;
        if (mirrorLeftFrame)
        {
            var leftGo = new GameObject("FrameLeft", typeof(RectTransform), typeof(Image));
            leftGo.hideFlags = HideFlags.DontSave;
            var fl = (RectTransform)leftGo.transform;
            fl.SetParent(_root, false);
            fl.anchorMin = Vector2.zero; fl.anchorMax = Vector2.one;
            fl.offsetMin = fl.offsetMax = Vector2.zero;
            fl.localScale = new Vector3(-1f, 1f, 1f);
            _frameLeft = leftGo.GetComponent<Image>();
            _frameLeft.sprite = _frameSprite;
            _frameLeft.raycastTarget = false;
        }

        // 5) Layer card đã dừng: nằm TRÊN cả 2 khung, cùng toạ độ với CardLayer, không cắt
        var topGo = new GameObject("CardLayerTop", typeof(RectTransform));
        topGo.hideFlags = HideFlags.DontSave;
        _topLayer = (RectTransform)topGo.transform;
        _topLayer.SetParent(_root, false);
        _topLayer.anchorMin = new Vector2(0f, 0f);
        _topLayer.anchorMax = new Vector2(areaMaxX, 1f);
        _topLayer.offsetMin = _topLayer.offsetMax = Vector2.zero;
        _topLayer.SetAsLastSibling();

        _tiles = new Image[0];
        Layout();
    }

    void Update()
    {
        if (_mask == null) { if (atlasTexture && cutJson) Build(); return; }

        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
        if (!Application.isPlaying) dt = 0f;

        float target = _playing ? speed : 0f;
        if (easeTime > 0f)
        {
            float accel = Mathf.Max(Mathf.Abs(speed), 1f) / easeTime;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, target, accel * dt);
        }
        else _currentSpeed = target;

        _offset += _currentSpeed * dt;
        if (_offset > 1e6f || _offset < -1e6f) _offset %= _beltSize.y;

        Layout();

        if (Application.isPlaying) UpdateCards(dt);
    }

    // =====================================================================
    //  Băng chuyền + khung
    // =====================================================================
    void Layout()
    {
        if (_mask == null || _beltSprite == null) return;

        Rect r = _mask.rect;
        if (r.width < 1f || r.height < 1f) return;

        _sy = r.height / _frameSize.y;
        float tileH = _beltSize.y * _sy;
        float tileW = r.width;

        // khung phải (offset âm = lùi vào trong)
        if (_frame != null)
        {
            float rx = rightFrameOffset * (_root.rect.width / _frameSize.x);
            var fr = _frame.rectTransform;
            fr.offsetMin = new Vector2(rx, 0f);
            fr.offsetMax = new Vector2(rx, 0f);
        }

        // khung trái (offset âm = dịch sang trái)
        if (_frameLeft != null)
        {
            float ox = leftFrameOffset * (_root.rect.width / _frameSize.x);
            var fl = _frameLeft.rectTransform;
            fl.offsetMin = new Vector2(ox, 0f);
            fl.offsetMax = new Vector2(ox, 0f);
        }

        int need = Mathf.CeilToInt(r.height / tileH) + 2;
        if (_tiles.Length != need) RebuildTiles(need);

        float o = Mathf.Repeat(_offset * _sy, tileH);   // 0..tileH
        for (int i = 0; i < _tiles.Length; i++)
        {
            var rt = _tiles[i].rectTransform;
            float top = -(i * tileH) + o;   // offset tăng -> tile trượt LÊN
            rt.anchoredPosition = new Vector2(0f, top);
            rt.sizeDelta = new Vector2(tileW, tileH + 1f);   // +1px chồng mép tránh khe hở
        }
    }

    void RebuildTiles(int count)
    {
        foreach (var t in _tiles) if (t) { if (Application.isPlaying) Destroy(t.gameObject); else DestroyImmediate(t.gameObject); }
        _tiles = new Image[count];
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Tile" + i, typeof(RectTransform), typeof(Image));
            go.hideFlags = HideFlags.DontSave;
            var rt = (RectTransform)go.transform;
            rt.SetParent(_mask, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);   // neo góc trên-trái
            rt.pivot = new Vector2(0f, 1f);
            var img = go.GetComponent<Image>();
            img.sprite = _beltSprite;
            img.raycastTarget = false;
            _tiles[i] = img;
        }
    }

    // =====================================================================
    //  Card
    // =====================================================================
    void UpdateCards(float dt)
    {
        if (_cardLayer == null) return;
        if (_cardLayer.rect.height < 1f) return;

        // dọn card đã bị destroy từ bên ngoài
        for (int i = _cards.Count - 1; i >= 0; i--)
            if (_cards[i] == null) _cards.RemoveAt(i);

        // auto spawn (test)
        if (autoSpawnInterval > 0f && cardPrefab != null)
        {
            _autoTimer += dt;
            if (_autoTimer >= autoSpawnInterval) { _autoTimer = 0f; if (!IsFull) SpawnCard(); }
        }

        // nhả hàng đợi: cần còn chỗ trên băng chuyền + card trước đã đi đủ cardSpacing khỏi điểm spawn
        while (_queue.Count > 0)
        {
            int idx = _cards.Count;
            if (SlotY(idx) < 0f) break;                                   // hết chỗ
            if (idx > 0 && _cards[idx - 1].anchoredPosition.y - CardSpawnY < cardSpacing) break;   // chưa đủ khoảng cách
            CreateCard(_queue.Dequeue());
        }

        // di chuyển: mỗi card chạy lên slot của nó theo tốc độ băng chuyền, dừng khi tới slot
        float step = Mathf.Max(0f, _currentSpeed) * _sy * cardSpeedMultiplier * dt;
        for (int i = 0; i < _cards.Count; i++)
        {
            var rt = _cards[i];
            float y = Mathf.MoveTowards(rt.anchoredPosition.y, SlotY(i), step);
            rt.anchoredPosition = new Vector2(cardXOffset, y);

            // Card đã đi qua vạch switchToTopY -> lên layer trên khung; chưa qua -> ở layer dưới khung
            bool passed = y >= switchToTopY;
            RectTransform wantParent = (moveToTopLayer && passed && _topLayer != null) ? _topLayer : _cardLayer;
            if (rt.parent != wantParent) rt.SetParent(wantParent, false);
        }
    }

    void CreateCard(GameObject prefab)
    {
        var go = Instantiate(prefab, _cardLayer, false);
        var rt = go.transform as RectTransform;
        if (rt == null)
        {
            Debug.LogError("[PvzConveyorBeltUI] Prefab card phải là UI (có RectTransform).");
            Destroy(go);
            return;
        }
        // neo giữa-đáy, pivot ở tâm: mọi offset đều tính theo TÂM card
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cardXOffset, CardSpawnY);
        rt.localScale = Vector3.one;
        _cards.Add(rt);
        OnCardSpawned?.Invoke(rt);
    }

    // =====================================================================
    //  Gizmos: vạch xanh = điểm cao nhất, vạch đỏ = điểm spawn
    // =====================================================================
    void OnDrawGizmos()
    {
        if (!drawGizmos || _cardLayer == null) return;
        Rect r = _cardLayer.rect;

        DrawLine(r, r.yMin + (r.height - topOffset), Color.green);        // tâm card trên cùng
        DrawLine(r, r.yMin - spawnOffset, Color.red);                      // tâm card lúc spawn
        if (moveToTopLayer) DrawLine(r, r.yMin + switchToTopY, Color.cyan);   // vạch chuyển lên layer trên khung
        Gizmos.color = new Color(1f, 1f, 0f, 0.35f);                       // các slot xếp chồng
        for (int i = 1; i < 12; i++)
        {
            float y = r.yMin + (r.height - topOffset) - i * cardSpacing;
            if (y < r.yMin) break;
            DrawLine(r, y, Gizmos.color);
        }
    }

    void DrawLine(Rect r, float localY, Color c)
    {
        Gizmos.color = c;
        Vector3 a = _cardLayer.TransformPoint(new Vector3(r.xMin, localY, 0f));
        Vector3 b = _cardLayer.TransformPoint(new Vector3(r.xMax, localY, 0f));
        Gizmos.DrawLine(a, b);
    }

    // =====================================================================
    //  Cắt sprite từ atlas theo JSON
    // =====================================================================
    bool TryGetSprite(string id, out Sprite sprite)
    {
        sprite = null;
        var data = JsonUtility.FromJson<CutFile>(cutJson.text.TrimStart('\uFEFF'));
        if (data == null || data.resources == null) return false;

        foreach (var r in data.resources)
        {
            if (r.attributes == null || string.IsNullOrEmpty(r.attributes.id)) continue;
            string name = r.attributes.id;
            int bar = name.IndexOf('|');
            if (bar >= 0) name = name.Substring(0, bar);
            if (!string.Equals(name, id, StringComparison.OrdinalIgnoreCase)) continue;
            if (r.atlasRect == null || r.atlasRect.width <= 0) continue;

            // JSON gốc: gốc toạ độ ở góc TRÊN-trái, Unity: góc DƯỚI-trái -> lật Y
            var rect = new Rect(r.atlasRect.x,
                                atlasTexture.height - r.atlasRect.y - r.atlasRect.height,
                                r.atlasRect.width, r.atlasRect.height);
            sprite = Sprite.Create(atlasTexture, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSave;
            return true;
        }
        return false;
    }
}