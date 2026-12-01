using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pole Vaulting Zombie = zombie dùng file reanim riêng.
///
/// CÓ GẬY  : chạy bằng clip run, có thể nhảy.
/// MẤT GẬY : đi bằng clip walk bình thường.
///
/// Lưu ý:
/// - Mất tay KHÔNG làm mất gậy.
/// - Mất gậy rồi thì mất tay cũng không làm gậy xuất hiện lại.
/// - Chỉ LosePole hoặc nhảy xong mới làm mất gậy.
/// - Khi chết, xử lý gậy theo trạng thái hasPole hiện tại.
/// - Rụng đầu (mọi nguyên nhân) khi đang cầm gậy: ẩn tay cầm gậy + ẩn gậy
///   NGAY LÚC RỤNG ĐẦU (xử lý trong OnHeadDetachedHook).
/// - Ngoại lệ: luồng chết mất đầu (DieHeadless) giữ logic cũ,
///   gậy rơi thành mảnh bay trong HandleHeldItemsOnDeath.
///
/// Yêu cầu: BaseZombieReanim phải có SetHeldItemsHidden(bool)
/// và SetDroppedArmsHidden(bool).
/// </summary>
public class PoleVaultingZombieReanim : BaseZombieReanim
{
    public enum PoleAnimation
    {
        Idle,
        Run,
        Jump,
        Walk,
        Eat,
        LoseArm,
        DetachHead,
        DieHeadlessFall,
        DieHeadless,
        Die
    }

    [Header("Gậy (Pole)")]
    [SerializeField] private string poleTrack = "Zombie_polevaulter_pole";
    [SerializeField] private string runClip = "run";
    [SerializeField] private string jumpClip = "jump";

    [Header("Tay cầm gậy (ẩn khi rụng đầu lúc còn gậy)")]
    [Tooltip("Tên track cần ẩn cùng gậy. Chỉnh trong Inspector nếu tay vẫn còn hiện.")]
    [SerializeField]
    private string[] holdingArmTracks =
    {
        "Zombie_polevaulter_outerarm_lower",
        "Zombie_outerarm_hand",
        "Zombie_polevaulter_innerhand",
        "Zombie_polevaulter_innerarm_lower"
    };

    [Header("Nhảy")]
    [SerializeField] private float jumpLandingShift = 79.7f;

    [Header("Test bằng phím")]
    [SerializeField] private bool enableTestKeys = true;

    private static readonly HashSet<string> poleZombieImageIds =
        new HashSet<string>(CommonZombieImageIds, StringComparer.OrdinalIgnoreCase)
    {
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_BODY1",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_BODY2",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_HEAD",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_INNERARM_LOWER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_INNERARM_UPPER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_INNERHAND",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_INNERLEG_FOOT",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_INNERLEG_LOWER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_INNERLEG_TOE",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_INNERLEG_UPPER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERARM_LOWER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERARM_UPPER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERARM_UPPER2",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERLEG_FOOT",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERLEG_LOWER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERLEG_TOE",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERLEG_UPPER",
        "IMAGE_REANIM_ZOMBIE_POLEVAULTER_POLE"
    };

    private bool hasPole = true;
    private bool jumping;

    // Bật khi rụng đầu nằm trong luồng chết -> không ẩn gậy sớm,
    // để HandleHeldItemsOnDeath xử lý (gậy rơi thành mảnh bay).
    private bool keepPoleOnDetach;

    public bool HasPole => hasPole;
    public bool IsJumping => jumping;

    public event Action OnPoleLost;
    public event Action OnJumpStarted;
    public event Action OnJumpFinished;

    protected override HashSet<string> AllowedImageIds
    {
        get { return poleZombieImageIds; }
    }

    protected override string ArmUpperLostImageId
    {
        get { return "IMAGE_REANIM_ZOMBIE_POLEVAULTER_OUTERARM_UPPER2"; }
    }

    protected override ZombiePartRole GetDefaultRoles(string trackName)
    {
        switch (trackName.ToLowerInvariant())
        {
            case "zombie_polevaulter_pole":
                return ZombiePartRole.HeldItem;

            case "zombie_polevaulter_outerarm_lower":
            case "zombie_outerarm_hand":
                return ZombiePartRole.DroppedArm | ZombiePartRole.RaiseWhenEating;

            case "zombie_polevaulter_outerarm_upper":
                return ZombiePartRole.UpperArm;

            case "zombie_polevaulter_body1":
                return ZombiePartRole.Body;

            default:
                return base.GetDefaultRoles(trackName);
        }
    }

