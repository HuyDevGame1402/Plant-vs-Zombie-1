using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(PlantFlyEffect))]
public class ListPlantSelectManager : MonoBehaviour
{
    public static ListPlantSelectManager Instance { get; private set; }

    [SerializeField] private List<PlantData> plantDatas = new();

    [SerializeField] private List<PlantData> plantDataUser = new List<PlantData>();

    [Header("Bảng Choose Your Plants (bên phải)")]
    [SerializeField] private ChooseYourPlantsUI chooseUI;

    [Header("Các ô được chọn (bên trái)")]
    [Tooltip("GameObject cha chứa các ô A; mỗi ô A có con đầu tiên gắn ButtonSelectPlant")]
    [SerializeField] private Transform leftSlotRoot;
    [Range(1, 8)]
    [SerializeField] private int leftSlotCount = 8;

    [Tooltip("Đang ở giai đoạn chọn cây")]
    [SerializeField] private bool isSelecting = true;
    public bool IsSelecting => isSelecting;

    private readonly List<PlantSlot> gridSlots = new();
    private readonly List<ButtonSelectPlant> leftSlots = new();

    private PlantFlyEffect flyEffect;

    public List<PlantData> PlantDatas => plantDatas;
    public IReadOnlyList<PlantSlot> GridSlots => gridSlots;
    public IReadOnlyList<ButtonSelectPlant> LeftSlots => leftSlots;
    public int LeftSlotCount => leftSlotCount;

    private void Awake()
    {
        Instance = this;
        flyEffect = GetComponent<PlantFlyEffect>();
        if (flyEffect == null) flyEffect = gameObject.AddComponent<PlantFlyEffect>();
    }

    private void Start()
    {
        SetupLeftSlots();

        if (chooseUI == null)
        {
            Debug.LogError("ListPlantSelectManager: chưa gán Choose UI.", this);
            return;
        }

        // Bảng bên phải tạo slot lúc runtime nên phải đợi nó tạo xong
        if (chooseUI.IsReady) SetupGridSlots();
        else chooseUI.SlotsReady += SetupGridSlots;
    }

    private void OnDestroy()
    {
        if (chooseUI != null) chooseUI.SlotsReady -= SetupGridSlots;
        if (Instance == this) Instance = null;
    }

    // ---------- Ô BÊN TRÁI ----------
    private void SetupLeftSlots()
    {
        leftSlots.Clear();
        if (leftSlotRoot == null)
        {
            Debug.LogError("ListPlantSelectManager: chưa gán Left Slot Root.", this);
            return;
        }

        for (int i = 0; i < leftSlotRoot.childCount; i++)
        {
            Transform holder = leftSlotRoot.GetChild(i);
            ButtonSelectPlant button = holder.childCount > 0
                ? holder.GetChild(0).GetComponent<ButtonSelectPlant>()
                : null;

            if (button == null)
            {
                Debug.LogWarning($"Ô '{holder.name}' không có ButtonSelectPlant ở con đầu tiên.", holder);
                continue;
            }

            // Chỉ bật đúng số ô mà map cho phép, tính từ đầu danh sách
            bool used = leftSlots.Count < leftSlotCount;
            holder.gameObject.SetActive(used);
            button.ClearPlantData();
            if (used) leftSlots.Add(button);
        }

        TrimSelected();
        RefreshLeftSlots();

        if (leftSlots.Count < leftSlotCount)
            Debug.LogWarning($"Cần {leftSlotCount} ô bên trái nhưng chỉ tìm thấy {leftSlots.Count}.", this);
    }

    /// Đổi số ô theo map (ví dụ 6 hoặc 8). Cây vượt quá số ô sẽ bị bỏ chọn.
    public void SetLeftSlotCount(int count)
    {
        flyEffect.CancelAll();
        leftSlotCount = Mathf.Clamp(count, 1, 8);
        SetupLeftSlots();
        RefreshSelectedState();
    }

    // ---------- BẢNG BÊN PHẢI ----------
    private void SetupGridSlots()
    {
        gridSlots.Clear();

        foreach (GameObject holder in chooseUI.Slots)
        {
            PlantSlot slot = holder.transform.childCount > 0
                ? holder.transform.GetChild(0).GetComponent<PlantSlot>()
                : null;

            if (slot == null)
            {
                Debug.LogError("Prefab plant slot phải có PlantSlot ở con đầu tiên.", holder);
                return;
            }
            gridSlots.Add(slot);
        }

        RefreshGrid();
    }

    public void RefreshGrid()
    {
        for (int i = 0; i < gridSlots.Count; i++)
        {
            PlantData data = i < plantDataUser.Count ? plantDataUser[i] : null;

            // Ô không có cây: ẩn prefab, chỉ còn khung trống phía sau
            chooseUI.Slots[i].SetActive(data != null);
            if (data != null) gridSlots[i].SetPlantData(data);
        }

        RefreshSelectedState();

        if (gridSlots.Count > 0 && plantDataUser.Count > gridSlots.Count)
            Debug.LogWarning("Số PlantData nhiều hơn số slot trên bảng.", this);
    }

