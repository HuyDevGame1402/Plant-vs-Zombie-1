using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Conehead Zombie = zombie thường + nón giao thông (track anim_cone).
/// File này chỉ lo ANIMATION / hình ảnh, không tính máu.
///
///  - Dùng chung zombie.reanim.compiled + atlas với Normal Zombie.
///  - Nón có 3 trạng thái ảnh: CONE1 (nguyên vẹn) -> CONE2 (hỏng 1) -> CONE3 (hỏng 2).
///    Gọi AdvanceHelmetStage() để chuyển trạng thái kế; ở trạng thái cuối gọi tiếp thì nón rơi.
///  - Nón vỡ (phím 5) bay ra bằng sprite hư hỏng cuối (CONE3).
///  - Mất tay / rụng đầu / chết: nón chỉ bị ẨN (không bay, không đi theo đầu),
///    nên lúc đó zombie không còn đội nón.
///
/// Test: public void Play(ConeAnimation) hoặc bấm phím số (xem bảng ở OnTick).
/// </summary>
public class ConeheadZombieReanim : BaseZombieReanim
{
    /// <summary>Danh sách animation / hành động có thể phát (tham số truyền vào Play).</summary>
    public enum ConeAnimation
    {
        Idle,
        Walk,
        Walk2,
        Eat,
        HelmetNextStage,
        LoseArm,
        DetachHead,
        DieHeadlessFall,   // đầu rụng + ngã ngay
        DieHeadless,       // đầu rụng, đứng loạng choạng rồi mới ngã
        DieRare
    }

    [Header("Nón (Cone)")]

    [Tooltip("Track của nón trong zombie.reanim.")]
    [SerializeField] private string coneTrack = "anim_cone";

    [SerializeField] private string coneImageDamaged1 = "IMAGE_REANIM_ZOMBIE_CONE2";
    [SerializeField] private string coneImageDamaged2 = "IMAGE_REANIM_ZOMBIE_CONE3";

    [Header("Chết hiếm")]
    [SerializeField] private string rareDeathClip = "superlongdeath";

    [Header("Test bằng phím (tắt khi chạy game thật)")]
    [SerializeField] private bool enableTestKeys = true;

    private static readonly HashSet<string> coneZombieImageIds =
        new HashSet<string>(CommonZombieImageIds, StringComparer.OrdinalIgnoreCase)
    {
        "IMAGE_REANIM_ZOMBIE_CONE1",
        "IMAGE_REANIM_ZOMBIE_CONE2",
        "IMAGE_REANIM_ZOMBIE_CONE3"
    };

    private int helmetStage;      // 0 = CONE1, 1 = CONE2, 2 = CONE3
    private bool helmetLost;

    /// <summary>Invoked once when the cone falls off.</summary>
    public event Action OnHelmetLost;

    public bool HasHelmet => !helmetLost;

    /// <summary>0 = nguyên vẹn, 1 = hỏng 1, 2 = hỏng 2.</summary>
    public int HelmetStage => helmetStage;

    protected override HashSet<string> AllowedImageIds
    {
        get { return coneZombieImageIds; }
    }

    // anim_cone đã là role Head trong lớp cha nên không cần override GetDefaultRoles.

    protected override void OnRendererReady()
    {
        helmetStage = 0;
        helmetLost = false;
    }

    // =========================================================
    // NÓN
    // =========================================================

    /// <summary>
    /// Chuyển nón sang trạng thái hỏng kế tiếp (CONE1 -> CONE2 -> CONE3).
    /// Đang ở CONE3 mà gọi tiếp thì nón rơi.
    /// </summary>
    public void AdvanceHelmetStage()
    {
        if (!IsReady || helmetLost || IsDeadOrDying || HeadDetached)
            return;

        if (helmetStage >= 2)
        {
            DropHelmet();
            return;
        }

        helmetStage++;
        SetConeImage(helmetStage == 1 ? coneImageDamaged1 : coneImageDamaged2);
    }

