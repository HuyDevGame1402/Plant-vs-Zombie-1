using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// Hình ảnh đạn Puff-shroom (bào tử tím):
/// - Đạn: IMAGE_PUFFSHROOM_PUFF1 (viên tím).
/// - Hạt bong bóng bay phía sau: IMAGE_PUFFSHROOM_PUFF2 (bóng tím nhỏ), spawn qua SnowTrailPool (dùng chung, không Destroy liên tục).
/// - Đạn vỡ: bắn ra 3-5 bong bóng tím nhỏ tỏa ngẫu nhiên rồi mờ dần (dùng lại sprite PUFF2).
/// - Atlas JSON và sprite chỉ tạo một lần, mọi viên đạn dùng chung.
/// </summary>
public class PuffShroomBulletSprite : MonoBehaviour, IBulletVisual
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

    [Header("Shadow (Puff-shroom gốc không có bóng, mặc định tắt)")]
    [SerializeField] private bool useShadow = false;
    [SerializeField] private Vector2 shadowOffset = new Vector2(0f, -0.3f);

    [Header("Splat (bong bóng tỏa ra khi va chạm)")]
    [Tooltip("Số bong bóng tối thiểu / tối đa mỗi lần vỡ.")]
    [SerializeField] private Vector2Int burstCountRange = new Vector2Int(3, 5);

    [Tooltip("Thời gian hiệu ứng, hết thời gian này bong bóng biến mất.")]
    [Min(0.05f)]
    [SerializeField] private float splatDuration = 0.5f;

    [Tooltip("Tốc độ bay ban đầu (unit/giây) ngẫu nhiên trong khoảng này.")]
    [SerializeField] private Vector2 burstSpeedRange = new Vector2(0.6f, 1.4f);

    [Tooltip("Scale ban đầu ngẫu nhiên của từng bong bóng.")]
    [SerializeField] private Vector2 burstScaleRange = new Vector2(0.5f, 0.9f);

    [Tooltip("Scale lúc kết thúc, tính theo tỉ lệ scale ban đầu (1 = không co lại).")]
    [Range(0f, 1.5f)]
    [SerializeField] private float burstEndScaleRatio = 0.5f;

    [Tooltip("Lực kéo xuống (âm = rơi xuống, dương = bay lên). 0 = không có.")]
    [SerializeField] private float burstGravity = 0f;

    [Tooltip("Phần đầu animation giữ nguyên độ đậm, sau đó mới mờ dần.")]
    [Range(0f, 1f)]
    [SerializeField] private float burstFadeStart = 0.35f;

    [SerializeField] private Vector2 splatOffset = Vector2.zero;

    [Header("Bubble Trail")]
    [Tooltip("Thời gian giữa hai lần tạo hạt bong bóng.")]
    [Min(0.01f)]
    [SerializeField] private float trailSpawnInterval = 0.06f;

    [Tooltip("Thời gian một hạt tồn tại trước khi biến mất.")]
    [Min(0.01f)]
    [SerializeField] private float trailParticleLifetime = 0.45f;

    [Tooltip("Vị trí lùi về phía sau đầu đạn.")]
    [Min(0f)]
    [SerializeField] private float trailBackOffset = 0.15f;

    [Tooltip("Độ lệch ngẫu nhiên quanh đường bay (x: dọc hướng bay, y: vuông góc).")]
    [SerializeField] private Vector2 trailRandomOffset = new Vector2(0.04f, 0.06f);

    [Tooltip("Scale ngẫu nhiên của từng hạt.")]
    [SerializeField] private Vector2 trailScaleRange = new Vector2(0.4f, 0.8f);

    [Tooltip("Hướng bay mặc định nếu chưa xác định được vận tốc.")]
    [SerializeField] private Vector2 defaultFlightDirection = Vector2.right;

    [Tooltip("Order của hạt. Nên thấp hơn đạn.")]
    [SerializeField] private int trailSortingOrderOffset = -1;

    [SerializeField] private bool enableTrail = true;

    public event Action OnSplatCompleted;

    private const string ID_PUFF_BULLET = "IMAGE_PUFFSHROOM_PUFF1|960";
    private const string ID_PUFF_BUBBLE = "IMAGE_PUFFSHROOM_PUFF2|960";
    private const string ID_SHADOWS = "IMAGE_PEA_SHADOWS|960";

    // Cache dùng chung cho mọi viên đạn
    private static AtlasRoot cachedRoot;
    private static readonly Dictionary<string, Sprite[]> spriteCache =
        new Dictionary<string, Sprite[]>();

    private SpriteRenderer bulletSR;
    private SpriteRenderer shadowSR;
    private const int MaxBurstParticles = 8;
    private SpriteRenderer[] burstSR;
    private Vector2[] burstVelocity;
    private float[] burstStartScale;

    private Sprite bulletSprite;
    private Sprite bubbleSprite;
    private Sprite[] shadowSprites;

    private Coroutine splatRoutine;
    private Vector3 splatWorldPos;
    private int activeBurstCount;

    private Vector3 previousWorldPosition;
    private Vector2 currentFlightDirection;
    private float trailTimer;
    private bool visualsReady;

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
            Debug.LogError("[PuffShroomBulletSprite] Chưa gán Atlas Texture hoặc Atlas JSON!", this);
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
        EnableTrail();

        if (!visualsReady || bulletSR == null)
            return;

        Fire();
    }

    // Tắt hiệu ứng hạt bong bóng
    public void DisableTrail()
    {
        enableTrail = false;
    }

    // Bật lại hiệu ứng hạt bong bóng
    public void EnableTrail()
    {
        enableTrail = true;
    }

    private void OnDisable()
    {
        StopSplatRoutine();
        // Hạt do SnowTrailPool quản lý nên vẫn mờ dần bình thường.
    }

    private void Update()
    {
        if (!visualsReady || splatRoutine != null || !enableTrail)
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
            Debug.LogError("[PuffShroomBulletSprite] Không đọc được Atlas JSON!", this);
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

        Sprite[] bulletFrames = CutFrames(root, ID_PUFF_BULLET, atlasScale);
        bulletSprite = bulletFrames != null ? bulletFrames[0] : null;

        Sprite[] bubbleFrames = CutFrames(root, ID_PUFF_BUBBLE, atlasScale);
        bubbleSprite = bubbleFrames != null ? bubbleFrames[0] : null;

        if (useShadow)
            shadowSprites = CutFrames(root, ID_SHADOWS, atlasScale);

        if (bulletSprite == null)
        {
            Debug.LogError("[PuffShroomBulletSprite] Không tìm thấy IMAGE_PUFFSHROOM_PUFF1 trong Atlas!", this);
            return false;
        }

        if (bubbleSprite == null)
        {
            Debug.LogError("[PuffShroomBulletSprite] Không tìm thấy IMAGE_PUFFSHROOM_PUFF2 (cần cho hiệu ứng vỡ)!", this);
            return false;
        }

        if (useShadow && shadowSprites == null)
        {
            Debug.LogWarning("[PuffShroomBulletSprite] Bật bóng nhưng không tìm thấy IMAGE_PEA_SHADOWS. Bỏ qua bóng.", this);
            useShadow = false;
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
        if (useShadow && shadowSprites != null)
        {
            shadowSR = CreateSR("Shadow", shadowSprites[0], baseOrderInLayer);
            shadowSR.transform.localPosition = shadowOffset;
        }

        bulletSR = CreateSR("PuffBullet", bulletSprite, baseOrderInLayer + 1);

        burstSR = new SpriteRenderer[MaxBurstParticles];
        burstVelocity = new Vector2[MaxBurstParticles];
        burstStartScale = new float[MaxBurstParticles];

        for (int i = 0; i < MaxBurstParticles; i++)
        {
            burstSR[i] = CreateSR("Burst" + i, bubbleSprite, baseOrderInLayer + 2);
            burstSR[i].gameObject.SetActive(false);
        }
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

        if (bubbleSprite == null)
            return;

        trailTimer += Time.deltaTime;

        float interval = Mathf.Max(0.01f, trailSpawnInterval);

        while (trailTimer >= interval)
        {
            trailTimer -= interval;
            SpawnTrailParticle(currentPosition);
        }
    }

    private void SpawnTrailParticle(Vector3 bulletWorldPosition)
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
            bubbleSprite,
            spawnPosition,
            scale,
            trailParticleLifetime,
            maxAlpha,
            sortingLayerName,
            baseOrderInLayer + trailSortingOrderOffset
        );
    }

    // ---------------------------------------------------------------------
    // SPLAT
    // ---------------------------------------------------------------------

    public void Splat()
    {
        if (bulletSR == null)
            return;

        Splat(bulletSR.transform.position);
    }

    public void Splat(Vector3 worldPosition)
    {
        if (bulletSR == null || splatRoutine != null)
            return;

        splatWorldPos = new Vector3(
            worldPosition.x + splatOffset.x,
            worldPosition.y + splatOffset.y,
            worldPosition.z
        );

        bulletSR.gameObject.SetActive(false);
        if (shadowSR != null)
            shadowSR.gameObject.SetActive(false);

        SetupBurst();
        splatRoutine = StartCoroutine(SplatRoutine());
    }

    private void SetupBurst()
    {
        int min = Mathf.Max(1, burstCountRange.x);
        int max = Mathf.Max(min, burstCountRange.y);
        activeBurstCount = Mathf.Min(MaxBurstParticles, UnityEngine.Random.Range(min, max + 1));

        // Chia đều các góc rồi lệch ngẫu nhiên để bong bóng không dính cụm một phía
        float angleStep = 360f / activeBurstCount;
        float angleStart = UnityEngine.Random.Range(0f, 360f);

        for (int i = 0; i < MaxBurstParticles; i++)
        {
            bool active = i < activeBurstCount;
            burstSR[i].gameObject.SetActive(active);

            if (!active)
                continue;

            float angle = (angleStart + angleStep * i +
                           UnityEngine.Random.Range(-angleStep * 0.35f, angleStep * 0.35f)) * Mathf.Deg2Rad;
            float speed = UnityEngine.Random.Range(burstSpeedRange.x, burstSpeedRange.y);

            burstVelocity[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
            burstStartScale[i] = UnityEngine.Random.Range(burstScaleRange.x, burstScaleRange.y);

            burstSR[i].transform.position = splatWorldPos;
            burstSR[i].transform.localScale = Vector3.one * burstStartScale[i];
            SetAlpha(burstSR[i], maxAlpha);
        }
    }

    private IEnumerator SplatRoutine()
    {
        float duration = Mathf.Max(0.05f, splatDuration);
        float t = 0f;

        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);

            // Bay nhanh lúc đầu rồi chậm dần
            float ease = 1f - (1f - k) * (1f - k);

            float fadeK = burstFadeStart >= 1f
                ? 0f
                : Mathf.Clamp01((k - burstFadeStart) / (1f - burstFadeStart));
            float alpha = Mathf.Lerp(maxAlpha, 0f, fadeK);

            for (int i = 0; i < activeBurstCount; i++)
            {
                Vector2 offset = burstVelocity[i] * duration * ease;
                offset.y += 0.5f * burstGravity * t * t;

                burstSR[i].transform.position = splatWorldPos + (Vector3)offset;
                burstSR[i].transform.localScale =
                    Vector3.one * (burstStartScale[i] * Mathf.Lerp(1f, burstEndScaleRatio, k));
                SetAlpha(burstSR[i], alpha);
            }

            yield return null;
        }

        HideBurst();
        splatRoutine = null;
        OnSplatCompleted?.Invoke();
    }

    private void HideBurst()
    {
        if (burstSR == null)
            return;

        for (int i = 0; i < burstSR.Length; i++)
            burstSR[i].gameObject.SetActive(false);
    }

    // ---------------------------------------------------------------------
    // RESET
    // ---------------------------------------------------------------------

    public void ResetVisual()
    {
        if (bulletSR == null)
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
        bulletSR.sprite = bulletSprite;

        bulletSR.gameObject.SetActive(true);
        if (shadowSR != null)
            shadowSR.gameObject.SetActive(true);
        HideBurst();

        bulletSR.transform.localScale = Vector3.one * originalScale;
        if (shadowSR != null)
            shadowSR.transform.localScale = Vector3.one * originalScale;

        SetAlpha(bulletSR, maxAlpha);
        SetAlpha(shadowSR, maxAlpha);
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