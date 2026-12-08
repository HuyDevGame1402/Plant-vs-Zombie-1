using System.Collections;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class GridShovelManager : MonoBehaviour
{
    [Header("Quản lý cây")]
    [SerializeField] private CreatePlantManager createPlantManager;

    [Header("Kích thước lưới")]
    [Min(1)] public int rows = 6;
    [Min(1)] public int columns = 6;
    public Vector2 cellSize = new Vector2(1.2f, 1.4f);
    public Vector2 gridOffset = Vector2.zero;

    [Header("Xẻng")]
    public Transform shovel;
    public Vector2 shovelOffset = Vector2.zero;
    public bool hideSystemCursor = true;

    [Header("Ánh sáng khi đào")]
    [Min(0f)] public float flashDuration = 0.15f;
    public Color cellColor = new Color(1f, 1f, 1f, 0.35f);
    public Color lineColor = new Color(1f, 1f, 1f, 0.18f);
    public int highlightSortingOrder = 5;
    public string sortingLayerName = "Default";

    [Header("Debug")]
    public bool drawGizmos = true;
    public Color gizmoColor = new Color(1f, 1f, 0f, 0.8f);

    private Camera cam;
    private SpriteRenderer rowHL, colHL, cellHL;
    private Coroutine flashRoutine;
    private bool digAllowed;
    private bool shovelWasActive;

    private Vector2 GridOrigin => (Vector2)transform.position + gridOffset;

    private void Awake()
    {
        cam = Camera.main;
        CreateHighlights();
        HideShovel();
    }

    private void OnDestroy()
    {
        if (hideSystemCursor) Cursor.visible = true;
    }

    // Bật / tắt quyền đào (SetupMiniBossDay5 gọi)
    public void SetDigAllowed(bool allowed)
    {
        digAllowed = allowed;
        if (!allowed) HideShovel();
    }

    // Gắn vào On Click của nút xẻng
    public void PickUpShovel()
    {
        if (!digAllowed || shovel == null) return;

        shovel.gameObject.SetActive(true);
        if (hideSystemCursor) Cursor.visible = false;
        MoveShovel(GetMouseWorld());
    }

    private void HideShovel()
    {
        if (shovel != null) shovel.gameObject.SetActive(false);
        if (hideSystemCursor) Cursor.visible = true;
        shovelWasActive = false;
    }

    private void Update()
    {
        if (!digAllowed || shovel == null || !shovel.gameObject.activeInHierarchy)
        {
            shovelWasActive = false;
            return;
        }

        Vector3 mouseWorld = GetMouseWorld();
        MoveShovel(mouseWorld);

        // Bỏ qua frame vừa cầm xẻng, tránh đào nhầm ngay lập tức
        if (!shovelWasActive)
        {
            shovelWasActive = true;
            return;
        }

        if (WasClickedThisFrame() && TryGetCell(mouseWorld, out int row, out int col))
            Dig(row, col);
    }

    private void Dig(int row, int col)
    {
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(Flash(row, col));

        // Tìm LawnCell nằm trong ô vừa click (theo vị trí thật)
        foreach (LawnCell cell in FindObjectsByType<LawnCell>(FindObjectsSortMode.None))
        {
            if (TryGetCell(cell.PlantPosition, out int r, out int c) && r == row && c == col)
            {
                createPlantManager.RemovePlant(cell.row, cell.column);
                break;
            }
        }

        HideShovel(); // có cây hay không đều cất xẻng
    }

    public bool TryGetCell(Vector3 worldPos, out int row, out int col)
    {
        Vector2 o = GridOrigin;
        col = Mathf.FloorToInt((worldPos.x - o.x) / cellSize.x);
        row = Mathf.FloorToInt((o.y - worldPos.y) / cellSize.y);
        return row >= 0 && row < rows && col >= 0 && col < columns;
    }

    private void MoveShovel(Vector3 mouseWorld)
    {
        Vector3 target = mouseWorld + (Vector3)shovelOffset;

        Canvas canvas = shovel.GetComponentInParent<Canvas>();
        if (canvas == null) // xẻng là SpriteRenderer
        {
            target.z = shovel.position.z;
            shovel.position = target;
            return;
        }

        // xẻng là UI
        Camera uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        Vector2 screenPos = cam.WorldToScreenPoint(target);

        if (RectTransformUtility.ScreenPointToWorldPointInRectangle(
                (RectTransform)canvas.transform, screenPos, uiCam, out Vector3 uiPos))
            shovel.position = uiPos;
    }

    private IEnumerator Flash(int row, int col)
    {
        Vector2 o = GridOrigin;
        float z = transform.position.z;
        float w = columns * cellSize.x;
        float h = rows * cellSize.y;
        float x = o.x + (col + 0.5f) * cellSize.x;
        float y = o.y - (row + 0.5f) * cellSize.y;

        rowHL.transform.position = new Vector3(o.x + w * 0.5f, y, z);
        rowHL.transform.localScale = new Vector3(w, cellSize.y, 1f);
        colHL.transform.position = new Vector3(x, o.y - h * 0.5f, z);
        colHL.transform.localScale = new Vector3(cellSize.x, h, 1f);
        cellHL.transform.position = new Vector3(x, y, z);
        cellHL.transform.localScale = new Vector3(cellSize.x, cellSize.y, 1f);

        rowHL.color = lineColor;
        colHL.color = lineColor;
        cellHL.color = cellColor;

        SetHighlightsActive(true);
        yield return new WaitForSecondsRealtime(flashDuration);
        SetHighlightsActive(false);
        flashRoutine = null;
        gameObject.SetActive(false);
    }

    private void CreateHighlights()
    {
        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        rowHL = MakeHighlight("Highlight_Row", sprite, highlightSortingOrder);
        colHL = MakeHighlight("Highlight_Col", sprite, highlightSortingOrder);
        cellHL = MakeHighlight("Highlight_Cell", sprite, highlightSortingOrder + 1);
    }

    private SpriteRenderer MakeHighlight(string objName, Sprite sprite, int order)
    {
        var go = new GameObject(objName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayerName;
        sr.sortingOrder = order;
        sr.enabled = false;
        return sr;
    }

    private void SetHighlightsActive(bool active)
    {
        rowHL.enabled = active;
        colHL.enabled = active;
        cellHL.enabled = active;
    }

    private Vector3 GetMouseWorld()
    {
        if (cam == null) cam = Camera.main;
#if ENABLE_INPUT_SYSTEM
        Vector2 sp = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        Vector2 sp = Input.mousePosition;
#endif
        Vector3 w = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, Mathf.Abs(cam.transform.position.z)));
        w.z = 0f;
        return w;
    }

    private bool WasClickedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private void OnDrawGizmos()
    {
        if (!drawGizmos) return;
        Gizmos.color = gizmoColor;
        Vector2 o = GridOrigin;
        float w = columns * cellSize.x;
        float h = rows * cellSize.y;

        for (int r = 0; r <= rows; r++)
        {
            float y = o.y - r * cellSize.y;
            Gizmos.DrawLine(new Vector3(o.x, y, 0), new Vector3(o.x + w, y, 0));
        }
        for (int c = 0; c <= columns; c++)
        {
            float x = o.x + c * cellSize.x;
            Gizmos.DrawLine(new Vector3(x, o.y, 0), new Vector3(x, o.y - h, 0));
        }
    }
}