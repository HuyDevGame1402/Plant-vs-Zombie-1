using System;
using System.Collections.Generic;
using UnityEngine;
using PvZ.Data;

/// <summary>
/// Logic dùng chung cho mọi loại zombie Reanim.
/// Animation, layer, mất tay, rụng đầu, chết, cháy đen (boom) và mảnh rơi.
/// </summary>
public abstract class BaseZombieReanim : MonoBehaviour
{
    public enum ZombieState
    {
        Idle,
        Walk,
        Eat,
        Dying,
        Jump,
        Dead
    }

    [Header("Profile")]
    [SerializeField] private ZombieAnimationProfile profile;

    [Header("Layer (Lane)")]
    [SerializeField]
    private ZombieLayerManager.ZombieLane currentLane =
        ZombieLayerManager.ZombieLane.Lane1;

    [Header("Animation")]
    [SerializeField] private float animationSpeed = 1f;
    [SerializeField] private Color frozenTintColor = new Color(0.50f, 0.52f, 0.95f, 1f);
    [SerializeField] private float blendDuration = 0.12f;
    [SerializeField] private bool randomWalkVariant = true;
    [SerializeField] private string idleClip = "idle";
    [SerializeField] private string idleClip2 = "idle2";
    [SerializeField] private string walkClip = "walk";
    [SerializeField] private string walkClip2 = "walk2";
    [SerializeField] private string eatClip = "eat";

    [Tooltip("Chết khi còn đầu.")]
    [SerializeField] private string deathClip = "death";

    [Tooltip("Ngã xuống khi đã mất đầu.")]
    [SerializeField] private string deathHeadlessClip = "death2";

    [Tooltip("Thời gian chờ sau khi rụng đầu (lúc bị bắn chết) trước khi ngã.")]
    [SerializeField] private float headlessFallDelay = 2f;

    [Header("Cửa tử (mất đầu)")]
    [Tooltip("Bật: sau khi rụng đầu, zombie sẽ tự chết sau Headless Doom Time dù máu còn.")]
    [SerializeField] private bool headlessDoomEnabled = true;

    [Tooltip("Số giây từ lúc rụng đầu đến lúc tự chết và ngã xuống (dù máu còn).")]
    [SerializeField] private float headlessDoomTime = 2f;

    [Header("Di chuyển")]
    [SerializeField] private bool moveWhileWalking = false;
    [SerializeField] private float walkSpeed = 0.3f;

    private float requestedWalkSpeed = -1f;
    private float movementSpeedMultiplier = 1f;
    private float effectAnimationSpeedMultiplier = 1f;
    public float MovementSpeedMultiplier => movementSpeedMultiplier;
    // Theo dõi clip/thời gian của lần cộng ground motion trước,
    // để bỏ qua frame mà clip bị đổi hoặc phát lại.
    private ReanimData.ReanimClip groundClip;
    private float groundClipTime;

    // Bật khi cần chuyển clip mà KHÔNG nội suy từ pose clip trước
    // (vd. jump -> walk, vì pose cuối của jump mang offset lớn).
    private bool noBlendNextTick;

    [Header("Sau khi chết")]
    [SerializeField] private bool fadeAfterDeath = true;
    [SerializeField] private float lingerTime = 1.5f;
    [SerializeField] private float fadeDuration = 1f;
    [SerializeField] private bool destroyAfterFade = true;

    [Header("Mảnh rơi (đầu / tay)")]
    [SerializeField] private float debrisGravity = 9f;

    [Header("Máu")]
    [SerializeField] private float maxHealth = 270f;
    [SerializeField] private float armLostHealth = 135f;

    // =========================================================
    // CONSTANTS
    // =========================================================

    private const string ArmUpper2ImageId =
        "IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2";

    private const string DefaultBodyTrack = "Zombie_body";

    // Kích thước atlas gốc và toạ độ các ảnh cháy đen
    // (lấy từ LoadingImages_PlantsZombies_1_960.json, toạ độ y tính từ trên xuống).
    private const float CharredAtlasSize = 2048f;
    private const float CharredBodyHeight = 116f;

    // x, y, width, height
    private static readonly int[][] CharredBodyRects =
    {
        new[] { 1120, 719, 68, 116 }, // CHARRED1
        new[] { 1048, 719, 70, 114 }, // CHARRED2
        new[] { 1058, 510, 56, 112 }, // CHARRED3
        new[] {  496, 843, 56, 106 }, // CHARRED4
        new[] {  717, 947, 52, 106 }, // CHARRED5
        new[] { 1463, 977, 52, 100 }, // CHARRED6
        new[] {    0, 1004, 48, 100 }, // CHARRED7
        new[] {    0, 1106, 42, 100 }, // CHARRED8
        new[] {  930, 1114, 42, 100 }, // CHARRED9
        new[] {  116, 1105, 42, 100 }  // CHARRED10
    };

    private static readonly int[] CharredHeadRect = { 1392, 1222, 66, 60 };  // CHARRED_HEAD
    private static readonly int[] CharredEyes1Rect = { 1099, 1761, 44, 20 }; // CHARRED_EYES1 (khép hờ)
    private static readonly int[] CharredEyes2Rect = { 1842, 1762, 44, 20 }; // CHARRED_EYES2 (nhắm hẳn)
    private static readonly int[] CharredPile1Rect = { 845, 1451, 98, 28 };  // CHARRED_PILE1
    private static readonly int[] CharredPile2Rect = { 1211, 1241, 78, 50 }; // CHARRED_PILE2

    protected static readonly HashSet<string> CommonZombieImageIds =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "IMAGE_REANIM_ZOMBIE_NECK",
        "IMAGE_REANIM_ZOMBIE_BODY",
        "IMAGE_REANIM_ZOMBIE_HEAD",
        "IMAGE_REANIM_ZOMBIE_JAW",

        "IMAGE_REANIM_ZOMBIE_INNERARM_HAND",
        "IMAGE_REANIM_ZOMBIE_INNERARM_LOWER",
        "IMAGE_REANIM_ZOMBIE_INNERARM_UPPER",

        "IMAGE_REANIM_ZOMBIE_INNERLEG_FOOT",
        "IMAGE_REANIM_ZOMBIE_INNERLEG_LOWER",
        "IMAGE_REANIM_ZOMBIE_INNERLEG_UPPER",

        "IMAGE_REANIM_ZOMBIE_OUTERARM_HAND",
        "IMAGE_REANIM_ZOMBIE_OUTERARM_LOWER",
        "IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER",

        "IMAGE_REANIM_ZOMBIE_OUTERLEG_FOOT",
        "IMAGE_REANIM_ZOMBIE_OUTERLEG_LOWER",
        "IMAGE_REANIM_ZOMBIE_OUTERLEG_UPPER",