    /// <summary>Cho nón bay ra rơi xuống (sprite hư hỏng cuối). Chỉ dùng khi nón vỡ ở phím 5.</summary>
    public void DropHelmet()
    {
        if (!IsReady || helmetLost)
            return;

        helmetLost = true;

        // Nón rơi luôn là sprite hư hỏng cuối, dù bị tháo ra ở trạng thái nào.
        if (helmetStage < 2)
        {
            helmetStage = 2;
            SetConeImage(coneImageDamaged2);
        }

        // Nón rơi riêng, không đi cùng đầu.
        ExcludeFromHeadParts(coneTrack);

        SpawnDebris(
            new List<string> { coneTrack },
            new Vector3(
                UnityEngine.Random.Range(0.6f, 1.2f),   // bay sang PHẢI (đạn bay từ trái qua)
                UnityEngine.Random.Range(3.0f, 3.8f),
                0f),
            UnityEngine.Random.Range(-360f, 360f),
            1.3f,
            0.5f);

        PartRenderer.SetPartHidden(coneTrack, true);

        OnHelmetLost?.Invoke();
    }

    /// <summary>
    /// Ẩn nón ngay lập tức, KHÔNG có mảnh bay. Dùng khi mất tay / rụng đầu / chết.
    /// </summary>
    public void HideHelmet()
    {
        if (!IsReady || helmetLost)
            return;

        helmetLost = true;

        // Không để nón đi theo đầu khi đầu rụng.
        ExcludeFromHeadParts(coneTrack);

        PartRenderer.SetPartHidden(coneTrack, true);
    }

    private void SetConeImage(string imageId)
    {
        if (!PartRenderer.SetPartImageOverride(coneTrack, imageId))
        {
            Debug.LogWarning(
                "ConeheadZombieReanim: Không đổi được ảnh nón sang '" + imageId +
                "'. Kiểm tra track '" + coneTrack + "' và ảnh có trong atlas.",
                this);
            return;
        }

        // Vẽ lại ngay để ảnh mới có hiệu lực trước khi tạo mảnh rơi.
        PartRenderer.Render();
    }

    // ---------------------------------------------------------
    // Các hook dưới đây đều được BaseZombieReanim thực sự gọi,
    // nên Conehead đi đúng logic rụng đầu / chết của zombie thường.
    // ---------------------------------------------------------

    /// <summary>Mất tay (bất kể ai gọi LoseArm): nón biến mất.</summary>
    protected override void OnArmLostHook()
    {
        HideHelmet();
    }

    /// <summary>Rụng đầu (bất kể ai gọi DetachHead): nón biến mất và tay ngoài rụng theo.</summary>
    protected override void OnHeadDetachedHook()
    {
        HideHelmet();

        if (HasArm)
            LoseArm();
    }

    /// <summary>
    /// Gọi trong mọi kiểu chết (Die / DieHeadless / ngã sau cửa tử):
    /// nón biến mất, tay ngoài còn thì rụng, rồi mới xử lý như zombie thường.
    /// </summary>
    protected override void HandleHeldItemsOnDeath(bool headless)
    {
        HideHelmet();

        if (HasArm)
            LoseArm();

        base.HandleHeldItemsOnDeath(headless);
    }

    protected override void OnResetHook()
    {
        helmetStage = 0;
        helmetLost = false;

        IncludeInHeadParts(coneTrack);
        PartRenderer.SetPartHidden(coneTrack, false);
    }

    // =========================================================
    // PHÁT ANIMATION (tham số truyền vào)
    // =========================================================

    private Transform moveRoot;
    private Vector3 startPos;
    private bool startCaptured;

    private void CaptureStart()
    {
        if (startCaptured)
            return;

        moveRoot = transform.parent != null ? transform.parent : transform;
        startPos = moveRoot.position;
        startCaptured = true;
    }

    private bool walkSecondVariant;

