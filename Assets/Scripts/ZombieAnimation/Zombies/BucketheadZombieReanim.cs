using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Buckethead Zombie = zombie thường + xô sắt (track anim_bucket).
///
/// Trạng thái xô:
/// BUCKET1 -> BUCKET2 -> BUCKET3 -> rơi xô.
///
/// - Chỉ mất tay: xô vẫn nằm trên đầu.
/// - Rụng đầu: xô ẩn, không tạo mảnh rơi riêng.
/// - Chết: xô ẩn, không tạo mảnh rơi riêng.
/// - Xô bị phá hoàn toàn: xô tạo debris và biến mất.
/// 
/// Không xử lý máu ở class này.
/// </summary>
public class BucketheadZombieReanim : BaseZombieReanim
{
    public enum BucketAnimation
    {
        Idle,
        Walk,
        Walk2,
        Eat,
        BucketNextStage,
        LoseArm,
        DetachHead,
        DieHeadlessFall,
        DieHeadless,
        Die
    }

    [Header("Xô sắt")]
    [Tooltip("Tên track xô trong zombie.reanim.compiled.reanim.json.")]
    [SerializeField] private string bucketTrack = "anim_bucket";

    [Tooltip("Ảnh xô hỏng cấp 1.")]
    [SerializeField]
    private string bucketImageDamaged1 =
        "IMAGE_REANIM_ZOMBIE_BUCKET2";

    [Tooltip("Ảnh xô hỏng cấp 2.")]
    [SerializeField]
    private string bucketImageDamaged2 =
        "IMAGE_REANIM_ZOMBIE_BUCKET3";

    [Header("Test bằng phím")]
    [SerializeField] private bool enableTestKeys = true;

    // Những ảnh riêng của Buckethead ngoài bộ ảnh zombie thông thường.
    private static readonly HashSet<string> bucketheadImageIds =
        new HashSet<string>(
            CommonZombieImageIds,
            StringComparer.OrdinalIgnoreCase)
        {
            "IMAGE_REANIM_ZOMBIE_BUCKET1",
            "IMAGE_REANIM_ZOMBIE_BUCKET2",
            "IMAGE_REANIM_ZOMBIE_BUCKET3"
        };

    // 0 = BUCKET1, 1 = BUCKET2, 2 = BUCKET3.
    private int bucketStage;

    // true khi xô đã rơi hoặc đã bị ẩn do rụng đầu/chết.
    private bool bucketLost;

    private bool walkSecondVariant;

    private Transform moveRoot;
    private Vector3 startPosition;
    private bool startCaptured;

    public event Action OnBucketLost;

    public bool HasBucket => !bucketLost;

    public int BucketStage => bucketStage;

    protected override HashSet<string> AllowedImageIds
    {
        get { return bucketheadImageIds; }
    }

    // =========================================================
    // INITIALIZE / RESET
    // =========================================================

    protected override void OnRendererReady()
    {
        bucketStage = 0;
        bucketLost = false;
    }

    protected override void OnResetHook()
    {
        bucketStage = 0;
        bucketLost = false;

        IncludeInHeadParts(bucketTrack);

        PartRenderer.SetPartHidden(bucketTrack, false);

        SetBucketImage("IMAGE_REANIM_ZOMBIE_BUCKET1");
    }

    private void CaptureStartPosition()
    {
        if (startCaptured)
            return;

        moveRoot = transform.parent != null
            ? transform.parent
            : transform;

        startPosition = moveRoot.position;
        startCaptured = true;
    }

    // =========================================================
    // BUCKET
    // =========================================================

    /// <summary>
    /// Chuyển trạng thái xô:
    /// BUCKET1 -> BUCKET2 -> BUCKET3 -> rơi xô.
    /// </summary>
    public void AdvanceBucketStage()
    {
        if (!IsReady ||
            bucketLost ||
            IsDeadOrDying ||
            HeadDetached)
        {
            return;
        }

        if (bucketStage >= 2)
        {
            DropBucket();
            return;
        }

        bucketStage++;

        if (bucketStage == 1)
        {
            SetBucketImage(bucketImageDamaged1);
        }
        else
        {
            SetBucketImage(bucketImageDamaged2);
        }
    }