    protected override void OnRendererReady()
    {
        hasPole = true;
        jumping = false;
    }

    // Còn gậy -> run. Mất gậy -> walk bình thường.
    protected override string ResolveWalkClip(string defaultWalkClip)
    {
        return hasPole ? runClip : defaultWalkClip;
    }

    // =========================================================
    // GẬY
    // =========================================================

    /// <summary>
    /// Chủ động làm mất gậy.
    /// Chỉ gọi khi thực sự muốn gậy rơi khỏi zombie.
    /// Mất tay không gọi hàm này.
    /// </summary>
    public void LosePole()
    {
        if (!IsReady || !hasPole || jumping)
            return;

        hasPole = false;

        // Gậy rơi như một vật cầm tay.
        DropHeldItems();

        OnPoleLost?.Invoke();

        // Đang chạy -> chuyển sang walk thường.
        if (State == ZombieState.Walk && !IsDeadOrDying)
            Walk();
    }

    /// <summary>
    /// Ẩn/hiện toàn bộ tay cầm gậy (theo role + theo danh sách track).
    /// </summary>
    private void SetHoldingArmHidden(bool hidden)
    {
        SetDroppedArmsHidden(hidden);

        if (holdingArmTracks == null)
            return;

        foreach (string track in holdingArmTracks)
        {
            if (!string.IsNullOrEmpty(track))
                PartRenderer.SetPartHidden(track, hidden);
        }
    }

    /// <summary>
    /// Ẩn gậy mà không tạo mảnh bay.
    /// Dùng sau khi nhảy xong hoặc khi ăn.
    /// </summary>
    private void DiscardPole()
    {
        if (!hasPole)
            return;

        hasPole = false;
        SetHeldItemsHidden(true);

        OnPoleLost?.Invoke();
    }

    // =========================================================
    // NHẢY
    // =========================================================

    public bool Jump()
    {
        if (!IsReady || !hasPole || jumping || IsDeadOrDying)
            return false;

        jumping = true;

        PlayClip(jumpClip, false, ZombieState.Jump);

        OnJumpStarted?.Invoke();

        return true;
    }

    private void FinishJump()
    {
        jumping = false;

        // Nhảy xong thì bỏ gậy.
        DiscardPole();

        // Bù khoảng thân đã dịch trong clip jump.
        Transform moveRoot =
            transform.parent != null ? transform.parent : transform;

        float scale = Profile.GlobalScale.x / Profile.PixelPerUnit;

        moveRoot.position += Vector3.left * (jumpLandingShift * scale);

        Walk();

        OnJumpFinished?.Invoke();
    }

    // =========================================================
    // HOOKS
    // =========================================================

    /// <summary>
    /// Cố ý không làm gì khi mất tay.
    ///
    /// Quan trọng:
    /// - Không gọi LosePole().
    /// - Không gọi DropHeldItems().
    /// - Không thay đổi hasPole.
    ///
    /// Nếu zombie còn gậy trước khi mất tay thì sau khi mất tay
    /// vẫn còn gậy.
    ///
    /// Nếu zombie đã mất gậy từ trước thì vẫn không có gậy.
    /// </summary>
    protected override void OnArmLostHook()
    {
        // Không xử lý gậy ở đây.
        // Việc mất tay và việc mất gậy là hai trạng thái độc lập.
    }

    /// <summary>
    /// Gọi bên trong DetachHead() cho mọi nguyên nhân rụng đầu
    /// (bị bắn, hết cửa tử, phím test...).
    /// Đang cầm gậy -> ẩn tay cầm gậy + ẩn gậy ngay lúc rụng đầu.
    /// Không cầm gậy -> chỉ rụng đầu.
    /// </summary>
    protected override void OnHeadDetachedHook()
    {
        if (keepPoleOnDetach || !hasPole || jumping)
            return;

        SetHoldingArmHidden(true);   // tay cầm gậy
        SetHeldItemsHidden(true);    // gậy

        hasPole = false;
        OnPoleLost?.Invoke();
    }

    /// <summary>
    /// Luồng chết mất đầu giữ logic cũ: rụng đầu không ẩn gậy sớm.
    /// </summary>
    public override void DieHeadless()
    {
        bool prev = keepPoleOnDetach;
        keepPoleOnDetach = true;

        base.DieHeadless();

        keepPoleOnDetach = prev;
    }

