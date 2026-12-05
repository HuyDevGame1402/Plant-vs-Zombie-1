
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Zombie thường.
/// </summary>
public class NormalZombieReanim : BaseZombieReanim
{
    protected override HashSet<string> AllowedImageIds
    {
        get { return CommonZombieImageIds; }
    }

    [Header("Head Fall Death Animation")]
    [SerializeField] private string fallClip1 = "death2";
    [SerializeField] private string fallClip2 = "death3";

    /// <summary>
    /// Rụng đầu rồi random một trong hai animation ngã.
    /// </summary>
    public void PlayHeadFallAndRandomFall()
    {
        if (!IsReady || IsDeadOrDying || Data == null)
            return;

        // Kiểm tra clip trước khi thực hiện hiệu ứng.
        if (!Data.Clips.ContainsKey(fallClip1) ||
            !Data.Clips.ContainsKey(fallClip2))
        {
            Debug.LogWarning(
                "NormalZombieReanim: Không tìm thấy animation ngã!",
                this);
            return;
        }

        // 1. Rụng đầu nếu chưa rụng.
        if (!IsHeadless)
            DetachHead();

        // 2. Xử lý vật đang cầm.
        HandleHeldItemsOnDeath(true);

        // 3. Random một trong hai animation ngã.
        string selectedClip = Random.value < 0.5f
            ? fallClip1
            : fallClip2;

        // 4. Phát animation chết.
        PlayCustomDeathAnimation(selectedClip);
    }
}