        "IMAGE_REANIM_ZOMBIE_OUTERARM_HAND2",
        "IMAGE_REANIM_ZOMBIE_OUTERARM_UPPER2"
    };

    protected abstract HashSet<string> AllowedImageIds { get; }

    protected virtual ZombiePartRole GetDefaultRoles(string trackName)
    {
        switch (trackName.ToLowerInvariant())
        {
            case "anim_head1":
            case "anim_head2":
            case "anim_tongue":
            case "zombie_mustache":
            case "anim_hair":
            case "zombie_santahat":
            case "anim_cone":
            case "anim_bucket":
                return ZombiePartRole.Head;

            case "zombie_outerarm_lower":
            case "zombie_outerarm_hand":
                return ZombiePartRole.DroppedArm |
                       ZombiePartRole.RaiseWhenEating;

            case "zombie_outerarm_upper":
                return ZombiePartRole.UpperArm;

            case "zombie_body":
                return ZombiePartRole.Body;

            default:
                return ZombiePartRole.None;
        }
    }

    private struct SortEntry
    {
        public MeshRenderer renderer;
        public int normalIndex;
        public int raisedIndex;
        public bool raiseWhenEating;
    }

    // =========================================================
    // RUNTIME
    // =========================================================

    private ReanimData data;
    private ReanimAnimationPlayer animationPlayer;
    private ReanimPartRenderer partRenderer;
    private Material runtimeMaterial;

    private readonly List<string> headParts = new List<string>();
    private readonly List<string> droppedArmParts = new List<string>();
    private readonly List<string> upperArmParts = new List<string>();
    private readonly List<string> heldItemParts = new List<string>();
    private readonly List<string> heldReplacedParts = new List<string>();

    private readonly List<ReanimAnimationPlayer> extraPlayers =
        new List<ReanimAnimationPlayer>();

    private readonly List<GameObject> debrisObjects =
        new List<GameObject>();

    private SortEntry[] sortEntries;

    private string bodyTrackName = DefaultBodyTrack;
    private int referenceFrame;

    private bool isReady;
    private string chosenWalkClip = "walk";
    private ZombieState currentState = ZombieState.Idle;

    private bool armLost;
    private bool headDetached;
    private bool headlessDeathPending;
    private float headlessFallDelayRemaining;

    // Cửa tử: đã mất đầu nhưng chưa chết, đang đếm ngược.
    private ZombieHealthRuntime health;
    private bool headlessDoomed;
    private float headlessDoomRemaining;
    private bool suppressDoom;

    private float currentHealth;
    private float deadTimer;
    private bool destroyQueued;
    private bool deathLocked;

    // ---- Boom death (cháy đen) ----
    private bool boomActive;
    private bool boomUsed;
    private float boomTime;
    private float boomDuration;
    private float charredAlpha = 1f;
    private int charredBodyFrame = -1;
    private int charredSortingLayerId;

    private GameObject charredRoot;
    private SpriteRenderer charredBodyRenderer;
    private SpriteRenderer charredHeadRenderer;
    private SpriteRenderer charredPile1Renderer;
    private SpriteRenderer charredPile2Renderer;
    private Sprite[] charredBodySprites;
    private readonly List<Sprite> charredSprites = new List<Sprite>();

    private Vector2 charredHeadPos;
    private float charredHeadVelY;
    private bool charredHeadGone;
    private bool charredHeadBounced;
    private float charredHeadGoneTime;
    private SpriteRenderer charredEyesRenderer;
    private Sprite charredEyesHalfSprite;
    private Sprite charredEyesClosedSprite;

    public ZombieState State => currentState;
    public bool IsReady => isReady;
    public bool HasArm => !armLost;

    /// <summary>Zombie đã rụng đầu (dù còn sống hay đã chết).</summary>
    public bool IsHeadless => headDetached;

    public bool IsDeadOrDying =>
        deathLocked ||
        headlessDeathPending ||
        currentState == ZombieState.Dying ||
        currentState == ZombieState.Dead;

    protected ZombieAnimationProfile Profile => profile;
    protected ReanimPartRenderer PartRenderer => partRenderer;
    protected ReanimData Data => data;
    protected int ReferenceFrame => referenceFrame;

    protected bool HeadDetached => headDetached;

    /// <summary>Đang phát animation cháy đen.</summary>
    protected bool BoomDeathActive => boomActive;

    // =========================================================
    // EVENTS
    // =========================================================

    public event Action OnArmLost;
    public event Action OnDeathStarted;
    public event Action OnDeathFinished;
    /// <summary>Invoked once whenever a complete looping eat clip cycle finishes.</summary>
    public event Action OnEatCycleCompleted;

    // =========================================================
    // HOOKS
    // =========================================================

    protected void AddTickPlayer(ReanimAnimationPlayer player)
    {
        if (player != null && !extraPlayers.Contains(player))
            extraPlayers.Add(player);
    }

    protected virtual void OnRendererReady() { }

    protected virtual void OnTick(float dt) { }

    protected virtual void OnArmLostHook() { }

    protected virtual void OnHeadDetachedHook() { }

    protected virtual void OnResetHook() { }

    protected virtual void OnBeforeCutOff() { }

    protected virtual void HandleHeldItemsOnDeath(bool headless)
    {
        DropHeldItems();
    }

    // =========================================================
    // DEATH LOCK
    // =========================================================

    protected virtual string ArmUpperLostImageId => ArmUpper2ImageId;

    // Cho lớp con đổi clip đi (vd. có gậy -> "run").
    protected virtual string ResolveWalkClip(string defaultWalkClip)
        => defaultWalkClip;

    protected bool CurrentClipFinished =>
        animationPlayer != null && animationPlayer.IsFinished;

    /// <summary>Số frame đã phát trong clip hiện tại (0 = đầu clip).</summary>
    protected float CurrentClipFrame =>
        animationPlayer != null && data != null
            ? animationPlayer.ClipTime * data.Fps
            : 0f;

    /// <summary>Độ dài clip hiện tại tính bằng frame.</summary>
    protected float CurrentClipLengthFrames =>
        animationPlayer != null && animationPlayer.CurrentClip != null
            ? animationPlayer.CurrentClip.Length
            : 0f;

    protected void PlayClip(string clip, bool loop, ZombieState state)
    {
        if (!isReady || animationPlayer == null || IsDeadOrDying) return;
        if (data == null || !data.Clips.ContainsKey(clip)) return;
        currentState = state;
        animationPlayer.Play(clip, loop);
    }

    protected void EnterDeathLock()
    {
        deathLocked = true;
        currentState = ZombieState.Idle;
        PlayAction("idle", ChooseIdleClip());
    }

    protected void ReleaseDeathLockAndDie(bool headless)
    {
        deathLocked = false;
        StartDeath(headless);
    }

    protected bool PlayCustomDeathAnimation(string clipName)
    {
        if (!isReady ||
            animationPlayer == null ||
            string.IsNullOrEmpty(clipName) ||
            data == null ||
            !data.Clips.ContainsKey(clipName))
        {
            return false;
        }

        deathLocked = false;
        currentState = ZombieState.Dying;

        CancelHeadlessDoom();

        animationPlayer.Play(clipName, false);

        OnDeathStarted?.Invoke();

        return true;
    }

    // =========================================================
    // UNITY
    // =========================================================

    private void Start()
    {
        Initialize();
    }

    private void Update()
    {
        if (!isReady)
            return;

        float dt = Time.deltaTime;

        animationPlayer.AnimationSpeed = animationSpeed * effectAnimationSpeedMultiplier;

        if (currentState == ZombieState.Walk &&
            data.GroundTrack != null)
        {
            animationPlayer.AnimationSpeed =
                GetGroundMotionAnimationRate() * effectAnimationSpeedMultiplier;
        }

        // Lần chuyển jump -> walk: không blend từ pose cuối của jump.
        animationPlayer.BlendDuration =
            noBlendNextTick ? 0f : blendDuration;

        float previousClipTime = animationPlayer.ClipTime;

        animationPlayer.Tick(dt);

        noBlendNextTick = false;

        // The compiled Reanim marks anim_eat as a 40-frame clip and has no
        // separate bite marker, so one completed clip loop is one chew.
        if (currentState == ZombieState.Eat)
            NotifyCompletedEatCycles(previousClipTime, animationPlayer.ClipTime);

        for (int i = 0; i < extraPlayers.Count; i++)
        {
            extraPlayers[i].AnimationSpeed =
                animationPlayer.AnimationSpeed;

            extraPlayers[i].Tick(dt);
        }

        OnTick(dt);

        // Animation cháy đen (boom).
        if (boomActive)
            TickBoomDeath(dt);

        // Cửa tử: mất đầu nhưng còn máu -> đếm ngược rồi tự chết.
        if (headlessDoomed && !IsDeadOrDying)
        {
            headlessDoomRemaining -= dt;

            if (headlessDoomRemaining <= 0f)
                ExpireHeadlessDoom();
        }

        // Tự động chuyển từ rụng đầu sang ngã xuống.
        if (headlessDeathPending)
        {
            headlessFallDelayRemaining -= dt;

            if (headlessFallDelayRemaining <= 0f)
            {
                FallHeadless();
            }
        }

        // Hoàn thành animation chết (clip Reanim). Boom death tự quản lý riêng.
        if (currentState == ZombieState.Dying &&
            !boomActive &&
            animationPlayer.IsFinished)
        {
            currentState = ZombieState.Dead;
            deadTimer = 0f;

            OnDeathFinished?.Invoke();
        }

        // Di chuyển theo Ground Track.
        // Chỉ cộng delta khi frame trước cũng đang ở CÙNG clip và thời gian đi tiến.
        // Frame đổi clip / phát lại clip (vd. nhảy xong -> Walk()) thì chỉ ghi nhận,
        // không cộng, vì thời gian trước thuộc clip khác.
        if (currentState == ZombieState.Walk &&
            data.GroundTrack != null)
        {
            ReanimData.ReanimClip clip = animationPlayer.CurrentClip;
            float time = animationPlayer.ClipTime;

            bool continuing =
                groundClip != null &&
                ReferenceEquals(clip, groundClip) &&
                time >= groundClipTime;

            if (continuing)
                ApplyGroundMotion(groundClipTime, time);

            groundClip = clip;
            groundClipTime = time;
        }
        else
        {
            groundClip = null;

            if (currentState == ZombieState.Walk &&
                moveWhileWalking)
            {
                transform.position +=
                    Vector3.left * (walkSpeed * animationSpeed * effectAnimationSpeedMultiplier * movementSpeedMultiplier * dt);
            }
        }

        partRenderer.Render();

        UpdateSorting();

        UpdateDeathFade(dt);
    }

    private void OnDestroy()
    {
        Cleanup();
    }

    private void NotifyCompletedEatCycles(float previousTime, float currentTime)
    {
        ReanimData.ReanimClip clip = animationPlayer.CurrentClip;
        if (clip == null || clip.Length <= 0 || currentTime <= previousTime)
            return;

        float framesPerCycle = clip.Length;
        int previousCycle = Mathf.FloorToInt(previousTime * data.Fps / framesPerCycle);
        int currentCycle = Mathf.FloorToInt(currentTime * data.Fps / framesPerCycle);

        for (int cycle = previousCycle; cycle < currentCycle; cycle++)
            OnEatCycleCompleted?.Invoke();
    }

    // =========================================================
    // INITIALIZE
    // =========================================================

    private void Initialize()
    {
        if (profile == null)
        {
            Debug.LogError("ZombieReanim: Chưa gán Profile.", this);
            return;
        }

        if (!profile.TryGetData(out data))
        {
            Debug.LogError(
                "ZombieReanim: Không thể load ReanimData.",
                this);
            return;
        }

        if (profile.AtlasTexture == null ||
            profile.SharedMaterial == null)
        {
            Debug.LogError(
                "ZombieReanim: Atlas Texture hoặc Material null.",
                this);
            return;
        }

        if (!data.Clips.ContainsKey(idleClip))
        {
            Debug.LogError(
                "ZombieReanim: Không tìm thấy clip '" +
                idleClip + "'.",
                this);
            return;
        }

        runtimeMaterial = new Material(profile.SharedMaterial);
        runtimeMaterial.mainTexture = profile.AtlasTexture;

        animationPlayer = new ReanimAnimationPlayer();

        animationPlayer.AnimationSpeed = animationSpeed;
        animationPlayer.BlendDuration = blendDuration;
        animationPlayer.Initialize(data);

        chosenWalkClip =
            randomWalkVariant &&
            UnityEngine.Random.value < 0.5f
                ? walkClip2
                : walkClip;

        animationPlayer.Play(ChooseIdleClip(), true);

        partRenderer = new ReanimPartRenderer();

        bool rendererInitialized = partRenderer.Initialize(
            animationPlayer,
            transform,
            runtimeMaterial,
            profile.PixelPerUnit,
            profile.GlobalScale,
            profile.AnchorToFeet,
            profile.PivotOffset,
            profile.ShadowImageId,
            profile.ShadowOffset,
            AllowedImageIds
        );

        if (!rendererInitialized)
        {
            Debug.LogError(
                "ZombieReanim: Renderer khởi tạo thất bại.",
                this);

            Cleanup();
            return;
        }

        referenceFrame = data.Clips[idleClip].start;
        currentHealth = maxHealth;

        // Tìm component máu để giết zombie khi hết thời gian cửa tử.
        health = GetComponentInParent<ZombieHealthRuntime>();
        if (health == null)
            health = GetComponentInChildren<ZombieHealthRuntime>();

        OnRendererReady();

        BuildPartRoles();
        ApplyInitialPartState();

        currentState = ZombieState.Idle;
        isReady = true;

        UpdateSorting();

        Debug.Log(
            "ZombieReanim: Khởi tạo thành công. Part count = " +
            partRenderer.PartCount,
            this);
    }

    // =========================================================
    // BUILD PART ROLES
    // =========================================================

    private void BuildPartRoles()
    {
        headParts.Clear();
        droppedArmParts.Clear();
        upperArmParts.Clear();
        heldItemParts.Clear();
        heldReplacedParts.Clear();

        bodyTrackName = DefaultBodyTrack;

        IReadOnlyList<string> names = partRenderer.PartNames;

        ZombiePartRole[] roles =
            new ZombiePartRole[names.Count];

        for (int i = 0; i < names.Count; i++)
        {
            string name = names[i];

            roles[i] = GetDefaultRoles(name);

            if (profile != null)
                roles[i] |= profile.GetPartRoles(name);

            if ((roles[i] & ZombiePartRole.Head) != 0)
                headParts.Add(name);

            if ((roles[i] & ZombiePartRole.DroppedArm) != 0)
                droppedArmParts.Add(name);

            if ((roles[i] & ZombiePartRole.HeldItem) != 0)
                heldItemParts.Add(name);

            if ((roles[i] & ZombiePartRole.HeldItemReplaces) != 0)
                heldReplacedParts.Add(name);

            if ((roles[i] & ZombiePartRole.UpperArm) != 0)
                upperArmParts.Add(name);

            if ((roles[i] & ZombiePartRole.Body) != 0)
                bodyTrackName = name;
        }

        sortEntries = new SortEntry[names.Count];

        int index = 0;

        // Các bộ phận không phải đầu.
        for (int i = 0; i < names.Count; i++)
        {
            if ((roles[i] & ZombiePartRole.Head) == 0)
                sortEntries[i].normalIndex = index++;
        }

        // Đầu nằm trên cùng.
        for (int i = 0; i < names.Count; i++)
        {
            if ((roles[i] & ZombiePartRole.Head) != 0)
                sortEntries[i].normalIndex = index++;
        }

        for (int i = 0; i < names.Count; i++)
        {
            sortEntries[i].renderer =
                partRenderer.GetPartRenderer(names[i]);

            bool raise =
                (roles[i] & ZombiePartRole.RaiseWhenEating) != 0;

            sortEntries[i].raiseWhenEating = raise;

            sortEntries[i].raisedIndex = raise
                ? index++
                : sortEntries[i].normalIndex;
        }
    }

    private void ApplyInitialPartState()
    {
        foreach (string name in heldReplacedParts)
            partRenderer.SetPartHidden(name, true);
    }

    // =========================================================
    // HELD ITEMS
    // =========================================================

    protected void DropHeldItems()
    {
        DropHeldItems(
            new Vector3(
                UnityEngine.Random.Range(-0.5f, 0.5f),
                UnityEngine.Random.Range(1.8f, 2.4f),
                0f),
            UnityEngine.Random.Range(-250f, 250f));
    }

    protected void ExcludeFromHeadParts(string track)
    {
        headParts.RemoveAll(n => string.Equals(n, track, StringComparison.OrdinalIgnoreCase));
    }

    protected void IncludeInHeadParts(string track)
    {
        if (!headParts.Exists(n => string.Equals(n, track, StringComparison.OrdinalIgnoreCase)))
            headParts.Add(track);
    }

    protected void DropHeldItems(
        Vector3 velocity,
        float angularVelocity)
    {
        if (heldItemParts.Count == 0)
            return;

        SpawnDebris(
            heldItemParts,
            velocity,
            angularVelocity,
            1.3f,
            0.5f);

        foreach (string name in heldItemParts)
            partRenderer.SetPartHidden(name, true);

        foreach (string name in heldReplacedParts)
            partRenderer.SetPartHidden(name, false);
    }

    /// <summary>Ẩn/hiện vật cầm (gậy...) mà không tạo mảnh bay.</summary>
    protected void SetHeldItemsHidden(bool hidden)
    {
        foreach (string name in heldItemParts)
            partRenderer.SetPartHidden(name, hidden);
    }

    /// <summary>Ẩn/hiện cẳng tay + bàn tay ngoài mà không tạo mảnh bay.</summary>
    protected void SetDroppedArmsHidden(bool hidden)
    {
        foreach (string name in droppedArmParts)
            partRenderer.SetPartHidden(name, hidden);
    }

    // =========================================================
    // SORTING
    // =========================================================

    private void UpdateSorting()
    {
        if (sortEntries == null)
            return;

        bool eating = currentState == ZombieState.Eat;

        float x = transform.position.x;

        ZombieLayerManager layerManager =
            ZombieLayerManager.Instance;

        for (int i = 0; i < sortEntries.Length; i++)
        {
            SortEntry entry = sortEntries[i];

            if (entry.renderer == null)
                continue;

            int index =
                eating && entry.raiseWhenEating
                    ? entry.raisedIndex
                    : entry.normalIndex;

            entry.renderer.sortingOrder =
                layerManager != null
                    ? layerManager.GetSortingOrder(
                        currentLane, index, x)
                    : ((int)currentLane * 1000) + index;
        }

        partRenderer.SetShadowSortingOrder(-5);
    }

    // =========================================================
    // PLAY ACTION
    // =========================================================

    private void PlayAction(
        string actionName,
        string fallbackClip,
        bool loop = true)
    {
        if (!isReady || animationPlayer == null)
            return;

        string clipName = fallbackClip;

        if (profile != null)
        {
            string extensionClip;

            if (profile.TryGetAnimationClip(
                actionName,
                out extensionClip) &&
                !string.IsNullOrEmpty(extensionClip))
            {
                clipName = extensionClip;
            }
        }

        animationPlayer.Play(clipName, loop);
    }

    // =========================================================
    // MOVEMENT / EATING
    // =========================================================

    private string ChooseIdleClip()
    {
        if (data != null &&
            !string.IsNullOrEmpty(idleClip2) &&
            data.Clips.ContainsKey(idleClip2) &&
            UnityEngine.Random.value < 0.5f)
        {
            return idleClip2;
        }

        return idleClip;
    }

    public void Idle()
    {
        if (!isReady || IsDeadOrDying)
            return;

        currentState = ZombieState.Idle;

        PlayAction("idle", ChooseIdleClip());
    }

    public void Walk()
    {
        if (!isReady || IsDeadOrDying)
            return;

        currentState = ZombieState.Walk;

        //PlayAction("walk", chosenWalkClip);
        PlayAction("walk", ResolveWalkClip(chosenWalkClip));
    }

    /// <summary>
    /// Chuyển sang walk ngay, không nội suy từ pose clip trước.
    /// Dùng sau khi nhảy: pose cuối của jump mang offset lớn,
    /// nếu blend sang walk thì zombie bị kéo lệch rồi giật lại.
    /// </summary>
    protected void WalkWithoutBlend()
    {
        if (!isReady || animationPlayer == null || IsDeadOrDying)
            return;

        noBlendNextTick = true;

        // Đặt trước Play để snapshot pose không bị blend.
        animationPlayer.BlendDuration = 0f;

        Walk();
    }

    public void SetWalkMotionSpeed(float speed)
    {
        requestedWalkSpeed = Mathf.Max(0f, speed);
    }

    public bool HasGroundMotion =>
        data != null && data.GroundTrack != null;

    private float GetGroundMotionAnimationRate()
    {
        ReanimData.ReanimClip clip =
            animationPlayer.CurrentClip;

        if (clip == null || clip.Length <= 0)
            return animationSpeed;

        float stride = GetGroundStride(clip);

        float scale =
            profile.GlobalScale.x / profile.PixelPerUnit;

        float speedAtRateOne =
            Mathf.Abs(stride) * scale * data.Fps / clip.Length;

        float targetSpeed =
            requestedWalkSpeed >= 0f
                ? requestedWalkSpeed
                : walkSpeed;

        if (speedAtRateOne <= 0.0001f)
            return animationSpeed;

        return animationSpeed * targetSpeed / speedAtRateOne;
    }

    private float GetGroundStride(ReanimData.ReanimClip clip)
    {
        return SampleGroundX(clip.end) -
               SampleGroundX(clip.start);
    }

    private float SampleGroundX(float frame)
    {
        ReanimData.ReanimTrack track = data.GroundTrack;

        if (track == null || track.frames.Length == 0)
            return 0f;

        int a = Mathf.Clamp(
            Mathf.FloorToInt(frame),
            0,
            track.frames.Length - 1);

        int b = Mathf.Min(a + 1, track.frames.Length - 1);

        return Mathf.Lerp(
            track.frames[a].x,
            track.frames[b].x,
            frame - a);
    }

    private float GetUnwrappedGroundX(
        float elapsedFrames,
        ReanimData.ReanimClip clip)
    {
        float length = Mathf.Max(1f, clip.Length);

        float loops = Mathf.Floor(elapsedFrames / length);

        float frameInLoop =
            Mathf.Repeat(elapsedFrames, length);

        float startX = SampleGroundX(clip.start);

        float stride = GetGroundStride(clip);

        return loops * stride +
               SampleGroundX(clip.start + frameInLoop) -
               startX;
    }

    private void ApplyGroundMotion(
        float previousTime,
        float currentTime)
    {
        ReanimData.ReanimClip clip =
            animationPlayer.CurrentClip;

        if (clip == null || clip.Length <= 0)
            return;

        float scale =
            profile.GlobalScale.x / profile.PixelPerUnit;

        float previous = GetUnwrappedGroundX(
            previousTime * data.Fps, clip);

        float current = GetUnwrappedGroundX(
            currentTime * data.Fps, clip);

        float delta = current - previous;

        Transform movementRoot =
            transform.parent != null
                ? transform.parent
                : transform;

        movementRoot.position +=
            Vector3.left * (delta * scale * movementSpeedMultiplier / Mathf.Max(0.0001f, effectAnimationSpeedMultiplier));
    }

    public void SetWalkVariant(bool second)
    {
        chosenWalkClip = second ? walkClip2 : walkClip;

        if (currentState == ZombieState.Walk)
            Walk();
    }

    public void StartEating()
    {
        if (!isReady || IsDeadOrDying)
            return;

        currentState = ZombieState.Eat;

        PlayAction("eat", eatClip);
    }

    public void StopEating()
    {
        if (currentState == ZombieState.Eat)
            Walk();
    }

    // =========================================================
    // 1. LOSE ARM - RỤNG TAY
    // =========================================================

    /// <summary>
    /// Rụng cẳng tay và bàn tay ngoài.
    /// Bắp tay chuyển thành tay cụt.
    /// Không reset animation hiện tại.
    /// </summary>
    public void LoseArm()
    {
        if (!isReady || armLost || IsDeadOrDying)
            return;

        armLost = true;

        SpawnDebris(
            droppedArmParts,
            new Vector3(
                UnityEngine.Random.Range(-0.55f, 0.25f),
                UnityEngine.Random.Range(2.4f, 3.0f),
                0f),
            UnityEngine.Random.Range(-240f, 240f),
            1.25f,
            0.4f);

        foreach (string name in droppedArmParts)
            partRenderer.SetPartHidden(name, true);

        foreach (string name in upperArmParts)
        {
            //partRenderer.SetPartImageOverride(
            //    name,
            //    ArmUpper2ImageId);
            partRenderer.SetPartImageOverride(name, ArmUpperLostImageId);
        }

        OnArmLostHook();

        OnArmLost?.Invoke();
    }

    // =========================================================
    // 2. DETACH HEAD - RỤNG ĐẦU
    // =========================================================

    /// <summary>
    /// Thực hiện hiệu ứng rụng đầu.
    /// Không chạy animation ngã, không đổi trạng thái Idle / Walk / Eat.
    /// Nếu không nằm trong quy trình chết: zombie rơi vào "cửa tử",
    /// sau headlessDoomTime giây sẽ tự chết dù máu còn.
    /// </summary>
    public void DetachHead()
    {
        if (!isReady ||
            headDetached ||
            currentState == ZombieState.Dying ||
            currentState == ZombieState.Dead ||
            deathLocked)
        {
            return;
        }

        headDetached = true;

        SpawnDebris(
            headParts,
            new Vector3(
                UnityEngine.Random.Range(0.9f, 1.4f),
                UnityEngine.Random.Range(4.2f, 5.0f),
                0f),
            UnityEngine.Random.Range(-420f, 420f),
            1.35f,
            0.45f,
            1f);

        foreach (string name in headParts)
            partRenderer.SetPartHidden(name, true);

        OnHeadDetachedHook();

        // Rụng đầu do đòn đánh thường -> vào cửa tử.
        if (headlessDoomEnabled && !suppressDoom)
        {
            headlessDoomed = true;
            headlessDoomRemaining = Mathf.Max(0f, headlessDoomTime);
        }
    }

    private void CancelHeadlessDoom()
    {
        headlessDoomed = false;
        headlessDoomRemaining = 0f;
    }

    /// <summary>
    /// Hết thời gian cửa tử: giết zombie dù máu còn và cho ngã xuống.
    /// </summary>
    private void ExpireHeadlessDoom()
    {
        headlessDoomed = false;

        // Đi qua quy trình chết của hệ thống máu (Unregister, onDeath, tắt collider).
        if (health != null && !health.IsDead)
            health.KillByHeadLoss();

        // Dự phòng nếu onDeath không được nối tới hàm chết của zombie.
        if (!IsDeadOrDying)
            DieHeadless();
    }

    // =========================================================
    // 3. FALL HEADLESS - NGÃ XUỐNG KHÔNG ĐẦU
    // =========================================================

    /// <summary>
    /// Chạy animation ngã xuống khi zombie đã rụng đầu.
    /// Không thực hiện hiệu ứng rụng đầu lần nữa.
    /// </summary>
    public void FallHeadless()
    {
        if (!isReady)
            return;

        if (!headDetached)
        {
            Debug.LogWarning(
                "ZombieReanim: Phải rụng đầu trước khi ngã.",
                this);

            return;
        }

        if (currentState == ZombieState.Dying ||
            currentState == ZombieState.Dead ||
            deathLocked)
        {
            return;
        }

        CancelHeadlessDoom();

        // Ghi nhận xem sự kiện chết đã được thông báo chưa.
        bool alreadyNotified = headlessDeathPending;

        headlessDeathPending = false;
        headlessFallDelayRemaining = 0f;

        // Các bộ phận đầu và vật cầm đã được xử lý trước đó.
        StartDeath(
            true,
            true,
            !alreadyNotified);
    }

    // =========================================================
    // DEATH API
    // =========================================================

    /// <summary>
    /// Chết khi còn đầu.
    /// </summary>
    public void Die()
    {
        BeginDeath(false);
    }

    /// <summary>
    /// Chết không đầu.
    /// Nếu đầu chưa rụng: rụng đầu, chờ headlessFallDelay rồi ngã.
    /// Nếu đầu đã rụng từ trước: ngã ngay.
    /// </summary>
    public virtual void DieHeadless()
    {
        BeginDeath(true);
    }

    private void BeginDeath(bool headless)
    {
        if (!isReady || IsDeadOrDying)
            return;

        // Đã vào quy trình chết thì hủy cửa tử.
        CancelHeadlessDoom();

        if (headless)
        {
            bool headAlreadyGone = headDetached;

            // Giai đoạn 1: Rụng đầu (không bật cửa tử vì đang chết).
            suppressDoom = true;
            DetachHead();
            suppressDoom = false;

            // Xử lý vật đang cầm.
            HandleHeldItemsOnDeath(true);

            // Đầu đã rụng từ trước (cửa tử / hết máu) hoặc không cần chờ -> ngã ngay.
            if (headAlreadyGone || headlessFallDelay <= 0f)
            {
                headlessDeathPending = false;
                headlessFallDelayRemaining = 0f;

                StartDeath(true, true, true);
                return;
            }

            // Chờ trước khi ngã.
            headlessDeathPending = true;
            headlessFallDelayRemaining = headlessFallDelay;

            OnDeathStarted?.Invoke();

            return;
        }

        StartDeath(false);
    }

    /// <summary>
    /// Bắt đầu animation ngã.
    /// </summary>
    private void StartDeath(
        bool headless,
        bool deathPartsAlreadyHandled = false,
        bool notifyDeathStarted = true)
    {
        CancelHeadlessDoom();

        if (!deathPartsAlreadyHandled)
        {
            if (headless || headDetached)
            {
                headless = true;

                suppressDoom = true;
                DetachHead();
                suppressDoom = false;
            }
            else
            {
                // Đầu dính theo thân khi chết còn đầu.
                partRenderer.SetAttachment(
                    headParts,
                    bodyTrackName,
                    referenceFrame);
            }

            HandleHeldItemsOnDeath(headless);
        }

        currentState = ZombieState.Dying;

        if (headless)
        {
            PlayAction(
                "deathHeadless",
                deathHeadlessClip,
                false);
        }
        else
        {
            PlayAction(
                "death",
                deathClip,
                false);
        }

        if (notifyDeathStarted)
            OnDeathStarted?.Invoke();
    }

    // =========================================================
    // 4. BOOM DEATH - CHÁY ĐEN (bom nổ, cherry bomb, jalapeno...)
    // =========================================================

    /// <summary>
    /// Chết cháy đen: zombie biến thành bóng đen xì, đầu cháy rơi xuống,
    /// thân vỡ vụn thành tro. Dùng sprite ZOMBIE_CHARRED* trong atlas.
    ///
    /// Hàm virtual: lớp con muốn hiệu ứng riêng thì override.
    /// Trong override có thể dùng lại các hàm hỗ trợ:
    ///   PrepareBoomDeath(), StartCharredSequence(), FinishBoomDeath(),
    ///   PlayCustomDeathAnimation(...), base.DieBoom().
    /// </summary>
    public virtual void DieBoom()
    {
        if (!isReady || IsDeadOrDying)
            return;

        if (profile == null || profile.AtlasTexture == null)
        {
            Debug.LogWarning(
                "ZombieReanim: Profile chưa có Atlas Texture, dùng animation chết thường.",
                this);

            Die();
            return;
        }

        if (!PrepareBoomDeath())
            return;

        // Ẩn cả hai lớp Shadow khi zombie chết do nổ.
        partRenderer.SetShadowVisible(false);

        StartCharredSequence();
    }

    /// <summary>
    /// Chuẩn bị chết cháy: hủy cửa tử, xử lý vật cầm, ẩn toàn bộ bộ phận Reanim,
    /// chuyển sang trạng thái Dying. Trả về false nếu không thể chết lúc này.
    /// </summary>
    protected bool PrepareBoomDeath()
    {
        if (!isReady || IsDeadOrDying)
            return false;

        CancelHeadlessDoom();

        deathLocked = false;
        headlessDeathPending = false;
        headlessFallDelayRemaining = 0f;

        // Nón / xô / gậy... văng ra theo logic của từng loại zombie.
        HandleHeldItemsOnDeath(true);

        // Ẩn toàn bộ bộ phận (shadow vẫn giữ).
        SetAllPartsHidden(true);
        boomUsed = true;

        currentState = ZombieState.Dying;

        return true;
    }

    /// <summary>
    /// Dựng và chạy sequence cháy đen bằng sprite. Gọi sau PrepareBoomDeath().
    /// </summary>
    protected bool StartCharredSequence()
    {
        if (!BuildCharredObjects())
        {
            // Không dựng được -> coi như chết luôn, tránh kẹt ở Dying.
            boomActive = false;
            currentState = ZombieState.Dead;
            deadTimer = 0f;
            OnDeathStarted?.Invoke();
            OnDeathFinished?.Invoke();
            return false;
        }

        float crumbleDuration =
            CharredBodyRects.Length / Mathf.Max(1f, profile.CharredCrumbleFps);

        boomTime = 0f;

        // Mốc an toàn: dù có lỗi gì cũng tự kết thúc.
        boomDuration =
            profile.CharredHoldTime +
            crumbleDuration +
            profile.CharredHeadDropDelay +
            4f;

        boomActive = true;
        charredAlpha = 1f;
        charredBodyFrame = -1;

        // Đầu đứng yên trên thân, chỉ rơi thẳng xuống sau khi thân thành tro.
        charredHeadPos = profile.CharredBodyOffset + profile.CharredHeadStart;
        charredHeadVelY = 0f;
        charredHeadGone = false;
        charredHeadBounced = false;
        charredHeadGoneTime = 0f;

        TickBoomDeath(0f);

        OnDeathStarted?.Invoke();

        return true;
    }

    /// <summary>Kết thúc animation cháy đen: chuyển sang Dead để chạy fade/destroy.</summary>
    protected void FinishBoomDeath()
    {
        if (!boomActive)
            return;

        boomActive = false;
        currentState = ZombieState.Dead;
        deadTimer = 0f;

        OnDeathFinished?.Invoke();
    }

    private void TickBoomDeath(float dt)
    {
        if (charredRoot == null)
        {
            FinishBoomDeath();
            return;
        }

        boomTime += dt;

        int frameCount = CharredBodyRects.Length;
        float crumbleDuration = frameCount / Mathf.Max(1f, profile.CharredCrumbleFps);
        float crumbleTime = boomTime - profile.CharredHoldTime;
        float k = Mathf.Clamp01(crumbleTime / crumbleDuration);

        // ---- Thân: đứng đen xì rồi cháy thành than vụn rơi xuống ----
        if (crumbleTime < 0f)
        {
            SetCharredBodyFrame(0);
        }
        else
        {
            int frame = Mathf.FloorToInt(crumbleTime * profile.CharredCrumbleFps);

            if (frame >= frameCount)
            {
                if (charredBodyRenderer != null)
                    charredBodyRenderer.enabled = false;
            }
            else
            {
                SetCharredBodyFrame(frame);
            }
        }

        // ---- Đống than dưới chân ----
        if (charredPile1Renderer != null)
        {
            bool show = crumbleTime >= 0f && !charredHeadGone;
            charredPile1Renderer.enabled = show;

            if (show)
            {
                float s = Mathf.Lerp(0.35f, 1f, k);
                charredPile1Renderer.transform.localScale =
                    new Vector3(s, s, 1f);
            }
        }

        if (charredPile2Renderer != null)
        {
            bool show = crumbleTime >= 0f && !charredHeadGone;
            charredPile2Renderer.enabled = show;

            if (show)
            {
                charredPile2Renderer.transform.localScale =
                    new Vector3(
                        Mathf.Lerp(0.5f, 1f, k),
                        Mathf.Max(0.05f, k),
                        1f);
            }
        }

        // ---- Đầu: đứng yên, chớp mắt 2 lần, rơi thẳng xuống, nảy 1 cái, rơi lại rồi ẩn cùng bãi tro ----
        if (charredHeadRenderer != null && !charredHeadGone)
        {
            float dropStart =
                profile.CharredHoldTime +
                crumbleDuration +
                profile.CharredHeadDropDelay;

            if (boomTime >= dropStart)
            {
                charredHeadVelY -= profile.CharredHeadGravity * dt;
                charredHeadPos.y += charredHeadVelY * dt;

                float landY =
                    profile.CharredBodyOffset.y + profile.CharredHeadLandY;

                if (charredHeadPos.y <= landY)
                {
                    charredHeadPos.y = landY;

                    if (!charredHeadBounced)
                    {
                        // Chạm đất lần 1: nảy lên 1 cái.
                        charredHeadBounced = true;
                        charredHeadVelY =
                            -charredHeadVelY * profile.CharredHeadBounce;
                    }
                    else
                    {
                        // Chạm đất lần 2: ẩn luôn đầu (kèm mắt) và bãi tro.
                        charredHeadGone = true;
                        charredHeadGoneTime = boomTime;

                        charredHeadRenderer.gameObject.SetActive(false);

                        if (charredPile1Renderer != null)
                            charredPile1Renderer.enabled = false;

                        if (charredPile2Renderer != null)
                            charredPile2Renderer.enabled = false;
                    }
                }
            }

            if (!charredHeadGone)
            {
                charredHeadRenderer.transform.localPosition =
                    new Vector3(
                        charredHeadPos.x / profile.PixelPerUnit,
                        charredHeadPos.y / profile.PixelPerUnit,
                        0f);

                UpdateCharredEyes(crumbleTime);
            }
        }

        ApplyCharredSorting();
        ApplyCharredAlpha();

        bool headFinished =
            charredHeadGone &&
            boomTime >= charredHeadGoneTime + profile.CharredEndPadding;

        if (headFinished || boomTime >= boomDuration)
            FinishBoomDeath();
    }

    /// <summary>
    /// Chớp mắt 2 lần trong lúc thân đang cháy vụn:
    /// mở -> khép hờ (EYES1) -> nhắm hẳn (EYES2) -> khép hờ -> mở.
    /// </summary>
    private void UpdateCharredEyes(float crumbleTime)
    {
        if (charredEyesRenderer == null)
            return;

        float duration = Mathf.Max(0.05f, profile.CharredBlinkDuration);

        Sprite sprite = null;

        for (int i = 0; i < 2; i++)
        {
            float start =
                profile.CharredBlinkStart +
                i * (duration + profile.CharredBlinkGap);

            float u = (crumbleTime - start) / duration;

            if (u >= 0f && u < 1f)
            {
                sprite = (u < 0.25f || u >= 0.75f)
                    ? charredEyesHalfSprite
                    : charredEyesClosedSprite;
                break;
            }
        }

        charredEyesRenderer.enabled = sprite != null;

        if (sprite != null)
            charredEyesRenderer.sprite = sprite;
    }

    private void SetCharredBodyFrame(int frame)
    {
        if (charredBodyRenderer == null ||
            charredBodySprites == null ||
            frame == charredBodyFrame)
        {
            return;
        }

        frame = Mathf.Clamp(frame, 0, charredBodySprites.Length - 1);

        charredBodyFrame = frame;
        charredBodyRenderer.sprite = charredBodySprites[frame];
        charredBodyRenderer.enabled = true;
    }

    private bool BuildCharredObjects()
    {
        if (profile == null || profile.AtlasTexture == null)
            return false;

        DestroyCharred();

        // Lấy sorting layer từ bộ phận zombie hiện có.
        charredSortingLayerId = 0;

        if (sortEntries != null)
        {
            for (int i = 0; i < sortEntries.Length; i++)
            {
                if (sortEntries[i].renderer != null)
                {
                    charredSortingLayerId =
                        sortEntries[i].renderer.sortingLayerID;
                    break;
                }
            }
        }

        charredRoot = new GameObject("CharredDeath");
        charredRoot.transform.SetParent(transform, false);
        charredRoot.transform.localPosition = Vector3.zero;
        charredRoot.transform.localRotation = Quaternion.identity;
        charredRoot.transform.localScale =
            new Vector3(
                profile.GlobalScale.x,
                profile.GlobalScale.y,
                1f);

        float ppu = profile.PixelPerUnit;
        Vector2 baseUnits = profile.CharredBodyOffset / ppu;

        // Đống tro (pivot: giữa-đáy).
        charredPile1Renderer = CreateCharredRenderer(
            "Pile1",
            MakeCharredSprite(CharredPile1Rect, new Vector2(0.5f, 0f)));

        charredPile1Renderer.transform.localPosition =
            new Vector3(baseUnits.x, baseUnits.y, 0f);

        charredPile2Renderer = CreateCharredRenderer(
            "Pile2",
            MakeCharredSprite(CharredPile2Rect, new Vector2(0.5f, 0f)));

        charredPile2Renderer.transform.localPosition =
            new Vector3(baseUnits.x, baseUnits.y, 0f);

        charredPile1Renderer.enabled = false;
        charredPile2Renderer.enabled = false;

        // Thân (pivot: giữa-đỉnh, đỉnh cố định, chân tan dần xuống đất).
        charredBodySprites = new Sprite[CharredBodyRects.Length];

        for (int i = 0; i < CharredBodyRects.Length; i++)
        {
            charredBodySprites[i] =
                MakeCharredSprite(CharredBodyRects[i], new Vector2(0.5f, 1f));
        }

        charredBodyRenderer = CreateCharredRenderer("Body", charredBodySprites[0]);

        charredBodyRenderer.transform.localPosition =
            new Vector3(
                baseUnits.x,
                (profile.CharredBodyOffset.y + CharredBodyHeight) / ppu,
                0f);

        // Đầu (pivot: tâm).
        charredHeadRenderer = CreateCharredRenderer(
            "Head",
            MakeCharredSprite(CharredHeadRect, new Vector2(0.5f, 0.5f)));

        // Mắt chớp: đặt đè lên đôi mắt trắng của đầu (là object con của đầu).
        charredEyesHalfSprite =
            MakeCharredSprite(CharredEyes1Rect, new Vector2(0.5f, 0.5f));

        charredEyesClosedSprite =
            MakeCharredSprite(CharredEyes2Rect, new Vector2(0.5f, 0.5f));

        charredEyesRenderer = CreateCharredRenderer("Eyes", charredEyesHalfSprite);
        charredEyesRenderer.transform.SetParent(
            charredHeadRenderer.transform, false);

        charredEyesRenderer.transform.localPosition =
            new Vector3(
                profile.CharredEyesOffset.x / ppu,
                profile.CharredEyesOffset.y / ppu,
                0f);

        charredEyesRenderer.enabled = false;

        ApplyCharredSorting();
        ApplyCharredAlpha();

        return true;
    }

    private Sprite MakeCharredSprite(int[] rect, Vector2 pivot)
    {
        Texture2D atlas = profile.AtlasTexture;
        float f = atlas.width / CharredAtlasSize;

        Rect r = new Rect(
            rect[0] * f,
            (CharredAtlasSize - rect[1] - rect[3]) * f,
            rect[2] * f,
            rect[3] * f);

        Sprite sprite = Sprite.Create(
            atlas,
            r,
            pivot,
            profile.PixelPerUnit * f,
            0,
            SpriteMeshType.FullRect);

        charredSprites.Add(sprite);

        return sprite;
    }

    private SpriteRenderer CreateCharredRenderer(string objectName, Sprite sprite)
    {
        GameObject go = new GameObject(objectName);
        go.transform.SetParent(charredRoot.transform, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = charredSortingLayerId;

        if (profile.SharedMaterial != null)
            sr.sharedMaterial = profile.SharedMaterial;

        return sr;
    }

    private int GetCharredSortingOrder(int index)
    {
        ZombieLayerManager layerManager = ZombieLayerManager.Instance;

        return layerManager != null
            ? layerManager.GetSortingOrder(
                currentLane, index, transform.position.x)
            : ((int)currentLane * 1000) + index;
    }

    private void ApplyCharredSorting()
    {
        if (charredRoot == null)
            return;

        if (charredPile1Renderer != null)
            charredPile1Renderer.sortingOrder = GetCharredSortingOrder(1);

        if (charredPile2Renderer != null)
            charredPile2Renderer.sortingOrder = GetCharredSortingOrder(2);

        if (charredBodyRenderer != null)
            charredBodyRenderer.sortingOrder = GetCharredSortingOrder(10);

        if (charredHeadRenderer != null)
            charredHeadRenderer.sortingOrder = GetCharredSortingOrder(60);

        if (charredEyesRenderer != null)
            charredEyesRenderer.sortingOrder = GetCharredSortingOrder(61);
    }

    private void SetCharredAlpha(float alpha)
    {
        charredAlpha = Mathf.Clamp01(alpha);
        ApplyCharredAlpha();
    }

    private void ApplyCharredAlpha()
    {
        Color c = new Color(1f, 1f, 1f, charredAlpha);

        if (charredBodyRenderer != null) charredBodyRenderer.color = c;
        if (charredHeadRenderer != null) charredHeadRenderer.color = c;
        if (charredEyesRenderer != null) charredEyesRenderer.color = c;
        if (charredPile1Renderer != null) charredPile1Renderer.color = c;
        if (charredPile2Renderer != null) charredPile2Renderer.color = c;
    }

    private void SetAllPartsHidden(bool hidden)
    {
        if (partRenderer == null)
            return;

        IReadOnlyList<string> names = partRenderer.PartNames;

        for (int i = 0; i < names.Count; i++)
            partRenderer.SetPartHidden(names[i], hidden);
    }

    private void DestroyCharred()
    {
        if (charredRoot != null)
        {
            if (Application.isPlaying)
                Destroy(charredRoot);
            else
                DestroyImmediate(charredRoot);
        }

        for (int i = 0; i < charredSprites.Count; i++)
        {
            if (charredSprites[i] == null)
                continue;

            if (Application.isPlaying)
                Destroy(charredSprites[i]);
            else
                DestroyImmediate(charredSprites[i]);
        }

        charredSprites.Clear();

        charredRoot = null;
        charredBodyRenderer = null;
        charredHeadRenderer = null;
        charredEyesRenderer = null;
        charredEyesHalfSprite = null;
        charredEyesClosedSprite = null;
        charredPile1Renderer = null;
        charredPile2Renderer = null;
        charredBodySprites = null;
        charredBodyFrame = -1;
    }

    // ---- Menu test: chuột phải vào component trong Inspector (khi đang Play) ----

    [ContextMenu("TEST: Boom Death (Play mode)")]
    private void ContextTestBoomDeath()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Hãy bấm Play trước khi test Boom Death.", this);
            return;
        }

        DieBoom();
    }

    [ContextMenu("TEST: Reset Zombie (Play mode)")]
    private void ContextTestReset()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Hãy bấm Play trước khi Reset.", this);
            return;
        }

        ResetZombie();
    }

    // =========================================================
    // HEALTH
    // =========================================================

    public void TakeDamage(
        float damage,
        bool removeHead = false)
    {
        if (!isReady || IsDeadOrDying)
            return;

        currentHealth -= damage;

        if (currentHealth <= 0f)
        {
            if (removeHead)
                DieHeadless();
            else
                Die();

            return;
        }

        if (!armLost && currentHealth <= armLostHealth)
            LoseArm();
    }

    // =========================================================
    // RESET ZOMBIE
    // =========================================================

    public void ResetZombie()
    {
        if (!isReady)
            return;

        foreach (GameObject go in debrisObjects)
        {
            if (go != null)
                Destroy(go);
        }

        debrisObjects.Clear();

        // Dọn boom death (nếu có).
        DestroyCharred();
        boomActive = false;
        boomTime = 0f;
        charredAlpha = 1f;

        partRenderer.ClearOverrides();
        partRenderer.SetAlpha(1f);

        if (boomUsed)
        {
            SetAllPartsHidden(false);
            boomUsed = false;
        }

        ApplyInitialPartState();

        armLost = false;
        headDetached = false;

        headlessDeathPending = false;
        headlessFallDelayRemaining = 0f;

        CancelHeadlessDoom();
        suppressDoom = false;

        deathLocked = false;
        destroyQueued = false;
        noBlendNextTick = false;

        deadTimer = 0f;
        currentHealth = maxHealth;

        currentState = ZombieState.Idle;

        PlayAction("idle", ChooseIdleClip());

        OnResetHook();
    }

    // =========================================================
    // DEBRIS
    // =========================================================

    protected void SpawnDebris(
        IList<string> trackNames,
        Vector3 velocity,
        float angularVelocity,
        float lifetime,
        float fadeTime,
        float groundLinger = 0f)
    {
        GameObject debris = partRenderer.SpawnDebris(
            trackNames,
            velocity,
            debrisGravity,
            angularVelocity,
            lifetime,
            fadeTime,
            groundLinger);

        if (debris != null)
            debrisObjects.Add(debris);
    }

    // =========================================================
    // DEATH FADE
    // =========================================================

    private void UpdateDeathFade(float dt)
    {
        if (currentState != ZombieState.Dead ||
            !fadeAfterDeath)
        {
            return;
        }

        deadTimer += dt;

        if (deadTimer <= lingerTime)
            return;

        float k = fadeDuration <= 0f
            ? 1f
            : Mathf.Clamp01(
                (deadTimer - lingerTime) / fadeDuration);

        partRenderer.SetAlpha(1f - k);

        // Mờ dần cả sprite cháy đen.
        if (charredRoot != null)
            SetCharredAlpha(1f - k);

        if (k >= 1f &&
            destroyAfterFade &&
            !destroyQueued)
        {
            destroyQueued = true;
            Destroy(gameObject);
        }
    }

    // =========================================================
    // CLEANUP
    // =========================================================

    private void Cleanup()
    {
        isReady = false;

        DestroyCharred();
        boomActive = false;

        if (partRenderer != null)
        {
            partRenderer.Dispose();
            partRenderer = null;
        }

        animationPlayer = null;

        extraPlayers.Clear();

        sortEntries = null;

        if (runtimeMaterial != null)
        {
            if (Application.isPlaying)
                Destroy(runtimeMaterial);
            else
                DestroyImmediate(runtimeMaterial);

            runtimeMaterial = null;
        }
    }

    public void SetAnimationSpeed(float speed)
    {
        animationSpeed = Mathf.Max(0f, speed);
    }
    public void SetSpeedMultipliers(float movementMultiplier, float animationMultiplier)
    {
        movementSpeedMultiplier = Mathf.Clamp01(movementMultiplier);
        effectAnimationSpeedMultiplier = Mathf.Clamp01(animationMultiplier);
    }
    public void SetFrozenTint(bool frozen)
    {
        if (partRenderer == null) return;
        partRenderer.SetPartsTint(frozen ? frozenTintColor : Color.white);
    }
}