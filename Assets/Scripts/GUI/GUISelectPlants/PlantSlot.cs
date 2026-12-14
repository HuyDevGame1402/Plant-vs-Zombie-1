using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlantSlot : MonoBehaviour
{
    [SerializeField] private PlantData plantData;

    [SerializeField] private GameObject bgText;
    [SerializeField] private TextMeshProUGUI cost;

    [SerializeField] private Image imagePlant;

    [Header("Màu khi cây đã được chọn")]
    [SerializeField] private Color selectedTint = new Color(0.4f, 0.4f, 0.4f, 1f);

    // Nhớ màu gốc để trả lại đúng (chữ giá có thể không phải màu trắng)
    private Dictionary<Graphic, Color> originalColors;

    public PlantData PlantData => plantData;

    private void Awake()
    {
        GetComponent<Button>()?.onClick.AddListener(OnClickPlantSlot);
    }

    private void OnClickPlantSlot()
    {
        ListPlantSelectManager.Instance?.SelectPlant(plantData);
    }

    public void SetPlantData(PlantData plantData)
    {
        this.plantData = plantData;
        LoadGUIPlant();
    }

    // Tạo bản sao chỉ gồm hình ảnh (cây + bg text + giá), không có script / button
    public RectTransform CreateGhost(Transform parent)
    {
        var card = (RectTransform)transform;
        var root = new GameObject("PlantGhost", typeof(RectTransform), typeof(CanvasGroup))
            .GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.sizeDelta = card.rect.size;
        root.GetComponent<CanvasGroup>().blocksRaycasts = false;

        var image = new GameObject("Plant", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(root, false);
        image.sprite = imagePlant.sprite;
        image.color = imagePlant.color;
        image.type = imagePlant.type;
        image.preserveAspect = imagePlant.preserveAspect;
        Place(imagePlant.rectTransform, image.rectTransform);

        if (bgText != null)
            Place((RectTransform)bgText.transform,
                  (RectTransform)Instantiate(bgText, root, false).transform);

        if (bgText == null || !cost.transform.IsChildOf(bgText.transform))
            Place(cost.rectTransform,
                  (RectTransform)Instantiate(cost.gameObject, root, false).transform);

        return root;
    }

    // Đặt bản sao đúng vị trí tương đối như trên thẻ gốc
    private void Place(RectTransform source, RectTransform copy)
    {
        var card = (RectTransform)transform;
        Vector2 center = card.InverseTransformPoint(source.TransformPoint(source.rect.center));

        copy.anchorMin = copy.anchorMax = copy.pivot = new Vector2(0.5f, 0.5f);
        copy.sizeDelta = source.rect.size;
        copy.anchoredPosition = center - card.rect.center;
        float scale = source.lossyScale.x / card.lossyScale.x;
        copy.localScale = new Vector3(scale, scale, 1f);
    }

    public void SetSelected(bool selected)
    {
        if (originalColors == null) CacheColors();

        foreach (var pair in originalColors)
            pair.Key.color = selected ? pair.Value * selectedTint : pair.Value;
    }

    private void CacheColors()
    {
        originalColors = new Dictionary<Graphic, Color>();
        AddColor(imagePlant);
        AddColor(cost);
        if (bgText != null)
        {
            foreach (Graphic g in bgText.GetComponentsInChildren<Graphic>(true))
                AddColor(g);
        }
    }

    private void AddColor(Graphic g)
    {
        if (g != null && !originalColors.ContainsKey(g)) originalColors.Add(g, g.color);
    }

    private void LoadGUIPlant()
    {
        if (plantData == null) return;
        bgText.SetActive(true);

        imagePlant.sprite = plantData.imageSelectGUI;
        cost.text = plantData.seedCostSun.ToString();
        cost.gameObject.SetActive(true);
    }
}