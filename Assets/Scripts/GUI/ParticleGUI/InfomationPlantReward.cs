using UnityEngine.UI;
using TMPro;
using UnityEngine;

public class InfomationPlantReward : MonoBehaviour
{
    [SerializeField] private Image plantImage;
    [SerializeField] private TextMeshProUGUI plantName, description;

    public void UpdateInfomationPlantReward(Sprite plantSprite, string plantNameText, string descriptionText)
    {
        plantImage.sprite = plantSprite;
        plantName.text = plantNameText;
        description.text = descriptionText;
    }

}
