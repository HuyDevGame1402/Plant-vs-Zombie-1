using UnityEngine;
using System;

public class CreatePlantManager : MonoBehaviour
{
    public static CreatePlantManager Instance { get; private set; }

    private const int GridSize = 6;
    private readonly LawnCell[,] cells = new LawnCell[GridSize, GridSize];

    [Header("Chế độ map")]
    [Tooltip("Map boss: trồng cây miễn phí, không trừ sun, không cooldown, card không bị khoá. " +
             "Tạm thời set tay để test, sau này gán giá trị chuẩn từ level.")]
    [SerializeField] private bool isBossMap = false;

    public bool IsBossMap => isBossMap;

    [Header("Cây đặt theo hàng (isPlant = false)")]
    [Tooltip("Row truyền cho cây = cell.row - offset. Dùng khi hàng của LawnCell bắt đầu từ 1 thay vì 0.")]
    [SerializeField] private int rowOffsetForRowPlants = 0;

    private PlantData plantDataSelected;
    private ButtonSelectPlant buttonSelectPlant;

    public event Action OnCreatedPlantEvent;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }

    private void Start()
    {
        RegisterCells(FindObjectsByType<LawnCell>(FindObjectsSortMode.None));
    }

    /// <summary>Gán chế độ map boss từ code (vd LevelManager).</summary>
    public void SetBossMap(bool value)
    {
        isBossMap = value;
    }

    public void RegisterCells(LawnCell[] lawnCells)
    {
        Array.Clear(cells, 0, cells.Length);

        foreach (LawnCell cell in lawnCells)
        {
            if (cell == null)
                continue;

            if (!IsValidCoordinate(cell.row, cell.column))
            {
                Debug.LogWarning(
                    $"Cell '{cell.name}' có tọa độ ({cell.row}, {cell.column}) ngoài ma trận 6x6.",
                    cell);
                continue;
            }

            if (cells[cell.row, cell.column] != null)
            {
                Debug.LogWarning(
                    $"Có nhiều cell cùng tọa độ ({cell.row}, {cell.column}).",
                    cell);
                continue;
            }

            cells[cell.row, cell.column] = cell;
        }
    }

    public LawnCell GetCell(int row, int column)
    {
        if (!IsValidCoordinate(row, column))
            return null;

        return cells[row, column];
    }

    public GameObject GetPlant(int row, int column)
    {
        return GetCell(row, column)?.Plant;
    }

    /// <summary>
    /// Được gọi mỗi khi bấm 1 card cây. Bấm lại đúng card đang chọn thì bỏ chọn
    /// (khớp với logic hiện/ẩn border của UI).
    /// </summary>
    public void SetupPlantSelectSpawn(
        ButtonSelectPlant buttonSelectPlant,
        PlantData plantData)
    {
        if (this.buttonSelectPlant == buttonSelectPlant && this.plantDataSelected == plantData)
        {
            this.plantDataSelected = null;
            this.buttonSelectPlant = null;
            return;
        }

        this.plantDataSelected = plantData;
        this.buttonSelectPlant = buttonSelectPlant;
    }

    /// <summary>
    /// Xoá lựa chọn hiện tại (không đụng tới border). button != null: chỉ xoá khi đang chọn đúng button đó.
    /// </summary>
    public void ClearPlantSelection(ButtonSelectPlant button = null)
    {
        if (button != null && this.buttonSelectPlant != button)
            return;

        plantDataSelected = null;
        buttonSelectPlant = null;
    }

    public bool CreatePlant(LawnCell cell)
    {
        if (cell == null || plantDataSelected == null)
            return false;

        if (!IsValidCoordinate(cell.row, cell.column) ||
            cells[cell.row, cell.column] != cell)
        {
            Debug.LogWarning($"Cell '{cell.name}' chưa được đăng ký đúng với Manager.", cell);
            return false;
        }

        // Chỉ cây trồng thật (isPlant = true) mới bị chặn bởi ô đã có cây.
        // Cây như Wall-nut Bowling lăn đi nên không cần ô trống.
        bool occupiesCell = plantDataSelected.isPlant;

        if (occupiesCell && cell.IsOccupied)
            return false;

        if (plantDataSelected.plantPrefab == null)
        {
            Debug.LogWarning("Plant prefab chưa được gán trong PlantData.");
            return false;
        }

        // Lưu lại vì phía dưới sẽ xoá lựa chọn
        PlantData data = plantDataSelected;
        ButtonSelectPlant button = buttonSelectPlant;

        GameObject plant = Instantiate(
            data.plantPrefab,
            cell.PlantPosition,
            Quaternion.identity);

        if (!occupiesCell)
        {
            // Cây isPlant = false (Wall-nut Bowling, Bowling Explosion): không đặt theo ô,
            // chỉ truyền HÀNG cho cây, cây tự căn Y theo hàng.
            PlaceByRow(plant, cell);
        }
        else
        {
            cell.SetPlant(plant);

            // Nếu cây bị xóa khi chơi, cập nhật lại trạng thái ô.
            PlantCellOccupant occupant = plant.GetComponent<PlantCellOccupant>();
            if (occupant == null)
                occupant = plant.AddComponent<PlantCellOccupant>();

            occupant.Initialize(cell);
        }

        button?.ActiveSelectGUIPlant(false);

        if (!isBossMap)
        {
            // Map thường: trừ sun + cooldown như cũ
            if (SunMoneyManager.Instance != null)
                SunMoneyManager.Instance.SpendSunMoney(data.seedCostSun);

            if (button != null)
            {
                button.PlantCooldownUI.StartCooldown(data.seedPacketRefreshTicks);
                button.DisablePlantClick();
            }
        }
        // Map boss: miễn phí, không cooldown. Card sẽ được băng chuyền ẩn đi
        // và trả về pool qua OnCreatedPlantEvent.

        plantDataSelected = null;
        buttonSelectPlant = null;

        OnCreatedPlantEvent?.Invoke();
        return true;
    }

    private void PlaceByRow(GameObject plant, LawnCell cell)
    {
        IRowPlacedPlant rowPlant = plant.GetComponentInChildren<IRowPlacedPlant>();

        if (rowPlant == null)
        {
            Debug.LogWarning(
                $"Cây '{plant.name}' có isPlant = false nhưng chưa implement IRowPlacedPlant, " +
                "sẽ giữ vị trí theo ô.", plant);
            return;
        }

        rowPlant.SetRow(cell.row - rowOffsetForRowPlants);
    }

    private bool IsValidCoordinate(int row, int column)
    {
        return row >= 0 && row < GridSize &&
               column >= 0 && column < GridSize;
    }
}