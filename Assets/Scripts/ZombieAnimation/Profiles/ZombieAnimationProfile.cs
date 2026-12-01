using UnityEngine;
using System.Collections.Generic;
/// <summary>
/// Chứa cấu hình animation và rendering
/// dành riêng cho từng loại Zombie.
///
/// Mỗi loại Zombie có thể sử dụng một Profile riêng,
/// nhưng vẫn dùng chung hệ thống Parser, Cache,
/// AnimationPlayer và PartRenderer.
/// </summary>
[CreateAssetMenu(
    fileName = "ZombieAnimationProfile",
    menuName = "PvZ/Zombie Animation Profile"
)]
public class ZombieAnimationProfile : ScriptableObject
{
    [Header("Reanim Assets")]

    [Tooltip("File JSON chứa thông tin Atlas.")]
    [SerializeField]
    private TextAsset atlasJson;

    [Tooltip("Ảnh PNG chứa texture Atlas.")]
    [SerializeField]
    private Texture2D atlasTexture;

    [Tooltip("File JSON chứa dữ liệu animation Reanim.")]
    [SerializeField]
    private TextAsset reanimJson;


    [Header("Rendering")]

    [Tooltip("Material sử dụng để render các bộ phận Zombie.")]
    [SerializeField]
    private Material sharedMaterial;

    [Tooltip("Số pixel tương ứng với một Unity Unit.")]
    [SerializeField]
    private float pixelPerUnit = 100f;

    [Tooltip("Tỷ lệ scale tổng thể của Zombie.")]
    [SerializeField]
    private Vector2 globalScale = Vector2.one;

    [Tooltip("Có căn chỉnh vị trí Zombie theo chân hay không.")]
    [SerializeField]
    private bool anchorToFeet = true;

    [Tooltip("Offset điều chỉnh vị trí pivot.")]
    [SerializeField]
    private Vector2 pivotOffset = Vector2.zero;


    [Header("Shadow")]

    [Tooltip("ID hình ảnh bóng trong Atlas.")]
    [SerializeField]
    private string shadowImageId;

    [Tooltip("Offset vị trí bóng.")]
    [SerializeField]
    private Vector2 shadowOffset = Vector2.zero;


    [Header("Boom Death (cháy đen)")]

    [Tooltip("Thời gian (giây) zombie đứng đen xì trước khi thân bắt đầu cháy vụn.")]
    [SerializeField]
    private float charredHoldTime = 0.45f;

    [Tooltip("Tốc độ phát 10 frame thân cháy vụn (frame/giây).")]
    [SerializeField]
    private float charredCrumbleFps = 10f;

    [Tooltip("Dịch cả cụm cháy đen so với chân zombie (pixel atlas, +Y là lên).")]
    [SerializeField]
    private Vector2 charredBodyOffset = Vector2.zero;

    [Tooltip("Vị trí tâm đầu cháy (pixel, tính từ chân). Đầu đứng yên ở đây cho tới khi thân cháy xong.")]
    [SerializeField]
    private Vector2 charredHeadStart = new Vector2(-22f, 118f);

    [Tooltip("Độ lệch tâm của cặp mắt chớp so với tâm đầu (pixel). Chỉnh nếu mắt chớp bị lệch.")]
    [SerializeField]
    private Vector2 charredEyesOffset = new Vector2(-8f, -0.5f);

    [Tooltip("Mắt bắt đầu chớp lần 1 sau khi thân bắt đầu cháy vụn (giây).")]
    [SerializeField]
    private float charredBlinkStart = 0.1f;

    [Tooltip("Thời gian của mỗi lần chớp (giây).")]
    [SerializeField]
    private float charredBlinkDuration = 0.24f;

    [Tooltip("Khoảng nghỉ giữa 2 lần chớp (giây).")]
    [SerializeField]
    private float charredBlinkGap = 0.12f;

    [Tooltip("Chờ bao lâu sau khi thân cháy xong thì đầu rơi (giây).")]
    [SerializeField]
    private float charredHeadDropDelay = 0.1f;

    [Tooltip("Trọng lực khi đầu rơi thẳng xuống (pixel/giây²).")]
    [SerializeField]
    private float charredHeadGravity = 1200f;

    [Tooltip("Độ nảy của đầu ở lần chạm đất đầu tiên (0 = không nảy, 0.5 = nảy bằng nửa vận tốc rơi).")]
    [SerializeField]
    private float charredHeadBounce = 0.5f;

