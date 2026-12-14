using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ButtonSelectPlant : MonoBehaviour
{
    [SerializeField] private PlantData plantData;

    public event Action<ButtonSelectPlant, PlantData> OnChoosePlantEvent;

    [SerializeField] private bool hasOnChoosePlant;

    [Header("GUI Infomation Plant(Image and Cost)")]
    [SerializeField] private Image plantImage;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private Image plantGrowBG;
    [SerializeField] private GameObject borderSlectPlantGUI;

    [Header("Ô trống")]
    [SerializeField] private Sprite emptySprite;
    [SerializeField] private GameObject bgText;

    private PlantCooldownUI plantCooldownUI;
    public PlantCooldownUI PlantCooldownUI => plantCooldownUI;
    public PlantData PlantData => plantData;
    public bool IsEmpty => plantData == null;

    [SerializeField] private bool isLockedPlant = false;

    // Map boss: cây miễn phí, không bị khoá, không phụ thuộc sun / cooldown
    private bool IsFreeMode =>
        CreatePlantManager.Instance != null && CreatePlantManager.Instance.IsBossMap;

    // Đang chọn cây trước trận: bấm ô là trả cây, không trồng
    private bool IsSelecting =>
        ListPlantSelectManager.Instance != null && ListPlantSelectManager.Instance.IsSelecting;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnClickChoosePlant);
        plantCooldownUI = GetComponent<PlantCooldownUI>();
        if (plantCooldownUI != null)
        {
            plantCooldownUI.OnCooldownCompleteEvent += ActivePlantClick;
        }
    }

    private void Start()
    {
        if (SunMoneyManager.Instance != null)
        {
            SunMoneyManager.Instance.OnSunMoneyChanged += UpdatePlantSelectGUI;
        }
    }

    private void OnDestroy()
    {
        if (SunMoneyManager.Instance != null)
        {
            SunMoneyManager.Instance.OnSunMoneyChanged -= UpdatePlantSelectGUI;
        }
        if (plantCooldownUI != null)
        {
            plantCooldownUI.OnCooldownCompleteEvent -= ActivePlantClick;
        }
    }

    private void UpdatePlantSelectGUI(int sunMoneyCurrent)
    {
        if (plantData == null || IsSelecting) return;

        // Map boss: luôn cho chọn, không đổi theo lượng sun
        if (IsFreeMode)
        {
            ApplyFreeState();
            return;
        }

        bool enough = SunMoneyManager.Instance.CheckEnoughSunMoney(plantData.seedCostSun);

        if (plantGrowBG != null)
            plantGrowBG.gameObject.SetActive(!enough);

        hasOnChoosePlant = enough;
    }

    private void OnClickChoosePlant()
    {
        if (IsEmpty) return;

        if (IsSelecting)
        {
            ListPlantSelectManager.Instance.DeselectPlant(this);
            return;
        }

        if (!IsFreeMode && (hasOnChoosePlant == false || isLockedPlant == true)) return;

        OnChoosePlantEvent?.Invoke(this, plantData);

        if (CreatePlantManager.Instance != null)
        {
            CreatePlantManager.Instance.SetupPlantSelectSpawn(this, plantData);
        }
    }

    public void SetPlantData(PlantData plantData)
    {
        if (plantData == null)
        {
            ClearPlantData();
            return;
        }

        this.plantData = plantData;
        plantImage.sprite = plantData.imageSelectGUI;
        if (bgText != null) bgText.SetActive(true);
        if (costText != null)
        {
            costText.gameObject.SetActive(true);
            costText.text = plantData.seedCostSun.ToString();
        }

        if (IsSelecting)
        {
            // Lúc chọn cây không làm tối ô vì thiếu sun
            if (plantGrowBG != null) plantGrowBG.gameObject.SetActive(false);
            return;
        }

        if (IsFreeMode)
        {
            ApplyFreeState();
            return;
        }

        if (SunMoneyManager.Instance != null && LevelManager.Instance != null)
        {
            bool enough = SunMoneyManager.Instance.CheckEnoughSunMoney(plantData.seedCostSun);
            hasOnChoosePlant = enough;
            if (plantGrowBG != null) plantGrowBG.gameObject.SetActive(!enough);
        }
    }

    public void ClearPlantData()
    {
        plantData = null;
        hasOnChoosePlant = false;

        if (plantImage != null) plantImage.sprite = emptySprite;
        if (bgText != null) bgText.SetActive(false);
        if (costText != null) costText.gameObject.SetActive(false);
        if (plantGrowBG != null) plantGrowBG.gameObject.SetActive(false);
        ActiveSelectGUIPlant(false);
    }

    // Trạng thái map boss: không khoá, không tối màu vì thiếu sun
    private void ApplyFreeState()
    {
        isLockedPlant = false;
        hasOnChoosePlant = true;

        if (plantGrowBG != null)
            plantGrowBG.gameObject.SetActive(false);
    }

    public void ActiveSelectGUIPlant(bool isActive)
    {
        if (borderSlectPlantGUI != null)
            borderSlectPlantGUI.SetActive(isActive);
    }

    public void DisablePlantClick()
    {
        hasOnChoosePlant = false;
    }

    private void ActivePlantClick()
    {
        hasOnChoosePlant = true;
    }

    public void SetIsLockedPlant(bool islocked)
    {
        isLockedPlant = islocked;
    }
}