    /// <summary>
    /// Làm xô rơi khỏi đầu và tạo debris.
    /// Chỉ gọi khi xô bị phá hoàn toàn.
    /// </summary>
    public void DropBucket()
    {
        if (!IsReady || bucketLost)
            return;

        bucketLost = true;

        // Đảm bảo mảnh xô rơi sử dụng sprite hư hỏng cấp cuối.
        if (bucketStage < 2)
        {
            bucketStage = 2;
            SetBucketImage(bucketImageDamaged2);
        }

        // Không để xô bị kéo theo đầu khi đầu rụng.
        ExcludeFromHeadParts(bucketTrack);

        SpawnDebris(
            new List<string> { bucketTrack },
            new Vector3(
                UnityEngine.Random.Range(0.6f, 1.2f),
                UnityEngine.Random.Range(3.0f, 3.8f),
                0f),
            UnityEngine.Random.Range(-360f, 360f),
            1.3f,
            0.5f);

        PartRenderer.SetPartHidden(bucketTrack, true);

        OnBucketLost?.Invoke();
    }

    /// <summary>
    /// Ẩn xô mà không tạo mảnh rơi.
    /// Dùng khi rụng đầu hoặc chết.
    /// </summary>
    public void HideBucket()
    {
        if (!IsReady || bucketLost)
            return;

        bucketLost = true;

        ExcludeFromHeadParts(bucketTrack);

        PartRenderer.SetPartHidden(bucketTrack, true);

        OnBucketLost?.Invoke();
    }

    private void SetBucketImage(string imageId)
    {
        if (!PartRenderer.SetPartImageOverride(bucketTrack, imageId))
        {
            Debug.LogWarning(
                "BucketheadZombieReanim: Không đổi được ảnh xô sang '" +
                imageId +
                "'. Kiểm tra track '" + bucketTrack +
                "' và ảnh có trong atlas.",
                this);

            return;
        }

        PartRenderer.Render();
    }

    // =========================================================
    // ARM / HEAD / DEATH HOOKS
    // =========================================================

    /// <summary>
    /// Mất tay không làm mất xô.
    /// Xô vẫn nằm trên đầu cho đến khi bị phá,
    /// rụng đầu hoặc zombie chết.
    /// </summary>
    protected override void OnArmLostHook()
    {
        // Cố ý để trống.
        // Không gọi HideBucket() ở đây.
    }

    /// <summary>
    /// Khi đầu rụng, xô biến mất cùng đầu.
    /// Tay còn lại sẽ rụng theo nếu chưa mất.
    /// </summary>
    protected override void OnHeadDetachedHook()
    {
        HideBucket();

        if (HasArm)
            LoseArm();
    }

    /// <summary>
    /// Khi zombie chết:
    /// - Ẩn xô, không tạo debris xô riêng.
    /// - Nếu tay chưa rụng thì làm rụng tay.
    /// - Sau đó giữ nguyên quy trình chết của BaseZombieReanim.
    /// </summary>
    protected override void HandleHeldItemsOnDeath(bool headless)
    {
        HideBucket();

        if (HasArm)
            LoseArm();

        base.HandleHeldItemsOnDeath(headless);
    }

    /// <summary>
    /// Nếu hệ thống khác gọi DieHeadless trực tiếp,
    /// vẫn đảm bảo xô được ẩn trước khi xử lý chết.
    /// </summary>
    public override void DieHeadless()
    {
        if (!IsReady || IsDeadOrDying)
            return;

        HideBucket();

        base.DieHeadless();
    }

    // =========================================================
    // PLAY ANIMATION
    // =========================================================

    /// <summary>
    /// Phát hành động mà không reset trạng thái xô,
    /// tay hoặc đầu.
    /// </summary>
    public void Play(BucketAnimation animation)
    {
        if (!IsReady)
            return;

        CaptureStartPosition();

        switch (animation)
        {
            case BucketAnimation.DetachHead:
            case BucketAnimation.DieHeadlessFall:
            case BucketAnimation.DieHeadless:
                HideBucket();
                break;
        }

        switch (animation)
        {
            case BucketAnimation.Idle:
                if (State != ZombieState.Idle)
                    Idle();
                break;

            case BucketAnimation.Walk:
                PlayWalk(false);
                break;

            case BucketAnimation.Walk2:
                PlayWalk(true);
                break;

            case BucketAnimation.Eat:
                if (State != ZombieState.Eat)
                    StartEating();
                break;

            case BucketAnimation.BucketNextStage:
                AdvanceBucketStage();
                break;

            case BucketAnimation.LoseArm:
                LoseArm();
                break;

            case BucketAnimation.DetachHead:
                DetachHead();
                break;

            case BucketAnimation.DieHeadlessFall:
                // Rụng đầu trước, sau đó ngã theo animation death
                // mà BaseZombieReanim đang được cấu hình sử dụng.
                DetachHead();
                DieHeadless();
                break;

            case BucketAnimation.DieHeadless:
                DieHeadless();
                break;

            case BucketAnimation.Die:
                Die();
                break;
        }
    }

