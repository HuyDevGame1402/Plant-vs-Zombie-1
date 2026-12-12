using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Hình ảnh đạn Snow Pea:
/// - Dùng sprite đạn và sprite vỡ riêng của đạn băng.
/// - Hoa băng lấy từ SnowTrailPool (dùng chung, không Destroy liên tục).
/// - Atlas JSON và sprite chỉ tạo một lần, mọi viên đạn dùng chung.
/// </summary>
public class SnowPeaBulletSprite : MonoBehaviour, IBulletVisual
{
    [Header("Atlas")]
    [SerializeField] private Texture2D atlasTexture;
    [SerializeField] private TextAsset atlasJson;

    [Header("Render")]
    [SerializeField] private float pixelsPerUnit = 100f;
    [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int baseOrderInLayer = 0;

    [Header("Flying")]
    [SerializeField] private float originalScale = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float maxAlpha = 1f;

    [Header("Shadow")]
    [SerializeField] private Vector2 shadowOffset = new Vector2(0f, -0.3f);
    [SerializeField] private Vector2 shadow2ExtraOffset = Vector2.zero;

    [Header("Splat")]
    [SerializeField] private float beginScale = 0.5f;
    [SerializeField] private float splatEndScale = 1.5f;
    [Range(0f, 1f)]
    [SerializeField] private float splatEndAlpha = 0f;
    [Min(0.01f)]
    [SerializeField] private float splatDuration = 0.25f;
    [SerializeField] private Vector2 splatOffset = Vector2.zero;

    [Header("Ice Trail")]
    [Tooltip("Thời gian giữa hai lần tạo hoa băng.")]
    [Min(0.01f)]
    [SerializeField] private float trailSpawnInterval = 0.075f;

    [Tooltip("Thời gian một hoa băng tồn tại trước khi biến mất.")]
    [Min(0.01f)]
    [SerializeField] private float trailParticleLifetime = 0.5f;

    [Tooltip("Vị trí lùi về phía sau đầu đạn.")]
    [Min(0f)]
    [SerializeField] private float trailBackOffset = 0.18f;

    [Tooltip("Độ lệch ngẫu nhiên quanh đường bay.")]
    [SerializeField] private Vector2 trailRandomOffset = new Vector2(0.045f, 0.045f);

    [Tooltip("Scale ngẫu nhiên của từng hoa băng.")]
    [SerializeField] private Vector2 trailScaleRange = new Vector2(0.45f, 0.8f);

    [Tooltip("Tỉ lệ dùng sprite hoa tuyết. Phần còn lại dùng snowpea particles.")]
    [Range(0f, 1f)]
    [SerializeField] private float snowflakeSpriteChance = 0.5f;

    [Tooltip("Hướng bay mặc định nếu chưa xác định được vận tốc.")]
    [SerializeField] private Vector2 defaultFlightDirection = Vector2.right;

    [Tooltip("Order của hoa băng. Nên thấp hơn đạn.")]
    [SerializeField] private int trailSortingOrderOffset = -1;

    public event Action OnSplatCompleted;

    private const string ID_SNOW_PEA = "IMAGE_PROJECTILESNOWPEA|960";
    private const string ID_SHADOWS = "IMAGE_PEA_SHADOWS|960";
    private const string ID_SNOW_PEA_SPLATS = "IMAGE_SNOWPEA_SPLATS|960";
    private const string ID_SNOWFLAKES = "IMAGE_SNOWFLAKES|960";
    private const string ID_SNOW_PEA_PARTICLES = "IMAGE_SNOWPEA_PARTICLES|960";

    // Cache dùng chung cho mọi viên đạn
    private static AtlasRoot cachedRoot;
    private static readonly Dictionary<string, Sprite[]> spriteCache =
        new Dictionary<string, Sprite[]>();

    private SpriteRenderer peaSR;
    private SpriteRenderer shadowSR1;
    private SpriteRenderer shadowSR2;
    private SpriteRenderer splatSR;

    private Sprite peaSprite;
    private Sprite[] shadowSprites;
    private Sprite[] splatSprites;
    private Sprite[] snowflakeSprites;
    private Sprite[] snowPeaParticleSprites;

    private Coroutine splatRoutine;
    private Vector3 splatWorldPos;

    private Vector3 previousWorldPosition;
    private Vector2 currentFlightDirection;
    private float trailTimer;
    private bool visualsReady;

    [SerializeField] private bool enableIceTrail = true;

    [Serializable]
    private class AtlasRoot
    {
        public Res[] resources;
    }

    [Serializable]
    private class Res
    {
        public Attr attributes;
    }

    [Serializable]
    private class Attr
    {
        public string id;
        public string ax;
        public string ay;
        public string aw;
        public string ah;
        public string cols;
    }

    private void Awake()
    {
        if (atlasTexture == null || atlasJson == null)
        {
            Debug.LogError("[SnowPeaBulletSprite] Chưa gán Atlas Texture hoặc Atlas JSON!", this);
            enabled = false;
            return;
        }

        if (!BuildSprites())
        {
            enabled = false;
            return;
        }

        BuildRenderers();
        visualsReady = true;
        ResetVisual();
    }

    private void OnEnable()
    {
        EnableIceTrail();

        if (!visualsReady || peaSR == null)
            return;

        Fire();
    }

    // Tắt hiệu ứng hoa băng
    public void DisableIceTrail()
    {
        enableIceTrail = false;
    }

    // Bật lại hiệu ứng hoa băng
    public void EnableIceTrail()
    {
        enableIceTrail = true;
    }

    private void OnDisable()
    {
        StopSplatRoutine();
        // Hoa băng do SnowTrailPool quản lý nên vẫn mờ dần bình thường.
    }

    private void Update()
    {
        if (!visualsReady || splatRoutine != null || !enableIceTrail)
            return;

        UpdateFlightTrail();
    }

    // ---------------------------------------------------------------------
    // ATLAS
    // ---------------------------------------------------------------------

    private bool BuildSprites()
    {
        atlasTexture.filterMode = FilterMode.Bilinear;

        if (cachedRoot == null)
        {
            string json = atlasJson.text;
            int firstBrace = json.IndexOf('{');

            if (firstBrace > 0)
                json = json.Substring(firstBrace);

            cachedRoot = JsonUtility.FromJson<AtlasRoot>(json);
        }

        AtlasRoot root = cachedRoot;

        if (root == null || root.resources == null)
        {
            Debug.LogError("[SnowPeaBulletSprite] Không đọc được Atlas JSON!", this);
            return false;
        }

        float atlasScale = 1f;

        foreach (Res resource in root.resources)
        {
            if (resource.attributes == null || resource.attributes.id == null)
                continue;

            if (resource.attributes.id.StartsWith("ATLASIMAGE"))
            {
                float atlasWidth = ParseF(resource.attributes.aw);
                if (atlasWidth > 0f)
                    atlasScale = atlasTexture.width / atlasWidth;
                break;
            }
        }

        Sprite[] peaFrames = CutFrames(root, ID_SNOW_PEA, atlasScale);
        peaSprite = peaFrames != null ? peaFrames[0] : null;
        shadowSprites = CutFrames(root, ID_SHADOWS, atlasScale);
        splatSprites = CutFrames(root, ID_SNOW_PEA_SPLATS, atlasScale);
        snowflakeSprites = CutFrames(root, ID_SNOWFLAKES, atlasScale);
        snowPeaParticleSprites = CutFrames(root, ID_SNOW_PEA_PARTICLES, atlasScale);

        if (peaSprite == null || shadowSprites == null)
        {
            Debug.LogError("[SnowPeaBulletSprite] Thiếu sprite đạn băng hoặc bóng đạn trong Atlas!", this);
            return false;
        }

        if (splatSprites == null)
        {
            Debug.LogError("[SnowPeaBulletSprite] Không tìm thấy IMAGE_SNOWPEA_SPLATS trong Atlas!", this);
            return false;
        }

        if (snowflakeSprites == null && snowPeaParticleSprites == null)
        {
            Debug.LogWarning("[SnowPeaBulletSprite] Không tìm thấy sprite trail băng. Đạn vẫn hoạt động nhưng không có hoa băng.", this);
        }

        return true;
    }

    private Sprite[] CutFrames(AtlasRoot root, string id, float scale)
    {
        if (spriteCache.TryGetValue(id, out Sprite[] cached))
            return cached;

        foreach (Res resource in root.resources)
        {
            Attr a = resource.attributes;
            if (a == null || a.id != id)
                continue;

            int ax = ParseI(a.ax);
            int ay = ParseI(a.ay);
            int aw = ParseI(a.aw);
            int ah = ParseI(a.ah);
            int cols = Mathf.Max(1, ParseI(a.cols));

            float frameWidth = aw / (float)cols;
            Sprite[] result = new Sprite[cols];

            for (int i = 0; i < cols; i++)
            {
                float x = (ax + frameWidth * i) * scale;
                float width = frameWidth * scale;
                float height = ah * scale;
                float y = atlasTexture.height - (ay * scale) - height;

                result[i] = Sprite.Create(
                    atlasTexture,
                    new Rect(x, y, width, height),
                    new Vector2(0.5f, 0.5f),
                    pixelsPerUnit
                );

                result[i].name = id + "_" + i;
            }

            spriteCache[id] = result;
            return result;
        }

        return null;
    }

    private static int ParseI(string value)
    {
        return int.TryParse(value, out int result) ? result : 0;
    }

    private static float ParseF(string value)
    {
        return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float result)
            ? result
            : 0f;
    }

