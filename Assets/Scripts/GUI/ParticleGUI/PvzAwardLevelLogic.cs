using UnityEngine;

public class PvzAwardLevelLogic : MonoBehaviour
{
    [SerializeField] private PlantReward plantReward;

    [SerializeField] private PvzAwardClickEffect pvzAwardClickEffect;
    [SerializeField] private InfomationPlantReward infomationPlantReward;

    public void SetPlantReward(PlantReward reward)
    {
        plantReward = reward;

        pvzAwardClickEffect.SetupPlantRewartInGUI(plantReward.UnlockImage, plantReward.PlantData.seedCostSun);
        infomationPlantReward.UpdateInfomationPlantReward(plantReward.DetailImage,
            plantReward.RewardID, plantReward.Description);
    }
}