    // ---------- CHỌN / TRẢ CÂY ----------
    public void SelectPlant(PlantData plantData)
    {
        if (!isSelecting || plantData == null) return;
        if (plantDatas.Contains(plantData)) return;   // đã chọn rồi
        if (plantDatas.Count >= leftSlots.Count) return; // hết ô trống

        flyEffect.Cancel(plantData); // đang bay về mà chọn lại
        plantDatas.Add(plantData);

        PlantSlot card = FindCard(plantData);
        if (card != null)
        {
            // Tạo bóng bay trước khi làm tối thẻ gốc để bóng giữ màu sáng
            flyEffect.Fly(plantData, card, (RectTransform)card.transform,
                () => LeftRect(plantData), RefreshLeftSlots);
        }
        RefreshAll();
    }

    public void DeselectPlant(ButtonSelectPlant slot)
    {
        if (!isSelecting) return;

        int index = leftSlots.IndexOf(slot);
        if (index < 0 || index >= plantDatas.Count) return;

        PlantData data = plantDatas[index];
        flyEffect.Cancel(data);
        plantDatas.RemoveAt(index); // các cây phía sau tự dồn lên
        RefreshAll(); // trả màu trước để bóng bay có màu sáng

        PlantSlot card = FindCard(data);
        if (card != null)
        {
            flyEffect.Fly(data, card, (RectTransform)slot.transform,
                () => (RectTransform)card.transform, null);
        }
    }

    private PlantSlot FindCard(PlantData data)
    {
        int index = plantDataUser.IndexOf(data);
        return index >= 0 && index < gridSlots.Count ? gridSlots[index] : null;
    }

    private RectTransform LeftRect(PlantData data)
    {
        int index = plantDatas.IndexOf(data);
        return index >= 0 && index < leftSlots.Count
            ? (RectTransform)leftSlots[index].transform
            : null;
    }

    /// Gọi khi bấm nút bắt đầu màn chơi
    [ContextMenu("Test: Bắt đầu màn chơi")]
    public void EndSelecting()
    {
        isSelecting = false;
        flyEffect.CancelAll();
        RefreshLeftSlots(); // cập nhật lại trạng thái đủ / thiếu sun
        if (chooseUI != null) chooseUI.gameObject.SetActive(false);
    }

    private void RefreshAll()
    {
        RefreshLeftSlots();
        RefreshSelectedState();
    }

    private void RefreshLeftSlots()
    {
        for (int i = 0; i < leftSlots.Count; i++)
        {
            PlantData data = i < plantDatas.Count ? plantDatas[i] : null;

            // Cây còn đang bay tới thì ô vẫn để trống
            if (data != null && flyEffect.IsFlying(data)) data = null;

            // SetPlantData(null) sẽ đưa ô về trạng thái trống
            leftSlots[i].SetPlantData(data);
        }
    }

    private void RefreshSelectedState()
    {
        foreach (PlantSlot slot in gridSlots)
        {
            if (slot.PlantData != null)
                slot.SetSelected(plantDatas.Contains(slot.PlantData));
        }
    }

    private void TrimSelected()
    {
        if (leftSlots.Count > 0 && plantDatas.Count > leftSlots.Count)
            plantDatas.RemoveRange(leftSlots.Count, plantDatas.Count - leftSlots.Count);
    }

    // ---------- DỮ LIỆU ----------
    public void SetFixedPlants(List<PlantData> fixedPlants)
    {
        flyEffect.CancelAll();
        var copy = new List<PlantData>(fixedPlants);
        plantDatas.Clear();
        plantDatas.AddRange(copy);
        TrimSelected();
        RefreshAll();
    }

    public void LoadSelectedPlants()
    {
        flyEffect.CancelAll();
        plantDatas.Clear();

        // TODO:
        // Gọi logic load danh sách Plant mà người chơi đã chọn.
        // Ví dụ: lấy dữ liệu từ PlayerData hoặc hệ thống Selection hiện tại.

        TrimSelected();
        RefreshAll();
    }

    public void AddPlantDataUser(PlantData plantData)
    {
        if (!plantDataUser.Contains(plantData))
        {
            plantDataUser.Add(plantData);
            RefreshGrid();
        }
    }

    public void RemovePlantDataUser(PlantData plantData)
    {
        if (plantDataUser.Remove(plantData))
        {
            RefreshGrid();
        }
    }

    public List<PlantData> GetPlantDataUser()
    {
        return plantDataUser;
    }

    public void SetIsSelecting(bool isSelecting)
    {
        this.isSelecting = isSelecting;
    }
}