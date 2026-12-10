using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using PlantReanimation.Controllers.Chomper;
using PvzFx;
using PvZ.Data;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class PotatoMine : Plant, IIdle, IAttack
{
    [Header("References")]
    [SerializeField] private PotatomineController potatoController;
    [SerializeField] private PotatoMineTrigger zombieTrigger;
    [SerializeField] private PotatoMineExplosionSpawner explosionSpawner;
    [SerializeField] private PlantHealth plantHealth;

    [Header("Mashed Image")]
    [Tooltip("Object ảnh khoai nát, để INACTIVE sẵn. Sẽ được bật khi nổ. " +
             "KHÔNG đặt làm con của Potato Controller và đừng đặt tên chứa 'shadow'.")]
    [SerializeField] private GameObject mashedObject;

    [Header("Arming")]
    [SerializeField, Min(0f)] private float secondsPerGameTick = 0.01f;

    [Header("Explosion")]
    [Tooltip("Vùng nổ phía trước cây (world units, theo trục X).")]
    [SerializeField, Min(0f)] private float explosionRangeFront = 0.9f;

    [Tooltip("Vùng nổ phía sau cây (world units, theo trục X).")]
    [SerializeField, Min(0f)] private float explosionRangeBack = 0.4f;

    [Tooltip("Chiều cao vùng quét vật lý dự phòng (world units). Zombie vẫn bị lọc theo lane.")]
    [SerializeField, Min(0.1f)] private float explosionHeight = 1.2f;

    [SerializeField] private bool shootTowardsPositiveX = true;

    [Header("After Explosion")]
    [Tooltip("Thời gian giữ ảnh khoai nát trước khi mờ dần.")]
    [SerializeField, Min(0f)] private float mashedHoldSeconds = 1.5f;

    [Tooltip("Thời gian mờ dần rồi biến mất.")]
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.5f;

    [Tooltip("Gọi PlantHealth.SetHealth(0) để giải phóng ô đất (qua onDeath).")]
    [SerializeField] private bool killPlantHealthOnExplode = true;

    [Tooltip("true = giải phóng ô đất ngay lúc nổ. false = đợi mờ xong mới giải phóng.")]
    [SerializeField] private bool releaseTileImmediately = false;

    [Header("Shadow")]
    [Tooltip("Tự tìm object con có tên chứa 'shadow' để tắt khi nổ.")]
    [SerializeField] private bool autoFindShadows = true;

    [Tooltip("Kéo thêm shadow vào đây nếu tên không chứa chữ 'shadow'.")]
    [SerializeField] private GameObject[] shadowObjects;

    [Header("Debug Test (R = trồi lên | E = nổ ngay | F = chạy cả chuỗi)")]
    [SerializeField] private bool enableDebugKeys = true;

    [Tooltip("Sau khi sẵn sàng, đợi bao lâu thì tự nổ (chỉ dùng cho phím F).")]
    [SerializeField, Min(0f)] private float debugAutoExplodeDelay = 1f;

    [Header("Runtime (Read Only)")]
    [SerializeField] private float armDelaySeconds;
    [SerializeField] private float buriedTimer;
    [SerializeField] private bool riseStarted;
    [SerializeField] private bool isArmed;
    [SerializeField] private bool hasExploded;

    private IdleState idleState;
    private AttackState attackState;

    private Transform detectedZombie;
    private bool healthKilled;
    private bool debugAutoExplodePending;

    /// <summary>
    /// Zombie chỉ được phép tấn công Potato Mine
    /// khi nó còn nằm dưới đất.
    /// </summary>
    public bool CanBeAttacked => !riseStarted && !isArmed && !hasExploded;

    // =========================================================
    // UNITY LIFECYCLE
    // =========================================================

    protected override void Awake()
    {
        base.Awake();

        if (plantHealth == null)
            plantHealth = GetComponent<PlantHealth>();

        if (zombieTrigger == null)
            zombieTrigger = GetComponent<PotatoMineTrigger>();
    }

    protected override void Start()
    {
        CalculateArmDelay();

        if (potatoController != null)
        {
            // Tự điều khiển thời điểm trồi lên.
            potatoController.autoRise = false;
        }

        base.Start();
    }

    protected override void Update()
    {
        base.Update();

        if (enableDebugKeys)
            HandleDebugKeys();
    }

    private void OnEnable()
    {
        if (potatoController != null)
        {
            potatoController.BecameArmed -= HandleBecameArmed;
            potatoController.BecameArmed += HandleBecameArmed;
        }

        if (zombieTrigger != null)
        {
            zombieTrigger.ZombieDetected -= HandleZombieDetected;
            zombieTrigger.ZombieDetected += HandleZombieDetected;
        }
    }

    private void OnDisable()
    {
        if (potatoController != null)
            potatoController.BecameArmed -= HandleBecameArmed;

        if (zombieTrigger != null)
            zombieTrigger.ZombieDetected -= HandleZombieDetected;
    }

    // =========================================================
    // INITIALIZE
    // =========================================================

    protected override void InitializeStates()
    {
        idleState = new IdleState(this, this);
        attackState = new AttackState(this, this);

        stateMachine.ChangeState(idleState);
    }

    private void CalculateArmDelay()
    {
        if (plantData == null)
        {
            Debug.LogError("[PotatoMine] PlantData chưa được gán!", this);
            armDelaySeconds = 15f;
            return;
        }

        // 1500 ticks * 0.01s = 15s
        int ticks = Mathf.Max(0, plantData.launchRateTicks);
        armDelaySeconds = ticks * secondsPerGameTick;

        Debug.Log(
            $"[PotatoMine] Arm delay: {ticks} ticks = {armDelaySeconds:F2}s",
            this
        );
    }

    // =========================================================
    // DEBUG TEST
    // R = trồi lên ngay | E = nổ ngay | F = trồi -> sẵn sàng -> tự nổ
    // =========================================================

    private void HandleDebugKeys()
    {
        bool rise = false;
        bool explode = false;
        bool fullTest = false;

#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;

        if (kb != null)
        {
            rise = kb.rKey.wasPressedThisFrame;
            explode = kb.eKey.wasPressedThisFrame;
            fullTest = kb.fKey.wasPressedThisFrame;
        }
#else
        rise = Input.GetKeyDown(KeyCode.R);
        explode = Input.GetKeyDown(KeyCode.E);
        fullTest = Input.GetKeyDown(KeyCode.F);
#endif

        if (rise)
            DebugRiseNow();

        if (explode)
            DebugExplodeNow();

        if (fullTest)
            DebugFullTest();
    }

    [ContextMenu("DEBUG Rise Now")]
    private void DebugRiseNow()
    {
        if (hasExploded || riseStarted)
            return;

        // OnIdleUpdate sẽ gọi Rise() ở frame kế tiếp.
        buriedTimer = armDelaySeconds;

        Debug.Log("[PotatoMine][DEBUG] Bỏ qua thời gian chờ, trồi lên ngay.", this);
    }

    [ContextMenu("DEBUG Explode Now")]
    private void DebugExplodeNow()
    {
        if (hasExploded)
            return;

        Debug.Log("[PotatoMine][DEBUG] Nổ ngay lập tức.", this);

        stateMachine.ChangeState(attackState);
    }

    [ContextMenu("DEBUG Full Test (Rise -> Armed -> Explode)")]
    private void DebugFullTest()
    {
        if (hasExploded)
            return;

        // Đã sẵn sàng rồi thì chỉ cần đợi rồi nổ.
        if (isArmed)
        {
            StartCoroutine(DebugExplodeAfterDelay());
            return;
        }

        Debug.Log(
            "[PotatoMine][DEBUG] Full test: trồi lên -> sẵn sàng -> tự nổ.",
            this
        );

        // HandleBecameArmed sẽ thấy cờ này và hẹn giờ nổ.
        debugAutoExplodePending = true;

        DebugRiseNow();
    }

    private IEnumerator DebugExplodeAfterDelay()
    {
        yield return new WaitForSeconds(debugAutoExplodeDelay);

        DebugExplodeNow();
    }

    // =========================================================
    // IDLE STATE
    // Dưới đất -> Trồi lên -> (đợi 0.5-1s) -> Nháy đỏ -> Sẵn sàng
    // =========================================================

    public void OnIdleEnter()
    {
        if (potatoController != null)
            potatoController.gameObject.SetActive(true);

        Debug.Log("[PotatoMine] Enter Idle (Buried)", this);
    }

    public void OnIdleUpdate()
    {
        if (hasExploded)
            return;

        // Giai đoạn 1: Nằm dưới đất đếm thời gian.
        if (!riseStarted)
        {
            buriedTimer += Time.deltaTime;

            if (buriedTimer >= armDelaySeconds)
            {
                if (potatoController == null)
                {
                    Debug.LogError("[PotatoMine] potatoController bị null!", this);
                    return;
                }

                bool ok = potatoController.Rise();

                if (ok)
                {
                    riseStarted = true;

                    Debug.Log(
                        "[PotatoMine] Rise() OK -> đang trồi lên. Zombie không còn được tấn công mìn.",
                        this
                    );
                }
                else
                {
                    Debug.LogWarning(
                        $"[PotatoMine] Rise() FAILED | " +
                        $"IsReady={potatoController.IsReady} | " +
                        $"State={potatoController.CurrentState}",
                        this
                    );
                }
            }

            return;
        }

        // Giai đoạn 2: Đã hoàn thiện, chờ trigger bắt zombie.
        if (isArmed && detectedZombie != null)
        {
            stateMachine.ChangeState(attackState);
        }
    }

    public void OnIdleExit()
    {
        Debug.Log("[PotatoMine] Exit Idle", this);
    }

    // =========================================================
    // ARMED
    // =========================================================

    private void HandleBecameArmed()
    {
        if (isArmed || hasExploded)
            return;

        isArmed = true;

        // Bất tử sau khi hoàn thiện.
        if (plantHealth != null)
            plantHealth.SetInvincible(true);

        // Không đổi tag. Potato Mine luôn giữ tag Plant.

        // Bật trigger riêng để phát hiện zombie giẫm lên mìn.
        if (zombieTrigger != null)
            zombieTrigger.SetActive(true);

        // Chế độ test (phím F): tự nổ sau một khoảng ngắn.
        if (debugAutoExplodePending)
        {
            debugAutoExplodePending = false;
            StartCoroutine(DebugExplodeAfterDelay());
        }

        Debug.Log(
            "[PotatoMine] ARMED | Bất tử + giữ tag Plant + bật trigger",
            this
        );
    }

    private void HandleZombieDetected(Transform zombie)
    {
        if (!isArmed || hasExploded)
            return;

        detectedZombie = zombie;

        Debug.Log(
            $"[PotatoMine] Zombie detected: {zombie.name}",
            this
        );
    }

    // =========================================================
    // ATTACK STATE (Nổ)
    // =========================================================

    public void OnAttackEnter()
    {
        if (hasExploded)
            return;

        hasExploded = true;

        // FIX: giữ lại zombie đã giẫm mìn trước khi xóa tham chiếu,
        // để đảm bảo nó luôn nhận sát thương.
        Transform triggerZombie = detectedZombie;
        detectedZombie = null;

        Debug.Log("[PotatoMine] EXPLODE!", this);

        // 1. Ngắt trigger + tắt mọi collider của cây.
        if (zombieTrigger != null)
        {
            zombieTrigger.SetActive(false);
            zombieTrigger.enabled = false;
        }

        DisableAllColliders();

        // 2. Gây sát thương NGAY khi nổ.
        ApplyExplosionDamage(triggerZombie);

        // 3. Hiệu ứng vung mảnh.
        if (explosionSpawner != null)
            explosionSpawner.Explode(transform.position);
        else
            Debug.LogWarning(
                "[PotatoMine] Chưa gán PotatoMineExplosionSpawner!",
                this
            );

        // 4. Hiện ảnh khoai nát.
        ShowMashedImage();

        // 5. Tắt shadow.
        HideShadows();

        // 6. Giải phóng ô đất sớm nếu được bật.
        if (releaseTileImmediately)
            KillHealthOnce();

        // 7. Giữ ảnh -> mờ dần -> xóa.
        StartCoroutine(MashedSequence());
    }

    public void OnAttackUpdate() { }

    public void OnAttackExit() { }

    // =========================================================
    // COLLIDERS / SHADOWS / MASHED IMAGE
    // =========================================================

    private void DisableAllColliders()
    {
        Collider2D[] colliders2D = GetComponentsInChildren<Collider2D>(true);

        for (int i = 0; i < colliders2D.Length; i++)
        {
            if (colliders2D[i] != null)
                colliders2D[i].enabled = false;
        }

        // Phòng trường hợp prefab dùng Collider 3D.
        Collider[] colliders3D = GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < colliders3D.Length; i++)
        {
            if (colliders3D[i] != null)
                colliders3D[i].enabled = false;
        }

        Debug.Log(
            $"[PotatoMine] Đã tắt {colliders2D.Length} Collider2D + {colliders3D.Length} Collider.",
            this
        );
    }

    private void HideShadows()
    {
        int hidden = 0;

        if (shadowObjects != null)
        {
            for (int i = 0; i < shadowObjects.Length; i++)
            {
                if (shadowObjects[i] == null)
                    continue;

                shadowObjects[i].SetActive(false);
                hidden++;
            }
        }

        if (autoFindShadows)
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];

                if (t == null || t == transform)
                    continue;

                if (t.name.IndexOf("shadow", System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;

                if (!t.gameObject.activeSelf)
                    continue;

                t.gameObject.SetActive(false);
                hidden++;
            }
        }

        Debug.Log($"[PotatoMine] Đã tắt {hidden} shadow.", this);
    }

    private void ShowMashedImage()
    {
        // Ẩn cây đang animation
        if (potatoController != null)
        {
            if (potatoController.gameObject != gameObject)
                potatoController.gameObject.SetActive(false);
            else
                Debug.LogWarning(
                    "[PotatoMine] potatoController nằm cùng object gốc, không thể tắt riêng.",
                    this
                );
        }

        // Bật ảnh khoai nát
        if (mashedObject != null)
            mashedObject.SetActive(true);
        else
            Debug.LogError("[PotatoMine] Chưa gán mashedObject!", this);
    }

    // =========================================================
    // EXPLOSION DAMAGE
    // =========================================================

    private void ApplyExplosionDamage(Transform triggerZombie)
    {
        if (plantData == null)
        {
            Debug.LogError("[PotatoMine] PlantData null, không gây sát thương được!", this);
            return;
        }

        int damage = plantData.damagePerHit;

        float plantX = transform.position.x;

        float minX = shootTowardsPositiveX
            ? plantX - explosionRangeBack
            : plantX - explosionRangeFront;

        float maxX = shootTowardsPositiveX
            ? plantX + explosionRangeFront
            : plantX + explosionRangeBack;

        // Mỗi zombie chỉ bị trừ máu 1 lần dù bị bắt bởi nhiều cách quét.
        HashSet<CampaignZombie> damaged = new HashSet<CampaignZombie>();

        // ---- Cách 0: zombie đã giẫm mìn -> luôn trúng, bỏ qua check X ----
        if (triggerZombie != null)
        {
            CampaignZombie tz = ResolveZombie(triggerZombie);
            DamageZombie(tz, damage, damaged);
        }

        // ---- Cách 1: Registry theo lane ----
        CampaignZombieBoardRegistry registry =
            CampaignZombieBoardRegistry.Instance;

        if (registry != null)
        {
            // Copy ra list để tránh lỗi sửa collection khi zombie chết.
            List<GameObject> zombies =
                new List<GameObject>(registry.GetZombiesInLane(laneIndex));

            foreach (GameObject zombieObject in zombies)
            {
                if (zombieObject == null || !zombieObject.activeInHierarchy)
                    continue;

                CampaignZombie zombie = ResolveZombie(zombieObject.transform);

                if (IsInBlastRange(zombie, minX, maxX))
                    DamageZombie(zombie, damage, damaged);
            }
        }
        else
        {
            Debug.LogWarning("[PotatoMine] Registry null, chỉ dùng quét vật lý.", this);
        }

        // ---- Cách 2: Quét vật lý (dự phòng, bắt zombie registry bỏ sót) ----
        Vector2 center = new Vector2(
            (minX + maxX) * 0.5f,
            transform.position.y
        );

        Vector2 size = new Vector2(maxX - minX, explosionHeight);

        Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f, ~0);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D col = hits[i];

            if (col == null || !col.CompareTag("Zombie"))
                continue;

            CampaignZombie zombie = ResolveZombie(col.transform);

            if (IsInBlastRange(zombie, minX, maxX))
                DamageZombie(zombie, damage, damaged);
        }

        Debug.Log(
            $"[PotatoMine] Vụ nổ gây {damage} sát thương cho {damaged.Count} zombie.",
            this
        );
    }

    /// <summary>Tìm CampaignZombie từ một transform (chính nó, cha hoặc con).</summary>
    private CampaignZombie ResolveZombie(Transform t)
    {
        if (t == null)
            return null;

        CampaignZombie z = t.GetComponent<CampaignZombie>();

        if (z == null)
            z = t.GetComponentInParent<CampaignZombie>();

        if (z == null)
            z = t.GetComponentInChildren<CampaignZombie>();

        return z;
    }

    /// <summary>
    /// Zombie có nằm trong vùng nổ không: cùng lane và collider
    /// (thay vì pivot) giao với đoạn [minX, maxX].
    /// </summary>
    private bool IsInBlastRange(CampaignZombie zombie, float minX, float maxX)
    {
        if (zombie == null)
            return false;

        if (zombie.LaneIndex != laneIndex)
            return false;

        float zMin = zombie.transform.position.x;
        float zMax = zMin;

        Collider2D zc = zombie.GetComponent<Collider2D>();

        if (zc == null)
            zc = zombie.GetComponentInChildren<Collider2D>();

        if (zc != null)
        {
            zMin = zc.bounds.min.x;
            zMax = zc.bounds.max.x;
        }

        // Chỉ loại khi collider hoàn toàn nằm ngoài vùng nổ.
        return zMax >= minX && zMin <= maxX;
    }

    /// <summary>Gây sát thương nổ cho 1 zombie (mỗi zombie chỉ 1 lần).</summary>
    private void DamageZombie(
        CampaignZombie zombie,
        int damage,
        HashSet<CampaignZombie> damaged)
    {
        if (zombie == null || damaged.Contains(zombie))
            return;

        if (zombie.LaneIndex != laneIndex)
            return;

        ZombieHealthRuntime health =
            zombie.GetComponent<ZombieHealthRuntime>();

        if (health == null)
            health = zombie.GetComponentInChildren<ZombieHealthRuntime>();

        if (health == null)
        {
            Debug.LogWarning(
                $"[PotatoMine] Zombie '{zombie.name}' thiếu ZombieHealthRuntime.",
                this
            );
            return;
        }

        damaged.Add(zombie);

        // isBomb = true, isPotatoMine = true
        health.ApplyDamage(damage, true, true);

        Debug.Log(
            $"[PotatoMine] Hit zombie '{zombie.name}' for {damage}",
            this
        );
    }

    // =========================================================
    // MASHED SEQUENCE: giữ ảnh -> mờ dần -> xóa
    // =========================================================

    private IEnumerator MashedSequence()
    {
        // Chờ 1 frame cho ảnh khoai nát được bật và render.
        yield return null;

        LogMashedRenderState();

        // Giữ ảnh khoai nát.
        yield return new WaitForSeconds(mashedHoldSeconds);

        // Mờ dần.
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(false);

        if (renderers.Length == 0)
        {
            Debug.LogWarning(
                "[PotatoMine] Không tìm thấy SpriteRenderer để mờ dần, sẽ xóa luôn.",
                this
            );
        }
        else
        {
            Color[] baseColors = new Color[renderers.Length];

            for (int i = 0; i < renderers.Length; i++)
            {
                baseColors[i] = renderers[i] != null
                    ? renderers[i].color
                    : Color.white;
            }

            float elapsed = 0f;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;

                float alpha = 1f - Mathf.Clamp01(elapsed / fadeDuration);

                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] == null)
                        continue;

                    Color c = baseColors[i];
                    c.a = baseColors[i].a * alpha;
                    renderers[i].color = c;
                }

                yield return null;
            }
        }

        // Giải phóng ô đất (nếu chưa làm) rồi xóa cây.
        if (killPlantHealthOnExplode)
            KillHealthOnce();

        if (this != null && gameObject != null)
            Destroy(gameObject);
    }

    private void KillHealthOnce()
    {
        if (healthKilled || !killPlantHealthOnExplode || plantHealth == null)
            return;

        healthKilled = true;

        // SetHealth không bị chặn bởi isInvincible -> kích hoạt onDeath.
        plantHealth.SetHealth(0);
    }

    private void LogMashedRenderState()
    {
        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(false);

        int visible = 0;

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null &&
                renderers[i].enabled &&
                renderers[i].sprite != null)
            {
                visible++;
            }
        }

        Debug.Log(
            $"[PotatoMine] Sau ShowMashedImage: {visible}/{renderers.Length} SpriteRenderer đang hiển thị.",
            this
        );
    }
}