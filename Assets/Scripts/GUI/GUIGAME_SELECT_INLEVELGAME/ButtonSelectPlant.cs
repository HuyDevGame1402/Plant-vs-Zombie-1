using UnityEngine.UI;
using UnityEngine;
using System;
using TMPro;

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

    private PlantCooldownUI plantCooldownUI;
    public PlantCooldownUI PlantCooldownUI => plantCooldownUI;

    [SerializeField] private bool isLockedPlant = false;

    // Map boss: cây miễn phí, không bị khoá, không phụ thuộc sun / cooldown
    private bool IsFreeMode =>
        CreatePlantManager.Instance != null && CreatePlantManager.Instance.IsBossMap;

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

    private void UpdatePlantSelectGUI(int sunMoneyCurrent)
    {
        if (plantData == null) return;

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
        if (!IsFreeMode && (hasOnChoosePlant == false || isLockedPlant == true)) return;

        OnChoosePlantEvent?.Invoke(this, plantData);

        if (CreatePlantManager.Instance != null)
        {
            CreatePlantManager.Instance.SetupPlantSelectSpawn(this, plantData);
        }
    }

    public void SetPlantData(PlantData plantData)
    {
        this.plantData = plantData;
        plantImage.sprite = plantData.imageSelectGUI;
        if (costText != null)
        {
            costText.text = plantData.seedCostSun.ToString();
        }

        if (IsFreeMode)
        {
            ApplyFreeState();
            return;
        }

        if (SunMoneyManager.Instance != null && LevelManager.Instance != null)
        {
            hasOnChoosePlant = SunMoneyManager.Instance.CheckEnoughSunMoney(
                plantData.seedCostSun);
            plantGrowBG.gameObject.SetActive(!SunMoneyManager.Instance.CheckEnoughSunMoney(
                plantData.seedCostSun));
        }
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