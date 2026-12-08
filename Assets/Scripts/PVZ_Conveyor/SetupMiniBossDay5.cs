using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SetupMiniBossDay5 : MonoBehaviour, ILevelBoss
{
    [Header("Hội thoại")]
    [SerializeField] private GameObject[] textArray = new GameObject[7];
    [Tooltip("Index text cuối cùng được hiển thị")]
    [SerializeField] private int countTextStart;
    [SerializeField] private int countTextEnd;
    [SerializeField] private CrazyDaveReanim crazyDaveReanim;
    [SerializeField] private GameObject backgroundText;
    [SerializeField] private GameObject arrowBackgroundText;
    [SerializeField] private GameObject textTapToContinue;
    [SerializeField] private int smallTalkMaxWords = 6;

    [Header("Cây và xẻng")]
    [SerializeField] private CreatePlantManager createPlantManager;
    [SerializeField] private GridShovelManager gridShovelManager;
    [SerializeField] private PlantData peashooterPlantData;
    [SerializeField] private LawnCell lawnCell1, lawnCell2, lawnCell3;

    private const string AnimEnter = "anim_enter";
    private const string AnimIdle = "anim_idle";
    private const string AnimSmallTalk = "anim_smalltalk";
    private const string AnimMediumTalk = "anim_mediumtalk";

    [SerializeField] private GameObject shovelGUI;
    [SerializeField] private UIImageBlinkEffect shovelBlinkEffect;
    [SerializeField] private GameObject arrowShovel;

    [SerializeField] private GameObject bgTextInstructionShovel;
    [SerializeField] private GameObject textInstructionShovel1, textInstructionShovel2, textInstructionShovel3;

    [SerializeField] private OnClickShovelGUI onClickShovelGUI;

    [SerializeField] private GameObject lineRed;

    [SerializeField] private GameObject lawnParent;
    [SerializeField] private GameObject settingGUI;

    public IEnumerator PlayBossLevel()
    {
        HideAllTexts();
        if (backgroundText != null) backgroundText.SetActive(false);
        if (arrowBackgroundText != null) arrowBackgroundText.SetActive(false);
        if (textTapToContinue != null) textTapToContinue.SetActive(false);
        gridShovelManager.SetDigAllowed(false);
        CreatePeashooterPlant();
        shovelGUI.SetActive(true);

        onClickShovelGUI.SetIsInStructionShovelActive(true);

        CanvasGroup daveGroup = crazyDaveReanim.GetComponent<CanvasGroup>();
        if (daveGroup == null) daveGroup = crazyDaveReanim.gameObject.AddComponent<CanvasGroup>();
        daveGroup.alpha = 0f;

        crazyDaveReanim.gameObject.SetActive(true);
        float timeout = 3f;
        while (!crazyDaveReanim.IsReady && timeout > 0f)
        {
            timeout -= Time.unscaledDeltaTime;
            yield return null;
        }
        if (!crazyDaveReanim.IsReady)
        {
            Debug.LogError("[SetupMiniBossDay5] CrazyDave chua load duoc.");
            yield break;
        }

        yield return null;
        yield return null;

        daveGroup.alpha = 1f;
        yield return PlayAndWait(AnimEnter);
        crazyDaveReanim.PlayAnimation(AnimIdle, true);

        yield return PlayDialogue();
        yield return DigThreePlants();
        yield return AfterAllPlantsRemoved();
    }

    private IEnumerator DigThreePlants()
    {
        var remaining = new List<LawnCell> { lawnCell1, lawnCell2, lawnCell3 };

        for (int step = 1; step <= 3; step++)
        {
            gridShovelManager.SetDigAllowed(true);

            // Chờ đến khi 1 trong các cây còn lại bị đào (ô nào cũng được)
            LawnCell dug = null;
            yield return new WaitUntil(() =>
            {
                dug = remaining.Find(c => !createPlantManager.HasPlant(c.row, c.column));
                return dug != null;
            });
            remaining.Remove(dug);

            // Khóa xẻng trong lúc logic đang chạy
            gridShovelManager.SetDigAllowed(false);

            if (step == 1) yield return AfterRemovePlant1();
            else if (step == 2) yield return AfterRemovePlant2();
            else yield return AfterRemovePlant3();
        }
    }

    // ---------------- VIẾT LOGIC CỦA BẠN Ở ĐÂY ----------------

    private IEnumerator AfterRemovePlant1()
    {
        shovelBlinkEffect.PlayBlink();
        textInstructionShovel2.SetActive(false);
        textInstructionShovel3.SetActive(true);
        Debug.Log("Logic sau lần đào thứ 1");
        yield break;
    }

    private IEnumerator AfterRemovePlant2()
    {
        shovelBlinkEffect.PlayBlink();
        Debug.Log("Logic sau lần đào thứ 2");
        yield break;
    }

    private IEnumerator AfterRemovePlant3()
    {
        bgTextInstructionShovel.SetActive(false);
        textInstructionShovel3.SetActive(false);
        Debug.Log("Logic sau lần đào thứ 3");
        yield break;
    }

    private IEnumerator AfterAllPlantsRemoved()
    {
        CanvasGroup daveGroup = crazyDaveReanim.GetComponent<CanvasGroup>();
        if (daveGroup == null) daveGroup = crazyDaveReanim.gameObject.AddComponent<CanvasGroup>();
        daveGroup.alpha = 1f;
        yield return PlayAndWait(AnimEnter);
        crazyDaveReanim.PlayAnimation(AnimIdle, true);
        yield return PlayDialogueAfterRemovePlantTest();

    }

    private IEnumerator PlayDialogueAfterRemovePlantTest()
    {
        if (backgroundText != null) backgroundText.SetActive(true);
        if (arrowBackgroundText != null) arrowBackgroundText.SetActive(true);

        int lastIndex = Mathf.Clamp(countTextEnd, 0, textArray.Length - 1);

        for (int i = countTextStart + 1; i <= lastIndex + 1; i++)
        {
            if (i <= lastIndex)
            {
                if (i > 0 && textArray[i - 1] != null) textArray[i - 1].SetActive(false);
                if (textArray[i] != null) textArray[i].SetActive(true);
                if (textTapToContinue != null) textTapToContinue.SetActive(false);

                if(i == 9)
                {
                    yield return PlayAndWait("anim_talk_handing", true);
                    crazyDaveReanim.PlayAnimation("anim_idle_handing", true, null, true);
                }
                else if (i == 11)
                {
                    yield return PlayAndWait("anim_crazy");
                    crazyDaveReanim.PlayAnimation(AnimIdle, true);
                }
                else
                {
                    string talkAnim = CountWords(GetTextContent(textArray[i])) <= smallTalkMaxWords
                        ? AnimSmallTalk
                        : AnimMediumTalk;

                    yield return PlayAndWait(talkAnim);
                    crazyDaveReanim.PlayAnimation(AnimIdle, true);
                }
            }

            if(i == 8)
            {
                lineRed.SetActive(true);
            }

            if (i == lastIndex)
            {
                if (textTapToContinue != null) textTapToContinue.SetActive(true);
                yield return WaitForClick();
                continue;
            }

            if (i == lastIndex + 1)
            {
                break;
            }

            if (textTapToContinue != null) textTapToContinue.SetActive(true);
            yield return WaitForClick();
        }
        textArray[countTextEnd].SetActive(false);
        if (backgroundText != null) backgroundText.SetActive(false);
        if (arrowBackgroundText != null) arrowBackgroundText.SetActive(false);
        if (textTapToContinue != null) textTapToContinue.SetActive(false);
        textArray[countTextStart].SetActive(false);

        crazyDaveReanim.PlayAnimation("anim_leave", false, () =>
        {
            CanvasGroup daveGroup = crazyDaveReanim.GetComponent<CanvasGroup>();
            if (daveGroup == null) daveGroup = crazyDaveReanim.gameObject.AddComponent<CanvasGroup>();
            daveGroup.alpha = 0f;

            settingGUI.SetActive(true);
            for(int i = 0; i < lawnParent.transform.childCount; i++)
            {
                var child = lawnParent.transform.GetChild(i);
                if (child != null) child.gameObject.SetActive(true);
            }
        });
    }


    // -----------------------------------------------------------

    private IEnumerator PlayDialogue()
    {
        if (backgroundText != null) backgroundText.SetActive(true);
        if (arrowBackgroundText != null) arrowBackgroundText.SetActive(true);

        int lastIndex = Mathf.Clamp(countTextStart, 0, textArray.Length - 1);

        for (int i = 0; i <= lastIndex + 1; i++)
        {
            if(i <= lastIndex)
            {
                if (i > 0 && textArray[i - 1] != null) textArray[i - 1].SetActive(false);
                if (textArray[i] != null) textArray[i].SetActive(true);
                if (textTapToContinue != null) textTapToContinue.SetActive(false);

                string talkAnim = CountWords(GetTextContent(textArray[i])) <= smallTalkMaxWords
                    ? AnimSmallTalk
                    : AnimMediumTalk;

                yield return PlayAndWait(talkAnim);
                crazyDaveReanim.PlayAnimation(AnimIdle, true);
            }

            if (i == lastIndex)
            {
                if (textTapToContinue != null) textTapToContinue.SetActive(true);
                yield return WaitForClick();
                continue;
            }

            if(i == lastIndex + 1)
            {
                break;
            }

            if (textTapToContinue != null) textTapToContinue.SetActive(true);
            yield return WaitForClick();
        }

        if (backgroundText != null) backgroundText.SetActive(false);
        if (arrowBackgroundText != null) arrowBackgroundText.SetActive(false);
        if (textTapToContinue != null) textTapToContinue.SetActive(false);
        textArray[countTextStart].SetActive(false);
        bgTextInstructionShovel.SetActive(true);
        textInstructionShovel1.SetActive(true);

        crazyDaveReanim.PlayAnimation("anim_leave", false, () =>
        {
            CanvasGroup daveGroup = crazyDaveReanim.GetComponent<CanvasGroup>();
            if (daveGroup == null) daveGroup = crazyDaveReanim.gameObject.AddComponent<CanvasGroup>();
            daveGroup.alpha = 0f;
            shovelBlinkEffect.PlayBlink();
            arrowShovel.SetActive(true);
        });
    }

    private void CreatePeashooterPlant()
    {
        createPlantManager.PlantOnCell(peashooterPlantData, lawnCell1);
        createPlantManager.PlantOnCell(peashooterPlantData, lawnCell2);
        createPlantManager.PlantOnCell(peashooterPlantData, lawnCell3);
    }

    private IEnumerator PlayAndWait(string animName, bool holdWallnut = false)
    {
        bool done = false;
        if (!crazyDaveReanim.PlayAnimation(animName, false, () => done = true, holdWallnut))
            yield break;
        while (!done) yield return null;
    }

    private IEnumerator WaitForClick()
    {
        yield return null;
        while (!ClickPressed()) yield return null;
    }

    private static bool ClickPressed()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var mouse = UnityEngine.InputSystem.Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    private void HideAllTexts()
    {
        foreach (var t in textArray)
            if (t != null) t.SetActive(false);
    }

    private static string GetTextContent(GameObject go)
    {
        if (go == null) return "";
        var tmp = go.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) return tmp.text;
        var ui = go.GetComponentInChildren<Text>(true);
        return ui != null ? ui.text : "";
    }

    private static int CountWords(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return 0;
        return s.Split(new[] { ' ', '\n', '\t', '\r' }, System.StringSplitOptions.RemoveEmptyEntries).Length;
    }
}