    protected override void HandleHeldItemsOnDeath(bool headless)
    {
        // Xử lý gậy khi zombie chết theo trạng thái hasPole hiện tại.
        if (hasPole && !jumping)
        {
            hasPole = false;
            DropHeldItems();
            OnPoleLost?.Invoke();
        }
        else
        {
            SetHeldItemsHidden(true);
            hasPole = false;
        }

        jumping = false;
    }

    protected override void OnResetHook()
    {
        hasPole = true;
        jumping = false;

        // Hiện lại gậy và tay cầm gậy (ResetZombie đã ClearOverrides).
        SetHeldItemsHidden(false);
        SetHoldingArmHidden(false);
    }

    // =========================================================
    // PHÁT ANIMATION
    // =========================================================

    private Transform moveRootCache;
    private Vector3 startPos;
    private bool startCaptured;

    private void CaptureStart()
    {
        if (startCaptured)
            return;

        moveRootCache =
            transform.parent != null ? transform.parent : transform;

        startPos = moveRootCache.position;

        startCaptured = true;
    }

    public void Play(PoleAnimation animation)
    {
        if (!IsReady)
            return;

        CaptureStart();

        switch (animation)
        {
            case PoleAnimation.Idle:
                if (State != ZombieState.Idle)
                    Idle();
                break;

            case PoleAnimation.Run:
                // Chỉ dùng để test khôi phục trạng thái có gậy.
                if (!hasPole)
                {
                    hasPole = true;
                    SetHeldItemsHidden(false);
                }

                if (!jumping)
                    Walk();
                break;

            case PoleAnimation.Jump:
                Jump();
                break;

            case PoleAnimation.Walk:
                if (jumping)
                    break;

                if (hasPole)
                    LosePole();
                else if (State != ZombieState.Walk)
                    Walk();
                break;

            case PoleAnimation.Eat:
                if (State != ZombieState.Eat)
                    StartEating();
                break;

            case PoleAnimation.LoseArm:
                LoseArm();
                break;

            case PoleAnimation.DetachHead:
                // Logic ẩn tay + gậy nằm trong OnHeadDetachedHook.
                DetachHead();
                break;

            case PoleAnimation.DieHeadlessFall:
                // Giữ nguyên luồng chết mất đầu cũ.
                keepPoleOnDetach = true;
                DetachHead();
                keepPoleOnDetach = false;

                DieHeadless();
                break;

            case PoleAnimation.DieHeadless:
                DieHeadless();
                break;

            case PoleAnimation.Die:
                Die();
                break;
        }
    }

    /// <summary>
    /// Reset về trạng thái ban đầu:
    /// có gậy, đủ tay, đủ đầu, idle.
    /// </summary>
    public void ResetToStart()
    {
        if (!IsReady)
            return;

        CaptureStart();

        ResetZombie();

        moveRootCache.position = startPos;
    }

    // =========================================================
    // TICK + TEST PHÍM
    //
    // 1 Idle
    // 2 Run (có gậy)
    // 3 Jump
    // 4 Walk (mất gậy)
    // 5 Eat
    // 6 Mất tay
    // 7 Rụng đầu
    // 8 Chết mất đầu (rụng đầu rồi ngã)
    // 9 Chết mất đầu
    // 0 Chết thường
    // R Reset
    // =========================================================

    private static readonly PoleAnimation[] keyAnimations =
    {
        PoleAnimation.Idle,
        PoleAnimation.Run,
        PoleAnimation.Jump,
        PoleAnimation.Walk,
        PoleAnimation.Eat,
        PoleAnimation.LoseArm,
        PoleAnimation.DetachHead,
        PoleAnimation.DieHeadlessFall,
        PoleAnimation.DieHeadless,
        PoleAnimation.Die
    };

    protected override void OnTick(float dt)
    {
        // Nhảy xong -> bỏ gậy, chuyển sang walk.
        if (jumping &&
            State == ZombieState.Jump &&
            CurrentClipFinished)
        {
            FinishJump();
        }

        // Đang ăn thì bỏ gậy.
        if (hasPole && !jumping && State == ZombieState.Eat)
        {
            DiscardPole();
        }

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

        return kb != null && kb.rKey.wasPressedThisFrame;

#else

        return Input.GetKeyDown(KeyCode.R);

#endif
    }
}