    private void PlayWalk(bool second)
    {
        if (State == ZombieState.Walk &&
            walkSecondVariant == second)
        {
            return;
        }

        walkSecondVariant = second;

        SetWalkVariant(second);

        if (State != ZombieState.Walk)
            Walk();
    }

    /// <summary>
    /// Đưa zombie về trạng thái ban đầu:
    /// xô nguyên vẹn, đủ tay, đủ đầu và Idle.
    /// </summary>
    public void ResetToStart()
    {
        if (!IsReady)
            return;

        CaptureStartPosition();

        ResetZombie();

        moveRoot.position = startPosition;

        walkSecondVariant = false;
    }

    // =========================================================
    // TEST KEYS
    // =========================================================

    /*
     * 1: Idle
     * 2: Walk
     * 3: Walk2
     * 4: Eat
     * 5: Xô hỏng cấp tiếp theo
     *    BUCKET1 -> BUCKET2 -> BUCKET3 -> rơi
     * 6: Mất tay (xô vẫn còn)
     * 7: Rụng đầu
     * 8: Rụng đầu rồi chết
     * 9: Chết không đầu
     * 0: Chết thường
     * R: Reset
     */

    private static readonly BucketAnimation[] keyAnimations =
    {
        BucketAnimation.Idle,              // 1
        BucketAnimation.Walk,              // 2
        BucketAnimation.Walk2,             // 3
        BucketAnimation.Eat,               // 4
        BucketAnimation.BucketNextStage,   // 5
        BucketAnimation.LoseArm,           // 6
        BucketAnimation.DetachHead,        // 7
        BucketAnimation.DieHeadlessFall,   // 8
        BucketAnimation.DieHeadless,       // 9
        BucketAnimation.Die                // 0
    };

    protected override void OnTick(float dt)
    {
        // Nếu hệ thống khác gọi chết hoặc rụng đầu,
        // bảo đảm xô không còn hiển thị trên zombie.
        // Không kiểm tra !HasArm vì mất tay không làm mất xô.
        if (HasBucket && (HeadDetached || IsDeadOrDying))
            HideBucket();

        if (!enableTestKeys)
            return;

        for (int i = 0; i < keyAnimations.Length; i++)
        {
            if (DigitPressed(i))
            {
                Play(keyAnimations[i]);
                return;
            }
        }

        if (ResetPressed())
            ResetToStart();
    }

    private static bool DigitPressed(int index)
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var kb = UnityEngine.InputSystem.Keyboard.current;

        if (kb == null)
            return false;

        UnityEngine.InputSystem.Key[] keys =
        {
            UnityEngine.InputSystem.Key.Digit1,
            UnityEngine.InputSystem.Key.Digit2,
            UnityEngine.InputSystem.Key.Digit3,
            UnityEngine.InputSystem.Key.Digit4,
            UnityEngine.InputSystem.Key.Digit5,
            UnityEngine.InputSystem.Key.Digit6,
            UnityEngine.InputSystem.Key.Digit7,
            UnityEngine.InputSystem.Key.Digit8,
            UnityEngine.InputSystem.Key.Digit9,
            UnityEngine.InputSystem.Key.Digit0
        };

        return kb[keys[index]].wasPressedThisFrame;
#else
        KeyCode[] keys =
        {
            KeyCode.Alpha1,
            KeyCode.Alpha2,
            KeyCode.Alpha3,
            KeyCode.Alpha4,
            KeyCode.Alpha5,
            KeyCode.Alpha6,
            KeyCode.Alpha7,
            KeyCode.Alpha8,
            KeyCode.Alpha9,
            KeyCode.Alpha0
        };

        return Input.GetKeyDown(keys[index]);
#endif
    }

    private static bool ResetPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var kb = UnityEngine.InputSystem.Keyboard.current;

        return kb != null &&
               kb.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }
}