    /// <summary>
    /// Phát một animation / hành động. KHÔNG reset zombie: trạng thái nón, tay, đầu
    /// và animation đang chạy được giữ nguyên. Muốn về ban đầu thì gọi ResetToStart().
    /// </summary>
    public void Play(ConeAnimation animation)
    {
        if (!IsReady)
            return;

        CaptureStart();

        // Nón chỉ ẨN (không bay theo đầu) trước khi đầu rụng / zombie chết.
        switch (animation)
        {
            case ConeAnimation.DetachHead:
            case ConeAnimation.DieHeadlessFall:
            case ConeAnimation.DieHeadless:
            case ConeAnimation.DieRare:
                HideHelmet();
                break;
        }

        switch (animation)
        {
            case ConeAnimation.Idle:
                if (State != ZombieState.Idle)
                    Idle();
                break;

            case ConeAnimation.Walk:
                PlayWalk(false);
                break;

            case ConeAnimation.Walk2:
                PlayWalk(true);
                break;

            case ConeAnimation.Eat:
                if (State != ZombieState.Eat)
                    StartEating();
                break;

            case ConeAnimation.HelmetNextStage:
                AdvanceHelmetStage();
                break;

            case ConeAnimation.LoseArm:
                LoseArm();
                break;

            case ConeAnimation.DetachHead:
                DetachHead();
                break;

            case ConeAnimation.DieHeadlessFall:
                // Đầu rụng trước, sau đó ngã ngay (đầu đã mất nên không chờ).
                DetachHead();
                DieHeadless();
                break;

            case ConeAnimation.DieHeadless:
                DieHeadless();
                break;

            case ConeAnimation.DieRare:
                if (Data != null && Data.Clips.ContainsKey(rareDeathClip))
                {
                    DetachHead();
                    PlayCustomDeathAnimation(rareDeathClip);
                }
                else
                {
                    Debug.LogWarning(
                        "ConeheadZombieReanim: Không có clip '" + rareDeathClip + "'.",
                        this);
                }
                break;
        }
    }

    private void PlayWalk(bool second)
    {
        // Đang đúng kiểu đi đó rồi thì không restart animation.
        if (State == ZombieState.Walk && walkSecondVariant == second)
            return;

        walkSecondVariant = second;
        SetWalkVariant(second);

        if (State != ZombieState.Walk)
            Walk();
    }

    /// <summary>Đưa zombie về trạng thái ban đầu (nón nguyên, đủ tay, đủ đầu, idle).</summary>
    public void ResetToStart()
    {
        if (!IsReady)
            return;

        CaptureStart();

        ResetZombie();
        moveRoot.position = startPos;
        walkSecondVariant = false;
    }

    /// <summary>Chết mất đầu (gọi từ hệ thống khác): ẩn nón trước, rồi xử lý như zombie thường.</summary>
    public override void DieHeadless()
    {
        if (!IsReady || IsDeadOrDying)
            return;

        HideHelmet();
        base.DieHeadless();
    }

    // =========================================================
    // TEST BẰNG PHÍM
    //   1 Idle   2 Walk   3 Walk 2   4 Eat
    //   5 Nón sang trạng thái kế (bấm tiếp: CONE2 -> CONE3 -> rơi)
    //   6 Mất tay   7 Rụng đầu (cửa tử)
    //   8 Chết mất đầu, ngã ngay   9 Chết mất đầu, đứng 2s rồi ngã
    //   0 Chết hiếm (superlongdeath)   R reset
    //
    // Dùng OnTick (lớp cha gọi trong Update). KHÔNG tự viết Update()
    // trong class con vì sẽ che mất Update private của BaseZombieReanim.
    // =========================================================

    private static readonly ConeAnimation[] keyAnimations =
    {
        ConeAnimation.Idle,             // 1
        ConeAnimation.Walk,             // 2
        ConeAnimation.Walk2,            // 3
        ConeAnimation.Eat,              // 4
        ConeAnimation.HelmetNextStage,  // 5
        ConeAnimation.LoseArm,          // 6
        ConeAnimation.DetachHead,       // 7
        ConeAnimation.DieHeadlessFall,  // 8
        ConeAnimation.DieHeadless,      // 9
        ConeAnimation.DieRare           // 0
    };

    protected override void OnTick(float dt)
    {
        // Lưới an toàn: tay đã rụng hoặc zombie đang chết mà nón còn -> ẩn nón.
        // (Trường hợp hệ thống khác gọi thẳng LoseArm()/Die() mà hook lớp cha không chạy.)
        if (HasHelmet && !HeadDetached && (!HasArm || IsDeadOrDying))
            HideHelmet();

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

    // index 0..9 tương ứng phím 1..9, 0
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
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4,
            KeyCode.Alpha5, KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8,
            KeyCode.Alpha9, KeyCode.Alpha0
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