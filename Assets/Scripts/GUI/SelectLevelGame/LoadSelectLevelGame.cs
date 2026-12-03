using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum LevelEnvironmentType
{
    Day = 1,
    Night = 2,
    Pool = 3,
    Fog = 4,
    Roof = 5
}

public class LoadSelectLevelGame : MonoBehaviour
{
    public LoadSelectLevelGame Instance { get; private set; }
    [SerializeField] private List<LevelGUIDatabaseSO> levelDataGUI;
    [SerializeField] private Transform containerLevelGUI;

    [Header("Chuyển cảnh khi đổi Day/Night/Pool/Fog/Roof")]
    [Tooltip("RectTransform của object Content (cái sẽ trượt lên/xuống)")]
    [SerializeField] private RectTransform contentRect;
    [SerializeField] private LevelSelectCarousel carousel;
    [SerializeField] private float restY = 178f;
    [SerializeField] private float hiddenY = 1000f;
    [SerializeField] private float moveUpDuration = 0.35f;
    [SerializeField] private float moveDownDuration = 0.45f;

    private LevelGUIDatabaseSO levelData;
    private Image mapImage;
    private RectTransform mapRect;
    private Image plantImage;
    private RectTransform plantRect;
    private Image zombieImage;
    private RectTransform zombieRect;
    private Transform levelTransform;

    private bool isChanging;

    public LevelEnvironmentType type;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        ChangeEnvironment(LevelEnvironmentType.Day);
    }

    /// <summary>
    /// Gọi từ nút Day/Night/Pool/Fog/Roof:
    /// Content đi lên hiddenY -> load dữ liệu -> reset về Level 1 -> đi xuống restY.
    /// </summary>
    public void ChangeEnvironment(LevelEnvironmentType type)
    {
        if (isChanging) return; // đang chuyển thì bỏ qua click thêm
        this.type = type;
        // Nếu chưa gán contentRect thì load luôn như cũ, không animation
        if (contentRect == null)
        {
            SetupLevelInGUI(type);
            if (carousel != null) carousel.ResetToFirst();
            return;
        }

        StartCoroutine(ChangeEnvironmentRoutine(type));
    }

    private IEnumerator ChangeEnvironmentRoutine(LevelEnvironmentType type)
    {
        isChanging = true;
        if (carousel != null) carousel.SetInteractable(false);

        // 1) Đi lên
        yield return MoveContentY(contentRect.anchoredPosition.y, hiddenY, moveUpDuration);

        // 2) Load dữ liệu + đưa danh sách về Level 1 khi đang nằm ngoài màn hình
        SetupLevelInGUI(type);
        if (carousel != null) carousel.ResetToFirst();
        yield return null; // chờ 1 frame cho UI cập nhật xong

        // 3) Đi xuống
        yield return MoveContentY(hiddenY, restY, moveDownDuration);

        if (carousel != null) carousel.SetInteractable(true);
        isChanging = false;
    }

    private IEnumerator MoveContentY(float from, float to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            k = k * k * (3f - 2f * k); // smoothstep

            Vector2 p = contentRect.anchoredPosition;
            p.y = Mathf.Lerp(from, to, k);
            contentRect.anchoredPosition = p;
            yield return null;
        }

        Vector2 end = contentRect.anchoredPosition;
        end.y = to;
        contentRect.anchoredPosition = end;
    }

    public void SetupLevelInGUI(LevelEnvironmentType levelEnvironmentType)
    {
        int index = (int)levelEnvironmentType - 1;

        if (index < 0 || index >= levelDataGUI.Count)
            return;

        levelData = levelDataGUI[index];

        for (int i = 0; i < containerLevelGUI.childCount; i++)
        {
            levelTransform = containerLevelGUI.GetChild(i);

            // Map Image
            mapImage = levelTransform.Find("Map").GetComponent<Image>();
            mapRect = mapImage.rectTransform;

            mapImage.sprite = levelData.levels[i].mapImage;
            mapRect.localScale = levelData.levels[i].mapImageScale;
            mapRect.localRotation = Quaternion.Euler(
                0f,
                0f,
                levelData.levels[i].rotationMapImage
            );

            // Plant Image
            plantImage = levelTransform.Find("Plant").GetComponent<Image>();
            plantRect = plantImage.rectTransform;

            plantImage.sprite = levelData.levels[i].plantImage;
            plantRect.localScale = levelData.levels[i].plantImageScale;

            if(levelTransform.Find("ButtonPlay") != null && levelTransform.Find("ButtonPlay").GetComponent<OnClickStartLevel>() != null)
            {
                levelTransform.Find("ButtonPlay").GetComponent<OnClickStartLevel>().level = levelData.levels[i].realLevel;
            }

            // Zombie Image
            if (levelTransform.Find("Zombie") == null)
            {
                continue;
            }

            zombieImage = levelTransform.Find("Zombie").GetComponent<Image>();

            if (levelData.levels[i].zombieImage != null)
            {
                zombieImage.sprite = levelData.levels[i].zombieImage;
                zombieImage.gameObject.SetActive(true);

                zombieRect = zombieImage.rectTransform;

                // Reset Y mỗi lần load, tránh cộng dồn
                Vector2 anchoredPos = zombieRect.anchoredPosition;
                anchoredPos.y = levelData.levels[i].currentOffsetYZombieSprite
                                + levelData.levels[i].offsetYZombieSprite;

                zombieRect.anchoredPosition = anchoredPos;

                // Reset giá trị mặc định cho lần load tiếp theo
                levelData.levels[i].currentOffsetYZombieSprite = 63f;
            }
            else
            {
                zombieImage.gameObject.SetActive(false);
            }
        }
    }
}