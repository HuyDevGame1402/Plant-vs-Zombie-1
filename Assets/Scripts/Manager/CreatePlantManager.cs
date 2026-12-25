using UnityEngine;
using System;

public class CreatePlantManager : MonoBehaviour
{
    public static CreatePlantManager Instance { get; private set; }

    private const int RowCount = 6;
    private const int ColumnCount = 9;

    // Ma trận quản lý các LawnCell.
    private readonly LawnCell[,] cells = new LawnCell[RowCount, ColumnCount];

    // Ma trận lưu GameObject cây tương ứng với từng ô.
    private readonly GameObject[,] plantMatrix = new GameObject[RowCount, ColumnCount];

    [Header("Chế độ map")]
    [SerializeField] private bool isBossMap = false;

    public bool IsBossMap => isBossMap;

    [Header("Cây đặt theo hàng (isPlant = false)")]
    [SerializeField] private int rowOffsetForRowPlants = 0;

    private PlantData plantDataSelected;
    private ButtonSelectPlant buttonSelectPlant;

    public event Action OnCreatedPlantEvent;

    [Header("Object cha chứa các LawnCell")]
    public GameObject lawnCellParent;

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


    public void SetBossMap(bool value)
    {
        isBossMap = value;
    }

    // =========================================================
    // ĐĂNG KÝ VÀ QUẢN LÝ MA TRẬN
    // =========================================================

    public void RegisterCells(GameObject parentObject)
    {
        Array.Clear(cells, 0, cells.Length);
        Array.Clear(plantMatrix, 0, plantMatrix.Length);

        if (parentObject == null)
        {
            Debug.LogWarning("Chưa gán lawnCellParent cho CreatePlantManager!", this);
            return;
        }

        // Tham số true: quét cả các GameObject con đang bị tắt (Inactive)
        LawnCell[] lawnCells = parentObject.GetComponentsInChildren<LawnCell>(true);

        foreach (LawnCell cell in lawnCells)
        {
            if (cell == null)
                continue;

            if (!IsValidCoordinate(cell.row, cell.column))
            {
                Debug.LogWarning(
                    $"Cell '{cell.name}' có tọa độ ({cell.row}, {cell.column}) ngoài ma trận 6 hàng x 9 cột.",
                    cell);
                continue;
            }

            if (cells[cell.row, cell.column] != null)
            {
                Debug.LogWarning(
                    $"Có nhiều cell cùng tọa độ ({cell.row}, {cell.column}): '{cells[cell.row, cell.column].name}' và '{cell.name}'.",
                    cell);
                continue;
            }

            cells[cell.row, cell.column] = cell;
            plantMatrix[cell.row, cell.column] = cell.Plant;
        }

        Debug.Log($"Đã đăng ký xong {lawnCells.Length} LawnCell từ '{parentObject.name}'.");
    }


    public LawnCell GetCell(int row, int column)
    {
        if (!IsValidCoordinate(row, column))
            return null;

        return cells[row, column];
    }

    public GameObject GetPlant(int row, int column)
    {
        if (!IsValidCoordinate(row, column))
            return null;

        // Đồng bộ với cây hiện tại trong LawnCell.
        LawnCell cell = cells[row, column];

        if (cell != null)
            plantMatrix[row, column] = cell.Plant;

        return plantMatrix[row, column];
    }

    public bool HasPlant(int row, int column)
    {
        return GetPlant(row, column) != null;
    }

    // =========================================================
    // HÀM TRỒNG CÂY TRỰC TIẾP VÀO Ô
    // Không trừ sun, không cooldown, không cần chọn card.
    // =========================================================

    public bool PlantOnCell(PlantData plantData, LawnCell cell)
    {

        Debug.Log("Chạy");
        if (plantData == null)
        {
            Debug.LogWarning("PlantData truyền vào đang null.");
            return false;
        }

        if (cell == null)
        {
            Debug.LogWarning("LawnCell truyền vào đang null.");
            return false;
        }

        if (plantData.plantPrefab == null)
        {
            Debug.LogWarning("Plant prefab chưa được gán trong PlantData.");
            return false;
        }

        if (!IsValidCoordinate(cell.row, cell.column) ||
            cells[cell.row, cell.column] != cell)
        {
            Debug.LogWarning(
                $"Cell '{cell.name}' chưa được đăng ký đúng với Manager.",
                cell);
            return false;
        }

        // Không cho trồng nếu ô đã có cây.
        if (cell.IsOccupied || plantMatrix[cell.row, cell.column] != null)
        {
            Debug.Log($"Ô ({cell.row}, {cell.column}) đã có cây.");
            return false;
        }

        GameObject plant = Instantiate(
            plantData.plantPrefab,
            cell.PlantPosition,
            Quaternion.identity
        );

        plant.GetComponent<Plant>().SetupLaneIndex(cell.row);

        if (plantData.isPlant)
        {
            // Cây chiếm ô.
            cell.SetPlant(plant);

            PlantCellOccupant occupant =
                plant.GetComponent<PlantCellOccupant>();

            if (occupant == null)
                occupant = plant.AddComponent<PlantCellOccupant>();

            occupant.Initialize(cell);
        }
        else
        {
            // Cây không chiếm ô, chỉ căn theo hàng.
            PlaceByRow(plant, cell);
        }

        // Lưu vào ma trận.
        plantMatrix[cell.row, cell.column] = plant;

        Debug.Log(
            $"Đã trồng {plant.name} tại ô ({cell.row}, {cell.column}).");

        return true;
    }

