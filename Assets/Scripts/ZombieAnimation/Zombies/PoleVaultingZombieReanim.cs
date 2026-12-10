
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pole Vaulting Zombie = zombie dùng file reanim riêng.
///
/// CÓ GẬY  : chạy bằng clip run, có thể nhảy.
/// MẤT GẬY : đi bằng clip walk (zombie này không có walk2).
///
/// Shadow_1 và Shadow_2 được tự động tìm trong hierarchy.
/// Khi nhảy: ẩn Shadow.
/// Khi tiếp đất: hiện lại Shadow.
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

    [Tooltip("Clip đi bộ khi đã mất gậy.")]
    [SerializeField] private string walkAfterPoleClip = "walk";

    [Header("Tay cầm gậy")]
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

    [Header("Shadow khi nhảy")]
    [SerializeField] private string shadow1Name = "Shadow_1";
    [SerializeField] private string shadow2Name = "Shadow_2";

    private GameObject shadow1;
    private GameObject shadow2;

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

    private bool keepPoleOnDetach;
    private bool boomDeathInProgress;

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

    // =========================================================
    // SHADOW
    // =========================================================

    /// <summary>
    /// Tự tìm Shadow_1 và Shadow_2 trong toàn bộ hierarchy.
    /// true giúp tìm được cả GameObject đang inactive.
    /// </summary>
    private void FindShadowObjects()
    {
        Transform[] allTransforms = GetComponentsInChildren<Transform>(true);

        foreach (Transform child in allTransforms)
        {
            if (shadow1 == null && child.name == shadow1Name)
                shadow1 = child.gameObject;

            if (shadow2 == null && child.name == shadow2Name)
                shadow2 = child.gameObject;

            if (shadow1 != null && shadow2 != null)
                break;
        }
    }

    /// <summary>
    /// Ẩn hoặc hiện hai Shadow.
    /// Nếu chưa tìm thấy thì thử tìm lại.
    /// </summary>
    private void SetShadowsActive(bool active)
    {
        if (shadow1 == null || shadow2 == null)
            FindShadowObjects();

        if (shadow1 != null && shadow1.activeSelf != active)
            shadow1.SetActive(active);

        if (shadow2 != null && shadow2.activeSelf != active)
            shadow2.SetActive(active);
    }

    protected override void OnRendererReady()
    {
        hasPole = true;
        jumping = false;

        FindShadowObjects();
        SetShadowsActive(true);
    }

    protected override string ResolveWalkClip(string defaultWalkClip)
    {
        return hasPole ? runClip : walkAfterPoleClip;
    }

    // =========================================================
    // GẬY
    // =========================================================

    public void LosePole()
    {
        if (!IsReady || !hasPole || jumping)
            return;

        hasPole = false;

        DropHeldItems();

        OnPoleLost?.Invoke();

        if (State == ZombieState.Walk && !IsDeadOrDying)
            Walk();
    }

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

        // Tìm lại Shadow phòng trường hợp chúng được tạo muộn.
        FindShadowObjects();

        jumping = true;

        // Ẩn hai Shadow khi bắt đầu nhảy.
        SetShadowsActive(false);

        PlayClip(jumpClip, false, ZombieState.Jump);

        OnJumpStarted?.Invoke();

        return true;
    }

    // =========================================================
    // HOOKS
    // =========================================================

    protected override void OnArmLostHook()
    {
    }

    protected override void OnHeadDetachedHook()
    {
        if (keepPoleOnDetach || !hasPole || jumping)
            return;

        SetHoldingArmHidden(true);
        SetHeldItemsHidden(true);

        hasPole = false;
        OnPoleLost?.Invoke();
    }

    public override void DieHeadless()
    {
        bool prev = keepPoleOnDetach;
        keepPoleOnDetach = true;

        base.DieHeadless();

        keepPoleOnDetach = prev;
    }

    public override void DieBoom()
    {
        boomDeathInProgress = true;

        try
        {
            base.DieBoom();
        }
        finally
        {
            boomDeathInProgress = false;
        }
    }

    protected override void HandleHeldItemsOnDeath(bool headless)
    {
        if (boomDeathInProgress)
        {
            SetHeldItemsHidden(true);
            hasPole = false;
            jumping = false;

            SetShadowsActive(true);
            return;
        }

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

        SetShadowsActive(true);
    }

    protected override void OnResetHook()
    {
        hasPole = true;
        jumping = false;

        SetHeldItemsHidden(false);
        SetHoldingArmHidden(false);

        // Tìm lại và hiện Shadow sau khi reset.
        shadow1 = null;
        shadow2 = null;

        FindShadowObjects();
        SetShadowsActive(true);
    }

    // =========================================================
    // ROOT DI CHUYỂN
    // =========================================================

    private Transform moveRootCache;
    private Vector3 startPos;
    private bool startCaptured;

    private Transform GetMoveRoot()
    {
        if (moveRootCache == null)
            moveRootCache = transform.parent != null ? transform.parent : transform;

        return moveRootCache;
    }

    private void CaptureStart()
    {
        if (startCaptured)
            return;

        startPos = GetMoveRoot().position;
        startCaptured = true;
    }

    // =========================================================
    // PHÁT ANIMATION
    // =========================================================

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
                DetachHead();
                break;

            case PoleAnimation.DieHeadlessFall:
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

    public void ResetToStart()
    {
        if (!IsReady)
            return;

        CaptureStart();

        ResetZombie();

        GetMoveRoot().position = startPos;
    }

    // =========================================================
    // TICK + TEST PHÍM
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
        if (jumping && State == ZombieState.Jump)
        {
            float frame = CurrentClipFrame;
            float length = CurrentClipLengthFrames;

            bool reachedEnd =
                CurrentClipFinished ||
                (length > 2f && frame >= length - 2f);

            if (reachedEnd)
                FinishJump();
        }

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

    private void FinishJump()
    {
        if (!jumping)
            return;

        jumping = false;

        DiscardPole();

        float scale = Profile.GlobalScale.x / Profile.PixelPerUnit;
        float shift = jumpLandingShift * scale;

        GetMoveRoot().position += Vector3.left * shift;

        WalkWithoutBlend();

        // Tiếp đất: bật lại hai Shadow.
        SetShadowsActive(true);

        OnJumpFinished?.Invoke();
    }

    // =========================================================
    // INPUT
    // =========================================================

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