    [Tooltip("Độ cao tâm đầu khi chạm đất (pixel, từ chân). Chạm lần 2 là đầu và bãi tro ẩn luôn.")]
    [SerializeField]
    private float charredHeadLandY = 24f;

    [Tooltip("Thời gian chờ sau khi đầu và bãi tro ẩn rồi mới coi là chết hẳn (giây).")]
    [SerializeField]
    private float charredEndPadding = 0.35f;


    [Header("Extensions")]

    [SerializeField]
    private List<ZombieAnimationExtension> extensions =
    new List<ZombieAnimationExtension>();


    // =====================================================
    // PUBLIC GETTERS
    // =====================================================

    public TextAsset AtlasJson => atlasJson;

    public Texture2D AtlasTexture => atlasTexture;

    public TextAsset ReanimJson => reanimJson;

    public Material SharedMaterial => sharedMaterial;

    public float PixelPerUnit => pixelPerUnit;

    public Vector2 GlobalScale => globalScale;

    public bool AnchorToFeet => anchorToFeet;

    public Vector2 PivotOffset => pivotOffset;

    public string ShadowImageId => shadowImageId;

    public Vector2 ShadowOffset => shadowOffset;

    // Boom Death
    public float CharredHoldTime => charredHoldTime;

    public float CharredCrumbleFps => charredCrumbleFps;

    public Vector2 CharredBodyOffset => charredBodyOffset;

    public Vector2 CharredHeadStart => charredHeadStart;

    public Vector2 CharredEyesOffset => charredEyesOffset;

    public float CharredBlinkStart => charredBlinkStart;

    public float CharredBlinkDuration => charredBlinkDuration;

    public float CharredBlinkGap => charredBlinkGap;

    public float CharredHeadDropDelay => charredHeadDropDelay;

    public float CharredHeadGravity => charredHeadGravity;

    public float CharredHeadBounce => charredHeadBounce;

    public float CharredHeadLandY => charredHeadLandY;

    public float CharredEndPadding => charredEndPadding;


    // =====================================================
    // LOAD REANIM DATA
    // =====================================================

    /// <summary>
    /// Lấy ReanimData thông qua ReanimDataCache.
    /// Nếu chưa có dữ liệu trong Cache thì tự động Parse.
    /// </summary>
    public bool TryGetData(out ReanimData data)
    {
        data = null;

        // Kiểm tra Atlas JSON
        if (atlasJson == null)
        {
            Debug.LogError(
                $"[{name}] Atlas JSON chưa được gán!",
                this
            );

            return false;
        }

        // Kiểm tra Atlas PNG
        if (atlasTexture == null)
        {
            Debug.LogError(
                $"[{name}] Atlas PNG chưa được gán!",
                this
            );

            return false;
        }

        // Kiểm tra Reanim JSON
        if (reanimJson == null)
        {
            Debug.LogError(
                $"[{name}] Reanim JSON chưa được gán!",
                this
            );

            return false;
        }

        // Kiểm tra Material
        if (sharedMaterial == null)
        {
            Debug.LogError(
                $"[{name}] Shared Material chưa được gán!",
                this
            );

            return false;
        }

        // Kiểm tra Pixel Per Unit
        if (pixelPerUnit <= 0f)
        {
            Debug.LogError(
                $"[{name}] Pixel Per Unit phải lớn hơn 0!",
                this
            );

            return false;
        }

        // Parse hoặc lấy dữ liệu đã có trong Cache
        return ReanimDataCache.GetOrLoad(
            atlasJson,
            reanimJson,
            out data
        );
    }

    /// <summary>
    /// Tổng hợp vai trò của một bộ phận từ tất cả Extension.
    /// </summary>
    public ZombiePartRole GetPartRoles(string trackName)
    {
        ZombiePartRole result = ZombiePartRole.None;

        foreach (ZombieAnimationExtension extension in extensions)
        {
            if (extension == null)
                continue;

            result |= extension.GetPartRoles(trackName);
        }

        return result;
    }

    /// <summary>
    /// Tìm clip theo hành động.
    /// Extension nằm sau trong danh sách có độ ưu tiên cao hơn.
    /// </summary>
    public bool TryGetAnimationClip(
        string actionName,
        out string clipName)
    {
        clipName = null;

        for (int i = extensions.Count - 1; i >= 0; i--)
        {
            ZombieAnimationExtension extension = extensions[i];

            if (extension == null)
                continue;

            if (extension.TryGetAnimationClip(actionName, out clipName))
                return true;
        }

        return false;
    }
}