    // =========================================================
    // XÓA CÂY THEO ROW VÀ COLUMN
    // =========================================================

    public void RemovePlant(int row, int column)
    {
        if (!IsValidCoordinate(row, column))
        {
            Debug.LogWarning(
                $"Tọa độ ({row}, {column}) không hợp lệ.");
            return;
        }

        LawnCell cell = cells[row, column];

        if (cell == null)
            return;

        // Lấy cây từ ma trận, nếu không có thì lấy từ LawnCell.
        GameObject plant = plantMatrix[row, column];

        if (plant == null)
            plant = cell.Plant;

        // Không có cây thì không làm gì.
        if (plant == null)
        {
            plantMatrix[row, column] = null;
            return;
        }

        // Xóa cây khỏi ma trận trước.
        plantMatrix[row, column] = null;

        // Giải phóng trạng thái ô.
        cell.SetPlant(null);

        // Hủy GameObject cây.
        Destroy(plant);

        Debug.Log($"Đã xóa cây tại ô ({row}, {column}).");
    }

    // =========================================================
    // CHỌN CÂY BẰNG CARD
    // =========================================================

    public void SetupPlantSelectSpawn(
        ButtonSelectPlant buttonSelectPlant,
        PlantData plantData)
    {
        if (this.buttonSelectPlant == buttonSelectPlant &&
            this.plantDataSelected == plantData)
        {
            this.plantDataSelected = null;
            this.buttonSelectPlant = null;
            return;
        }

        this.plantDataSelected = plantData;
        this.buttonSelectPlant = buttonSelectPlant;
    }

    public void ClearPlantSelection(ButtonSelectPlant button = null)
    {
        if (button != null && this.buttonSelectPlant != button)
            return;

        plantDataSelected = null;
        buttonSelectPlant = null;
    }

    // =========================================================
    // TRỒNG CÂY BẰNG CARD - GIỮ LOGIC CŨ
    // =========================================================

    public bool CreatePlant(LawnCell cell)
    {
        if (cell == null || plantDataSelected == null)
            return false;

        if (!IsValidCoordinate(cell.row, cell.column) ||
            cells[cell.row, cell.column] != cell)
        {
            Debug.LogWarning(
                $"Cell '{cell.name}' chưa được đăng ký đúng với Manager.",
                cell);
            return false;
        }

        bool occupiesCell = plantDataSelected.isPlant;

        if (occupiesCell && cell.IsOccupied)
            return false;

        if (plantDataSelected.plantPrefab == null)
        {
            Debug.LogWarning("Plant prefab chưa được gán trong PlantData.");
            return false;
        }

        PlantData data = plantDataSelected;
        ButtonSelectPlant button = buttonSelectPlant;

        GameObject plant = Instantiate(
            data.plantPrefab,
            cell.PlantPosition,
            Quaternion.identity);
        plant.GetComponent<Plant>().SetupLaneIndex(cell.row);
        if (!occupiesCell)
        {
            PlaceByRow(plant, cell);
        }
        else
        {
            cell.SetPlant(plant);

            PlantCellOccupant occupant =
                plant.GetComponent<PlantCellOccupant>();

            if (occupant == null)
                occupant = plant.AddComponent<PlantCellOccupant>();

            occupant.Initialize(cell);
        }

        // Lưu cây vào ma trận.
        plantMatrix[cell.row, cell.column] = plant;

        button?.ActiveSelectGUIPlant(false);

        if (!isBossMap)
        {
            if (SunMoneyManager.Instance != null)
                SunMoneyManager.Instance.SpendSunMoney(data.seedCostSun);

            if (button != null)
            {
                button.PlantCooldownUI.StartCooldown(
                    data.seedPacketRefreshTicks);

                button.DisablePlantClick();
            }
        }

        plantDataSelected = null;
        buttonSelectPlant = null;

        OnCreatedPlantEvent?.Invoke();

        return true;
    }

    // =========================================================
    // HỖ TRỢ
    // =========================================================

    private void PlaceByRow(GameObject plant, LawnCell cell)
    {
        IRowPlacedPlant rowPlant =
            plant.GetComponentInChildren<IRowPlacedPlant>();

        if (rowPlant == null)
        {
            Debug.LogWarning(
                $"Cây '{plant.name}' có isPlant = false nhưng chưa implement IRowPlacedPlant, " +
                "sẽ giữ vị trí theo ô.",
                plant);
            return;
        }

        rowPlant.SetRow(cell.row - rowOffsetForRowPlants);
    }

    private bool IsValidCoordinate(int row, int column)
    {
        return row >= 0 && row < RowCount &&
               column >= 0 && column < ColumnCount;
    }
}