    // ---------------------------------------------------------------------
    // RENDERERS
    // ---------------------------------------------------------------------

    private void BuildRenderers()
    {
        shadowSR1 = CreateSR("Shadow1", shadowSprites[0], baseOrderInLayer);
        shadowSR2 = CreateSR(
            "Shadow2",
            shadowSprites[Mathf.Min(1, shadowSprites.Length - 1)],
            baseOrderInLayer
        );

        shadowSR1.transform.localPosition = shadowOffset;
        shadowSR2.transform.localPosition = shadowOffset + shadow2ExtraOffset;

        peaSR = CreateSR("SnowPea", peaSprite, baseOrderInLayer + 1);
        splatSR = CreateSR("SnowPeaSplat", splatSprites[0], baseOrderInLayer + 2);
        splatSR.gameObject.SetActive(false);
    }

    private SpriteRenderer CreateSR(string objectName, Sprite sprite, int order)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(transform, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayerName;
        sr.sortingOrder = order;
        return sr;
    }

    // ---------------------------------------------------------------------
    // FIRE / FLIGHT
    // ---------------------------------------------------------------------

    public void Fire()
    {
        ResetVisual();
    }

    /// <summary>
    /// Có thể gọi từ BulletMovement nếu đã biết hướng bay.
    /// Không bắt buộc vì script tự suy ra hướng từ chuyển động.
    /// </summary>
    public void SetFlightDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.001f)
            currentFlightDirection = direction.normalized;
    }

    private void UpdateFlightTrail()
    {
        Vector3 currentPosition = transform.position;
        Vector2 movement = currentPosition - previousWorldPosition;

        if (movement.sqrMagnitude > 0.000001f)
            currentFlightDirection = movement.normalized;

        previousWorldPosition = currentPosition;

        if (snowflakeSprites == null && snowPeaParticleSprites == null)
            return;

        trailTimer += Time.deltaTime;

        float interval = Mathf.Max(0.01f, trailSpawnInterval);

        while (trailTimer >= interval)
        {
            trailTimer -= interval;
            SpawnIceTrailParticle(currentPosition);
        }
    }

    private void SpawnIceTrailParticle(Vector3 bulletWorldPosition)
    {
        Vector2 direction = currentFlightDirection.sqrMagnitude > 0.001f
            ? currentFlightDirection.normalized
            : Vector2.right;

        Vector2 perpendicular = new Vector2(-direction.y, direction.x);

        Vector2 randomOffset =
            perpendicular * UnityEngine.Random.Range(-trailRandomOffset.y, trailRandomOffset.y) +
            direction * UnityEngine.Random.Range(-trailRandomOffset.x, trailRandomOffset.x);

        Vector3 spawnPosition =
            bulletWorldPosition -
            (Vector3)(direction * trailBackOffset) +
            (Vector3)randomOffset;

        float scale = UnityEngine.Random.Range(trailScaleRange.x, trailScaleRange.y);

        SnowTrailPool.Spawn(
            GetRandomTrailSprite(),
            spawnPosition,
            scale,
            trailParticleLifetime,
            maxAlpha,
            sortingLayerName,
            baseOrderInLayer + trailSortingOrderOffset
        );
    }

    private Sprite GetRandomTrailSprite()
    {
        Sprite[] source;

        if (snowflakeSprites == null)
            source = snowPeaParticleSprites;
        else if (snowPeaParticleSprites == null)
            source = snowflakeSprites;
        else
            source = UnityEngine.Random.value < snowflakeSpriteChance
                ? snowflakeSprites
                : snowPeaParticleSprites;

        return source[UnityEngine.Random.Range(0, source.Length)];
    }

    // ---------------------------------------------------------------------
    // SPLAT
    // ---------------------------------------------------------------------

    public void Splat()
    {
        if (peaSR == null)
            return;

        Splat(peaSR.transform.position);
    }

    public void Splat(Vector3 worldPosition)
    {
        if (peaSR == null || splatRoutine != null)
            return;

        splatWorldPos = new Vector3(
            worldPosition.x + splatOffset.x,
            worldPosition.y + splatOffset.y,
            worldPosition.z
        );

        peaSR.gameObject.SetActive(false);
        shadowSR1.gameObject.SetActive(false);
        shadowSR2.gameObject.SetActive(false);

        splatSR.sprite = splatSprites[UnityEngine.Random.Range(0, splatSprites.Length)];
        splatSR.transform.position = splatWorldPos;
        splatSR.gameObject.SetActive(true);

        splatRoutine = StartCoroutine(SplatRoutine());
    }

    private IEnumerator SplatRoutine()
    {
        float duration = Mathf.Max(0.01f, splatDuration);
        float t = 0f;

        splatSR.transform.localScale = Vector3.one * beginScale;
        SetAlpha(splatSR, maxAlpha);

        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);

            splatSR.transform.position = splatWorldPos;
            splatSR.transform.localScale = Vector3.one * Mathf.Lerp(beginScale, splatEndScale, k);
            SetAlpha(splatSR, Mathf.Lerp(maxAlpha, splatEndAlpha, k));

            yield return null;
        }

        splatRoutine = null;
        OnSplatCompleted?.Invoke();
    }

    // ---------------------------------------------------------------------
    // RESET
    // ---------------------------------------------------------------------

    public void ResetVisual()
    {
        if (peaSR == null)
            return;

        StopSplatRoutine();
        ApplyFlyingVisual();

        previousWorldPosition = transform.position;
        currentFlightDirection = defaultFlightDirection.sqrMagnitude > 0.001f
            ? defaultFlightDirection.normalized
            : Vector2.right;
        trailTimer = 0f;
    }

    private void ApplyFlyingVisual()
    {
        peaSR.sprite = peaSprite;

        peaSR.gameObject.SetActive(true);
        shadowSR1.gameObject.SetActive(true);
        shadowSR2.gameObject.SetActive(true);
        splatSR.gameObject.SetActive(false);

        splatSR.transform.localPosition = Vector3.zero;

        peaSR.transform.localScale = Vector3.one * originalScale;
        shadowSR1.transform.localScale = Vector3.one * originalScale;
        shadowSR2.transform.localScale = Vector3.one * originalScale;
        splatSR.transform.localScale = Vector3.one * beginScale;

        SetAlpha(peaSR, maxAlpha);
        SetAlpha(shadowSR1, maxAlpha);
        SetAlpha(shadowSR2, maxAlpha);
        SetAlpha(splatSR, maxAlpha);
    }

    private void StopSplatRoutine()
    {
        if (splatRoutine == null)
            return;

        StopCoroutine(splatRoutine);
        splatRoutine = null;
    }

    private static void SetAlpha(SpriteRenderer sr, float alpha)
    {
        if (sr == null)
            return;

        Color color = sr.color;
        color.a = alpha;
        sr.color = color;
    }
}