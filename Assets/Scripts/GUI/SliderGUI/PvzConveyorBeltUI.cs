using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using PVZ.Conveyor;

/// <summary>
/// PvZ-style conveyor belt.
/// - Dựng khung + băng chuyền từ atlas/json, cuộn từ dưới lên.
/// - Nhận BossPlantData từ ConveyorSystem và tạo GUI card (prefab có ButtonSelectPlant).
/// - Bắt click của từng card: hiện border chọn, ẩn border card đang chọn trước đó (giống LogicSelectPlantUI).
/// - Card dùng Object Pool: dùng xong chỉ ẩn đi, reset border, lần sau lấy lại dùng.
/// </summary>
[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public class PvzConveyorBeltUI : MonoBehaviour
{
    [Header("Input")]
    public Texture2D atlasTexture;
    public TextAsset cutJson;

    [Header("Conveyor System")]
    [SerializeField] private ConveyorSystem conveyorSystem;

    [Header("Tên sprite trong JSON")]
    public string frameId = "IMAGE_CONVEYORBELT_BACKDROP";
    public string beltId = "IMAGE_CONVEYORBELT_BELT";

    [Header("Animation băng chuyền")]
    public float speed = 60f;
    public float easeTime = 0.35f;
    public bool playOnStart = true;
    public bool useUnscaledTime = false;

    [Header("Layout")]
    public float beltAreaWidth = 110f;

    [Header("Khung bên phải")]
    public float rightFrameOffset = 0f;

    [Header("Khung bên trái")]
    public bool mirrorLeftFrame = true;
    public float leftFrameOffset = -18f;

    [Header("Card cây trên băng chuyền")]
    public GameObject cardPrefab;
    public float cardSpacing = 120f;
    public float topOffset = 65f;
    public float spawnOffset = 70f;
    public float cardXOffset = 0f;
    public float cardSpeedMultiplier = 1f;
    public bool clipCards = true;
    public bool moveToTopLayer = true;
    public float switchToTopY = 320f;
    public float autoSpawnInterval = 0f;
    public bool drawGizmos = true;

    [Header("Chọn card / Object Pool")]
    [Tooltip("Bật: khi CreatePlantManager báo đã trồng cây (OnCreatedPlantEvent), card đang chọn được ẩn đi và trả về pool.")]
    public bool consumeSelectedOnPlanted = true;
    [Tooltip("Bật: khi ConveyorSystem.OnPlantRemoved bắn ra, card tương ứng được ẩn đi và trả về pool. " +
             "Chỉ bật MỘT trong hai (consumeSelectedOnPlanted / syncRemovalFromConveyor) để tránh xoá trùng card.")]
    public bool syncRemovalFromConveyor = false;
    [Tooltip("Tạo sẵn bao nhiêu card (ẩn) trong pool lúc Start. 0 = tạo khi cần.")]
    public int poolPrewarm = 0;

    // Events
    public event Action<RectTransform> OnCardSpawned;
    public event Action<RectTransform> OnCardRemoved;
    /// <summary>Card được chọn (button) hoặc null khi bỏ chọn.</summary>
    public event Action<ButtonSelectPlant> OnCardSelectionChanged;

    // Runtime
    private RectTransform _root;
    private RectTransform _mask;
    private RectTransform _cardLayer;
    private RectTransform _topLayer;
    private RectTransform _poolRoot;

    private Image[] _tiles = new Image[0];
    private Image _frame;
    private Image _frameLeft;

    private Sprite _frameSprite;
    private Sprite _beltSprite;

    private Vector2 _frameSize;
    private Vector2 _beltSize;

    private float _offset;
    private float _currentSpeed;
    private float _sy = 1f;

    private bool _playing;
    private float _autoTimer;

    private bool _plantCreatedSubscribed;

    // [0] = card trên cùng (cũ nhất)
    private readonly List<RectTransform> _cards = new List<RectTransform>();

    private class PendingCard
    {
        public GameObject prefab;
        public BossPlantData plantData;
    }

    // Hàng đợi spawn (FIFO, dùng List để có thể xoá phần tử theo index)
    private readonly List<PendingCard> _queue = new List<PendingCard>();

    // Thông tin card đang nằm trên băng chuyền
    private class CardInfo
    {
        public GameObject prefab;
        public ButtonSelectPlant button;
        public BossPlantData data;
    }

    private readonly Dictionary<RectTransform, CardInfo> _info = new Dictionary<RectTransform, CardInfo>();

    // button -> card root (cho mọi instance còn sống, kể cả đang nằm trong pool)
    private readonly Dictionary<ButtonSelectPlant, RectTransform> _buttonToCard =
        new Dictionary<ButtonSelectPlant, RectTransform>();

    // Object pool theo prefab
    private readonly Dictionary<GameObject, Stack<RectTransform>> _pool =
        new Dictionary<GameObject, Stack<RectTransform>>();

    // Card đang được chọn
    private ButtonSelectPlant _selected;

    [Serializable] private class CutFile { public Res[] resources; }
    [Serializable] private class Res { public Attr attributes; public AtlasRect atlasRect; }
    [Serializable] private class Attr { public string id; }
    [Serializable] private class AtlasRect { public int x, y, width, height; }

    // =========================================================
    // API băng chuyền
    // =========================================================

    public void Play()
    {
        _playing = true;
        if (easeTime <= 0f) _currentSpeed = speed;
    }

    public void Stop()
    {
        _playing = false;
        if (easeTime <= 0f) _currentSpeed = 0f;
    }

    public void SetSpeed(float s) { speed = s; }

    // =========================================================
    // API card
    // =========================================================

    public IReadOnlyList<RectTransform> Cards => _cards;
    public int Count => _cards.Count;
    public int PendingCount => _queue.Count;

    public int Capacity =>
        _cardLayer == null
            ? 0
            : Mathf.Max(0, Mathf.FloorToInt((CardTopY - 0f) / cardSpacing) + 1);

    public bool IsFull => _cards.Count + _queue.Count >= Capacity;

    /// <summary>Button của card đang được chọn (null nếu chưa chọn).</summary>
    public ButtonSelectPlant SelectedButton => _selected;

    /// <summary>RectTransform root của card đang được chọn (null nếu chưa chọn).</summary>
    public RectTransform SelectedCard =>
        _selected != null && _buttonToCard.TryGetValue(_selected, out var rt) ? rt : null;

    /// <summary>Spawn card với BossPlantData (dùng cardPrefab).</summary>
    public void SpawnCard(BossPlantData plantData)
    {
        if (plantData == null) return;

        if (cardPrefab == null)
        {
            Debug.LogWarning("[PvzConveyorBeltUI] Chưa gán cardPrefab.");
            return;
        }

        _queue.Add(new PendingCard { prefab = cardPrefab, plantData = plantData });
    }

    /// <summary>Spawn card bằng prefab tùy chọn (dùng cho test).</summary>
    public void SpawnCard(GameObject prefab = null)
    {
        prefab = prefab != null ? prefab : cardPrefab;

        if (prefab == null)
        {
            Debug.LogWarning("[PvzConveyorBeltUI] Chưa có cardPrefab.");
            return;
        }

        _queue.Add(new PendingCard { prefab = prefab, plantData = null });
    }

    public int IndexOf(RectTransform card) => _cards.IndexOf(card);

    public RectTransform GetCard(int index) =>
        index >= 0 && index < _cards.Count ? _cards[index] : null;

    /// <summary>
    /// Gỡ card khỏi băng chuyền. recycle = true: ẩn card, reset border và trả về pool.
    /// recycle = false: chỉ gỡ khỏi danh sách, không đụng tới GameObject.
    /// Các card phía sau tự dồn lên.
    /// </summary>
    public bool RemoveCard(RectTransform card, bool recycle = true)
    {
        if (card == null || !_cards.Remove(card))
            return false;

        OnCardRemoved?.Invoke(card);

        if (recycle)
            Recycle(card);
        else
            _info.Remove(card);

        return true;
    }

    public bool RemoveCardAt(int index, bool recycle = true) =>
        RemoveCard(GetCard(index), recycle);

    /// <summary>Gỡ card đang chọn (vd sau khi trồng cây). Trả về false nếu chưa chọn card nào.</summary>
    public bool ConsumeSelectedCard()
    {
        RectTransform card = SelectedCard;
        if (card == null) return false;
        return RemoveCard(card, true);
    }

    /// <summary>
    /// Gỡ card theo index (index trong Bank của ConveyorSystem, gồm cả card đang chờ spawn).
    /// expected != null: chỉ gỡ khi đúng BossPlantData, không khớp thì tìm theo data.
    /// </summary>
    public bool ConsumeCardAt(int index, BossPlantData expected = null)
    {
        if (index >= 0 && index < _cards.Count)
        {
            RectTransform rt = _cards[index];
            if (expected == null || (_info.TryGetValue(rt, out var info) && info.data == expected))
                return RemoveCard(rt, true);
        }
        else if (index >= _cards.Count)
        {
            int q = index - _cards.Count;
            if (q < _queue.Count && (expected == null || _queue[q].plantData == expected))
            {
                _queue.RemoveAt(q);
                return true;
            }
        }

        if (expected == null) return false;

        // Fallback: tìm theo data
        for (int i = 0; i < _cards.Count; i++)
        {
            if (_info.TryGetValue(_cards[i], out var info) && info.data == expected)
                return RemoveCard(_cards[i], true);
        }

        for (int i = 0; i < _queue.Count; i++)
        {
            if (_queue[i].plantData == expected)
            {
                _queue.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    public void ClearCards(bool recycle = true)
    {
        for (int i = _cards.Count - 1; i >= 0; i--)
            RemoveCard(_cards[i], recycle);

        _queue.Clear();
    }

    /// <summary>Bỏ chọn card hiện tại (ẩn border).</summary>
    public void ClearSelection()
    {
        if (_selected == null) return;

        ButtonSelectPlant old = _selected;

        old.ActiveSelectGUIPlant(false);
        _selected = null;

        // Đồng bộ: CreatePlantManager cũng bỏ lựa chọn cây này
        if (CreatePlantManager.Instance != null)
            CreatePlantManager.Instance.ClearPlantSelection(old);

        OnCardSelectionChanged?.Invoke(null);
    }

    private float CardTopY => _cardLayer.rect.height - topOffset;
    private float CardSpawnY => -spawnOffset;
    private float SlotY(int index) => CardTopY - index * cardSpacing;

    // =========================================================
    // Unity lifecycle
    // =========================================================

    private void Awake()
    {
        _root = (RectTransform)transform;
    }

    private void Start()
    {
        Build();

        _playing = playOnStart;
        _currentSpeed = _playing ? speed : 0f;

        if (!Application.isPlaying) return;

        RegisterConveyorSystem();
        TrySubscribePlantCreated();
        Prewarm(poolPrewarm);
        SyncExistingPlants();
    }

    private void OnDestroy()
    {
        UnregisterConveyorSystem();
        UnsubscribePlantCreated();

        foreach (var kv in _buttonToCard)
        {
            if (kv.Key != null)
                kv.Key.OnChoosePlantEvent -= OnCardButtonChosen;
        }

        _buttonToCard.Clear();
    }

    private void RegisterConveyorSystem()
    {
        if (conveyorSystem == null) return;

        conveyorSystem.OnPlantAdded += HandlePlantAdded;
        conveyorSystem.OnPlantRemoved += HandlePlantRemoved;
    }

    private void UnregisterConveyorSystem()
    {
        if (conveyorSystem == null) return;

        conveyorSystem.OnPlantAdded -= HandlePlantAdded;
        conveyorSystem.OnPlantRemoved -= HandlePlantRemoved;
    }

    private void TrySubscribePlantCreated()
    {
        if (_plantCreatedSubscribed || !consumeSelectedOnPlanted) return;
        if (CreatePlantManager.Instance == null) return;

        CreatePlantManager.Instance.OnCreatedPlantEvent += HandlePlantCreated;
        _plantCreatedSubscribed = true;
    }

    private void UnsubscribePlantCreated()
    {
        if (!_plantCreatedSubscribed) return;

        if (CreatePlantManager.Instance != null)
            CreatePlantManager.Instance.OnCreatedPlantEvent -= HandlePlantCreated;

        _plantCreatedSubscribed = false;
    }

    /// <summary>Đã trồng cây -> card đang chọn được ẩn đi, trả về pool.</summary>
    private void HandlePlantCreated()
    {
        if (!consumeSelectedOnPlanted) return;
        ConsumeSelectedCard();
    }

    private void HandlePlantAdded(BossPlantData plantData, int index)
    {
        SpawnCard(plantData);
    }

    private void HandlePlantRemoved(BossPlantData plantData, int index)
    {
        if (!syncRemovalFromConveyor) return;
        ConsumeCardAt(index, plantData);
    }

    private void SyncExistingPlants()
    {
        if (conveyorSystem == null) return;

        foreach (BossPlantData plantData in conveyorSystem.Bank)
            SpawnCard(plantData);
    }

    private void OnEnable()
    {
        if (!Application.isPlaying)
            Build();
    }

    private void OnValidate()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null && !Application.isPlaying)
                Build();
        };
#endif
    }

    // =========================================================
    // Build
    // =========================================================

    [ContextMenu("Rebuild")]
    public void Build()
    {
        if (atlasTexture == null || cutJson == null)
            return;

        _root = (RectTransform)transform;

        if (!TryGetSprite(frameId, out _frameSprite) ||
            !TryGetSprite(beltId, out _beltSprite))
        {
            Debug.LogError("[PvzConveyorBeltUI] Không tìm thấy sprite trong JSON.");
            return;
        }

        _frameSize = _frameSprite.rect.size;
        _beltSize = _beltSprite.rect.size;

        if (_root.rect.width < 1f || _root.rect.height < 1f)
            _root.sizeDelta = _frameSize;

        for (int i = _root.childCount - 1; i >= 0; i--)
        {
            Transform c = _root.GetChild(i);

            if (c.name == "BeltMask" ||
                c.name == "CardLayer" ||
                c.name == "CardLayerTop" ||
                c.name == "Frame" ||
                c.name == "FrameLeft")
            {
                if (Application.isPlaying)
                    Destroy(c.gameObject);
                else
                    DestroyImmediate(c.gameObject);
            }
        }

        // Card đang trên băng chuyền bị huỷ cùng layer -> dọn dữ liệu
        _cards.Clear();
        _queue.Clear();
        _info.Clear();
        _selected = null;

        var dead = new List<ButtonSelectPlant>();
        foreach (var kv in _buttonToCard)
            if (kv.Key == null) dead.Add(kv.Key);
        foreach (var k in dead) _buttonToCard.Remove(k);

        float areaMaxX = beltAreaWidth / _frameSize.x;

        // 1. Belt mask
        var maskGo = new GameObject("BeltMask", typeof(RectTransform), typeof(RectMask2D));
        maskGo.hideFlags = HideFlags.DontSave;

        _mask = (RectTransform)maskGo.transform;
        _mask.SetParent(_root, false);
        _mask.anchorMin = new Vector2(0f, 0f);
        _mask.anchorMax = new Vector2(areaMaxX, 1f);
        _mask.offsetMin = _mask.offsetMax = Vector2.zero;

        // 2. Card layer
        var layerGo = new GameObject("CardLayer", typeof(RectTransform), typeof(RectMask2D));
        layerGo.hideFlags = HideFlags.DontSave;

        _cardLayer = (RectTransform)layerGo.transform;
        _cardLayer.SetParent(_root, false);
        _cardLayer.anchorMin = new Vector2(0f, 0f);
        _cardLayer.anchorMax = new Vector2(areaMaxX, 1f);
        _cardLayer.offsetMin = _cardLayer.offsetMax = Vector2.zero;

        layerGo.GetComponent<RectMask2D>().enabled = clipCards;

        // 3. Frame right
        var frameGo = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frameGo.hideFlags = HideFlags.DontSave;

        var fr = (RectTransform)frameGo.transform;
        fr.SetParent(_root, false);
        fr.anchorMin = Vector2.zero;
        fr.anchorMax = Vector2.one;
        fr.offsetMin = fr.offsetMax = Vector2.zero;

        _frame = frameGo.GetComponent<Image>();
        _frame.sprite = _frameSprite;
        _frame.raycastTarget = false;

        // 4. Frame left (lật scale X)
        _frameLeft = null;

        if (mirrorLeftFrame)
        {
            var leftGo = new GameObject("FrameLeft", typeof(RectTransform), typeof(Image));
            leftGo.hideFlags = HideFlags.DontSave;

            var fl = (RectTransform)leftGo.transform;
            fl.SetParent(_root, false);
            fl.anchorMin = Vector2.zero;
            fl.anchorMax = Vector2.one;
            fl.offsetMin = fl.offsetMax = Vector2.zero;
            fl.localScale = new Vector3(-1f, 1f, 1f);

            _frameLeft = leftGo.GetComponent<Image>();
            _frameLeft.sprite = _frameSprite;
            _frameLeft.raycastTarget = false;
        }

        // 5. Top layer (card đã đi qua vạch switchToTopY, nằm trên 2 khung)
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

    // =========================================================
    // Update
    // =========================================================

    private void Update()
    {
        if (_mask == null)
        {
            if (atlasTexture && cutJson)
                Build();

            return;
        }

        float dt = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        if (!Application.isPlaying)
            dt = 0f;

        float target = _playing ? speed : 0f;

        if (easeTime > 0f)
        {
            float accel = Mathf.Max(Mathf.Abs(speed), 1f) / easeTime;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, target, accel * dt);
        }
        else
        {
            _currentSpeed = target;
        }

        _offset += _currentSpeed * dt;

        if (_offset > 1e6f || _offset < -1e6f)
            _offset %= _beltSize.y;

        Layout();

        if (Application.isPlaying)
        {
            TrySubscribePlantCreated();   // CreatePlantManager có thể khởi tạo sau
            UpdateCards(dt);
        }
    }

    // =========================================================
    // Belt layout
    // =========================================================

    private void Layout()
    {
        if (_mask == null || _beltSprite == null)
            return;

        Rect r = _mask.rect;

        if (r.width < 1f || r.height < 1f)
            return;

        _sy = r.height / _frameSize.y;

        float tileH = _beltSize.y * _sy;
        float tileW = r.width;

        if (_frame != null)
        {
            float rx = rightFrameOffset * (_root.rect.width / _frameSize.x);

            var fr = _frame.rectTransform;
            fr.offsetMin = new Vector2(rx, 0f);
            fr.offsetMax = new Vector2(rx, 0f);
        }

        if (_frameLeft != null)
        {
            float ox = leftFrameOffset * (_root.rect.width / _frameSize.x);

            var fl = _frameLeft.rectTransform;
            fl.offsetMin = new Vector2(ox, 0f);
            fl.offsetMax = new Vector2(ox, 0f);
        }

        int need = Mathf.CeilToInt(r.height / tileH) + 2;

        if (_tiles.Length != need)
            RebuildTiles(need);

        float o = Mathf.Repeat(_offset * _sy, tileH);

        for (int i = 0; i < _tiles.Length; i++)
        {
            var rt = _tiles[i].rectTransform;

            float top = -(i * tileH) + o;

            rt.anchoredPosition = new Vector2(0f, top);
            rt.sizeDelta = new Vector2(tileW, tileH + 1f);
        }
    }

    private void RebuildTiles(int count)
    {
        foreach (var t in _tiles)
        {
            if (!t) continue;

            if (Application.isPlaying)
                Destroy(t.gameObject);
            else
                DestroyImmediate(t.gameObject);
        }

        _tiles = new Image[count];

        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Tile" + i, typeof(RectTransform), typeof(Image));
            go.hideFlags = HideFlags.DontSave;

            var rt = (RectTransform)go.transform;
            rt.SetParent(_mask, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);

            var img = go.GetComponent<Image>();
            img.sprite = _beltSprite;
            img.raycastTarget = false;

            _tiles[i] = img;
        }
    }

    // =========================================================
    // Card
    // =========================================================

    private void UpdateCards(float dt)
    {
        if (_cardLayer == null || _cardLayer.rect.height < 1f)
            return;

        // Card bị destroy từ bên ngoài
        for (int i = _cards.Count - 1; i >= 0; i--)
        {
            if (_cards[i] == null)
                _cards.RemoveAt(i);
        }

        // Test auto spawn
        if (autoSpawnInterval > 0f && cardPrefab != null)
        {
            _autoTimer += dt;

            if (_autoTimer >= autoSpawnInterval)
            {
                _autoTimer = 0f;

                if (!IsFull)
                    SpawnCard(cardPrefab);
            }
        }

        // Nhả hàng đợi: cần còn chỗ + card trước đã đi đủ cardSpacing khỏi điểm spawn
        while (_queue.Count > 0)
        {
            int idx = _cards.Count;

            if (SlotY(idx) < 0f)
                break;

            if (idx > 0 &&
                _cards[idx - 1].anchoredPosition.y - CardSpawnY < cardSpacing)
                break;

            PendingCard pending = _queue[0];
            _queue.RemoveAt(0);

            CreateCard(pending);
        }

        // Di chuyển card lên slot của nó
        float step = Mathf.Max(0f, _currentSpeed) * _sy * cardSpeedMultiplier * dt;

        for (int i = 0; i < _cards.Count; i++)
        {
            var rt = _cards[i];

            if (rt == null) continue;

            float y = Mathf.MoveTowards(rt.anchoredPosition.y, SlotY(i), step);

            rt.anchoredPosition = new Vector2(cardXOffset, y);

            // Card đã đi qua vạch switchToTopY -> lên layer trên khung
            bool passed = y >= switchToTopY;

            RectTransform wantParent =
                (moveToTopLayer && passed && _topLayer != null)
                    ? _topLayer
                    : _cardLayer;

            if (rt.parent != wantParent)
                rt.SetParent(wantParent, false);
        }
    }

    /// <summary>Lấy card từ pool (hoặc tạo mới), setup dữ liệu và đặt ở điểm spawn.</summary>
    private void CreateCard(PendingCard pending)
    {
        if (pending == null || pending.prefab == null)
            return;

        RectTransform rt = Acquire(pending.prefab, out ButtonSelectPlant button);

        if (rt == null)
            return;

        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(cardXOffset, CardSpawnY);
        rt.localScale = Vector3.one;

        // Setup data cho ButtonSelectPlant
        if (pending.plantData != null)
        {
            if (pending.plantData.plantData == null)
            {
                Debug.LogError($"[PvzConveyorBeltUI] {pending.plantData.displayName} chưa có PlantData.");
            }
            else if (button != null)
            {
                button.SetPlantData(pending.plantData.plantData);
            }
        }

        // Luôn bắt đầu với border tắt
        if (button != null)
            button.ActiveSelectGUIPlant(false);

        _info[rt] = new CardInfo
        {
            prefab = pending.prefab,
            button = button,
            data = pending.plantData
        };

        _cards.Add(rt);

        OnCardSpawned?.Invoke(rt);
    }

    // =========================================================
    // Chọn card (copy logic từ LogicSelectPlantUI)
    // =========================================================

    private void OnCardButtonChosen(ButtonSelectPlant button, PlantData plantData)
    {
        if (button == null) return;

        // Chỉ xử lý card đang nằm trên băng chuyền
        if (!_buttonToCard.TryGetValue(button, out RectTransform card) || !_info.ContainsKey(card))
            return;

        if (_selected == null)
        {
            _selected = button;
            button.ActiveSelectGUIPlant(true);
        }
        else if (_selected == button)
        {
            // Bấm lại chính nó -> bỏ chọn
            _selected = null;
            button.ActiveSelectGUIPlant(false);
        }
        else
        {
            // Chọn card khác -> ẩn border cái cũ, hiện border cái mới
            _selected.ActiveSelectGUIPlant(false);
            _selected = button;
            _selected.ActiveSelectGUIPlant(true);
        }

        OnCardSelectionChanged?.Invoke(_selected);
    }

    // =========================================================
    // Object pool
    // =========================================================

    private RectTransform PoolRoot
    {
        get
        {
            if (_poolRoot == null)
            {
                var go = new GameObject("CardPool", typeof(RectTransform));
                go.hideFlags = HideFlags.DontSave;
                _poolRoot = (RectTransform)go.transform;
                _poolRoot.SetParent(_root, false);
            }

            return _poolRoot;
        }
    }

    private Stack<RectTransform> GetPool(GameObject prefab)
    {
        if (!_pool.TryGetValue(prefab, out var stack))
        {
            stack = new Stack<RectTransform>();
            _pool[prefab] = stack;
        }

        return stack;
    }

    private RectTransform Acquire(GameObject prefab, out ButtonSelectPlant button)
    {
        Stack<RectTransform> stack = GetPool(prefab);

        while (stack.Count > 0)
        {
            RectTransform pooled = stack.Pop();

            if (pooled == null) continue;   // bị destroy từ ngoài

            pooled.SetParent(_cardLayer, false);
            pooled.gameObject.SetActive(true);

            button = FindButton(pooled);
            return pooled;
        }

        return CreateNewInstance(prefab, _cardLayer, out button);
    }

    private RectTransform CreateNewInstance(GameObject prefab, Transform parent, out ButtonSelectPlant button)
    {
        GameObject go = Instantiate(prefab, parent, false);
        RectTransform rt = go.transform as RectTransform;

        if (rt == null)
        {
            Debug.LogError("[PvzConveyorBeltUI] Prefab card phải có RectTransform.");
            Destroy(go);
            button = null;
            return null;
        }

        button = FindButton(rt);

        if (button == null)
        {
            Debug.LogError("[PvzConveyorBeltUI] Không tìm thấy ButtonSelectPlant trong prefab card.");
        }
        else
        {
            // Đăng ký 1 lần cho cả vòng đời instance (pool không destroy nên không cần đăng ký lại)
            button.OnChoosePlantEvent += OnCardButtonChosen;
            _buttonToCard[button] = rt;
        }

        return rt;
    }

    private ButtonSelectPlant FindButton(RectTransform card)
    {
        // Ưu tiên Child(0) giống setup cũ, sau đó tìm toàn bộ con cháu
        if (card.childCount > 0)
        {
            var b = card.GetChild(0).GetComponent<ButtonSelectPlant>();
            if (b != null) return b;
        }

        return card.GetComponentInChildren<ButtonSelectPlant>(true);
    }

    /// <summary>Ẩn card, tắt border, bỏ chọn nếu đang chọn, rồi trả về pool.</summary>
    private void Recycle(RectTransform card)
    {
        if (card == null) return;

        if (!_info.TryGetValue(card, out CardInfo info))
        {
            // Không thuộc hệ thống pool -> huỷ luôn
            Destroy(card.gameObject);
            return;
        }

        _info.Remove(card);

        if (info.button != null)
        {
            bool wasSelected = _selected == info.button;

            info.button.ActiveSelectGUIPlant(false);

            if (wasSelected)
            {
                _selected = null;

                // Card bị ẩn -> CreatePlantManager không được giữ lựa chọn cũ
                if (CreatePlantManager.Instance != null)
                    CreatePlantManager.Instance.ClearPlantSelection(info.button);

                OnCardSelectionChanged?.Invoke(null);
            }
        }

        card.gameObject.SetActive(false);
        card.SetParent(PoolRoot, false);

        GetPool(info.prefab).Push(card);
    }

    /// <summary>Tạo sẵn count card ẩn trong pool cho cardPrefab.</summary>
    public void Prewarm(int count)
    {
        if (count <= 0 || cardPrefab == null || _cardLayer == null) return;

        Stack<RectTransform> stack = GetPool(cardPrefab);

        for (int i = 0; i < count; i++)
        {
            RectTransform rt = CreateNewInstance(cardPrefab, PoolRoot, out ButtonSelectPlant button);

            if (rt == null) break;

            if (button != null)
                button.ActiveSelectGUIPlant(false);

            rt.gameObject.SetActive(false);
            stack.Push(rt);
        }
    }

    // =========================================================
    // Gizmos
    // =========================================================

    private void OnDrawGizmos()
    {
        if (!drawGizmos || _cardLayer == null)
            return;

        Rect r = _cardLayer.rect;

        DrawLine(r, r.yMin + (r.height - topOffset), Color.green);
        DrawLine(r, r.yMin - spawnOffset, Color.red);

        if (moveToTopLayer)
            DrawLine(r, r.yMin + switchToTopY, Color.cyan);

        Color slotColor = new Color(1f, 1f, 0f, 0.35f);

        for (int i = 1; i < 12; i++)
        {
            float y = r.yMin + (r.height - topOffset) - i * cardSpacing;

            if (y < r.yMin)
                break;

            DrawLine(r, y, slotColor);
        }
    }

    private void DrawLine(Rect r, float localY, Color c)
    {
        Gizmos.color = c;

        Vector3 a = _cardLayer.TransformPoint(new Vector3(r.xMin, localY, 0f));
        Vector3 b = _cardLayer.TransformPoint(new Vector3(r.xMax, localY, 0f));

        Gizmos.DrawLine(a, b);
    }

    // =========================================================
    // Atlas
    // =========================================================

    private bool TryGetSprite(string id, out Sprite sprite)
    {
        sprite = null;

        var data = JsonUtility.FromJson<CutFile>(cutJson.text.TrimStart('\uFEFF'));

        if (data == null || data.resources == null)
            return false;

        foreach (var r in data.resources)
        {
            if (r.attributes == null || string.IsNullOrEmpty(r.attributes.id))
                continue;

            string name = r.attributes.id;

            int bar = name.IndexOf('|');

            if (bar >= 0)
                name = name.Substring(0, bar);

            if (!string.Equals(name, id, StringComparison.OrdinalIgnoreCase))
                continue;

            if (r.atlasRect == null || r.atlasRect.width <= 0)
                continue;

            var rect = new Rect(
                r.atlasRect.x,
                atlasTexture.height - r.atlasRect.y - r.atlasRect.height,
                r.atlasRect.width,
                r.atlasRect.height
            );

            sprite = Sprite.Create(atlasTexture, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.DontSave;

            return true;
        }

        return false;
    }
}