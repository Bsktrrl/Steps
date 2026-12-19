using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.UI;

public class DialogueManager : Singleton<DialogueManager>
{
    [Header("Attachments")]
    public GameObject dialogueCanvas;
    public TextMeshProUGUI nameText;

    [Header("Language")]
    public int languageAmount;

    [Header("Sound")]
    public AudioSource typingSound;
    public AudioClip typeClip;

    [Header("Button")]
    public int selectedButton = -1;

    [Header("Arrow")]
    public Image arrowImage;
    public Image nameBoxImage;

    [Header("ActiveNPC")]
    public Interactable_NPC npcObject;
    // Cutscenes keep the script and input cursor separate from the NPC performing the lines.
    private Interactable_NPC cutsceneReader;
    internal Interactable_NPC DialogueReader => cutsceneReader ? cutsceneReader : npcObject;
    public NPCs activeNPC;
    public int segmentTotal;
    public int currentSegement;

    [Header("Animator - Closing Animation")]
    public List<Animator> closingMenuAnimatorList = new List<Animator>();
    public float closingMenuDelay = 0.5f;

    bool isFirstTimeDialogue;
    public bool CanAdvanceDialogue { get; private set; }
    bool isEndingDialogue;

    NPCManager nPCManager;

    internal bool IsSpeaking(Interactable_NPC npc) => !isEndingDialogue && npcObject == npc && npc.isInteracting;

    internal void BindCutsceneSpeaker(Interactable_NPC reader, Interactable_NPC actor)
    {
        cutsceneReader = reader;
        npcObject = actor ? actor : reader;
        reader.isInteracting = true;
        npcObject.isInteracting = true;
    }


    //--------------------


    private void Awake()
    {
        typingSound.clip = typeClip;

        languageAmount = Enum.GetValues(typeof(Languages)).Length;
    }

    private void Start()
    {
        nPCManager = FindAnyObjectByType<NPCManager>();
    }

    private void OnEnable()
    {
        TypewriterEffect.Action_Typewriting_Finished += SetupArrow;

        isFirstTimeDialogue = false;
    }
    private void OnDisable()
    {
        Movement.ExistingInstance?.SetDialoguePreviewsHidden(this, false);
        TypewriterEffect.Action_Typewriting_Finished -= SetupArrow;
    }


    //--------------------


    public void SetupDialogueSegment_toDisplay(NPCs npc, string dialogueText, LanguageOptions languageSection)
    {
        CanAdvanceDialogue = false; // Do not accept input until this line has finished appearing.
        OptionBoxes.Instance.HideOptions();
        HideArrow();

        activeNPC = npc;
        SetupNPCNameText_toDisplay(npc.ToString());
        SelectColor(nameBoxImage, ColorVariants.Normal);

        //Set dialogueBox active, if not
        if (!dialogueCanvas.activeInHierarchy)
        {
            StartDialogue();
        }

        if (cutsceneReader || isFirstTimeDialogue)
        {
            ShowDialogueText(npc, dialogueText, languageSection);
        }
        else
        {
            isFirstTimeDialogue = true;
            StartCoroutine(DialogueTextApperance_Delay(npc, dialogueText, languageSection, npcObject));
        }
    }
    IEnumerator DialogueTextApperance_Delay(NPCs npc, string dialogueText, LanguageOptions languageSection, Interactable_NPC speaker)
    {
        yield return new WaitForSeconds(0.45f);

        if (speaker && IsSpeaking(speaker))
            ShowDialogueText(npc, dialogueText, languageSection);
    }
    void ShowDialogueText(NPCs npc, string dialogueText, LanguageOptions languageSection)
    {
        // Prepare options first: an empty dialogue line can finish typing immediately.
        OptionBoxes.Instance.SetupOptions(npc, languageSection.option1_Text, languageSection.option2_Text, languageSection.option3_Text, languageSection.option4_Text);
        SetupDialogueText_toDisplay(dialogueText);
    }
    void SetupNPCNameText_toDisplay(string _name)
    {
        nameText.text = _name;
    }
    void SetupDialogueText_toDisplay(string _text)
    {
        TypewriterEffect.Instance.ShowText(_text, npcObject);
    }

    public void StartDialogue()
    {
        CanAdvanceDialogue = false;
        isEndingDialogue = false;
        npcObject.isInteracting = true;

        PlayerManager.Instance.npcInteraction = true;
        Movement.ExistingInstance?.SetDialoguePreviewsHidden(this, true);

        dialogueCanvas.SetActive(true);

        if (ButtonMessageManager.Instance != null)
            ButtonMessageManager.Instance.HideInteractionPrompts();
    }
    internal void CloseCutsceneDialogue(Interactable_NPC speaker)
    {
        if (cutsceneReader != speaker) return;
        StopAllCoroutines();
        if (npcObject)
        {
            npcObject.StopDialogueFacialAnimations();
            npcObject.isInteracting = false;
            if (npcObject.TryGetComponent(out NPC_WorldAnimations animations))
                animations.RestoreAfterDialogue();
        }
        speaker.isInteracting = false;
        cutsceneReader = null;
        CanAdvanceDialogue = isFirstTimeDialogue = false;
        dialogueCanvas.SetActive(false);
        npcObject = null;
        activeNPC = NPCs.None;
        currentSegement = segmentTotal = 0;
        PlayerManager.Instance.npcInteraction = false;
        Movement.ExistingInstance?.SetDialoguePreviewsHidden(this, false);
    }

    public IEnumerator EndDialogue(float waitTime)
    {
        if (isEndingDialogue) yield break; // Only one closing coroutine can run.
        isEndingDialogue = true;
        CanAdvanceDialogue = false;
        if (npcObject)
            npcObject.StopDialogueFacialAnimations();

        if (closingMenuAnimatorList.Count > 0)
        {
            for (int i = 0; i < closingMenuAnimatorList.Count; i++)
            {
                closingMenuAnimatorList[i].SetTrigger("Close");
            }
        }

        yield return new WaitForSeconds(waitTime);

        dialogueCanvas.SetActive(false);
        npcObject.isInteracting = false;
        npcObject.hasTalked = true;

        yield return StartCoroutine(CameraController.Instance.StartVirtualCameraBlend_Out(CameraController.Instance.CM_Other));

        if (nPCManager && npcObject != null)
        {
            nPCManager.SetDialogueFinished(npcObject.characterName, npcObject.levelNumber);
        }

        //Reset Stats
        npcObject = null;
        activeNPC = NPCs.None;
        segmentTotal = 0;
        currentSegement = 0;

        PlayerManager playerManager = PlayerManager.Instance;
        playerManager.npcInteraction = false;
        Movement.ExistingInstance?.SetDialoguePreviewsHidden(this, false);
        isEndingDialogue = false;

        // Talk returns through the NPC trigger once range and facing are checked again.
        ButtonMessageManager.Instance.RefreshReadPrompt(playerManager.block_LookingAt_Horizontal);
    }

    void SetupArrow()
    {
        if (isEndingDialogue || npcObject == null) return;

        if (OptionBoxes.Instance.optionButton_1.gameObject.activeInHierarchy || (currentSegement >= segmentTotal) || DialogueReader.dialogueInfo.dialogueSegments[currentSegement].lastSegment)
            HideArrow();
        else
            ShowArrow();

        // The typewriter and option visibility are now both finished.
        CanAdvanceDialogue = true;
    }
    public void ShowArrow()
    {
        SelectColor(arrowImage, ColorVariants.Pressed);

        arrowImage.gameObject.SetActive(true);
    }
    public void HideArrow()
    {
        arrowImage.gameObject.SetActive(false);
    }

    void SelectColor(Image _image, ColorVariants colorVariants)
    {
        switch (activeNPC)
        {
            case NPCs.None:
                break;

            case NPCs.Floriel:
                switch (colorVariants)
                {
                    case ColorVariants.Normal:
                        _image.color = DialogueColors.Instance.floriel_DialogueBox_Normal;
                        break;
                    case ColorVariants.Highlighted:
                        _image.color = DialogueColors.Instance.floriel_DialogueBox_Highlighted;
                        break;
                    case ColorVariants.Selected:
                        _image.color = DialogueColors.Instance.floriel_DialogueBox_Selected;
                        break;
                    case ColorVariants.Pressed:
                        _image.color = DialogueColors.Instance.floriel_DialogueBox_Pressed;
                        break;

                    default:
                        _image.color = DialogueColors.Instance.floriel_DialogueBox_Normal;
                        break;
                }
                break;
            case NPCs.Granith:
                switch (colorVariants)
                {
                    case ColorVariants.Normal:
                        _image.color = DialogueColors.Instance.granith_DialogueBox_Normal;
                        break;
                    case ColorVariants.Highlighted:
                        _image.color = DialogueColors.Instance.granith_DialogueBox_Highlighted;
                        break;
                    case ColorVariants.Selected:
                        _image.color = DialogueColors.Instance.granith_DialogueBox_Selected;
                        break;
                    case ColorVariants.Pressed:
                        _image.color = DialogueColors.Instance.granith_DialogueBox_Pressed;
                        break;

                    default:
                        _image.color = DialogueColors.Instance.granith_DialogueBox_Normal;
                        break;
                }
                break;
            case NPCs.Archie:
                switch (colorVariants)
                {
                    case ColorVariants.Normal:
                        _image.color = DialogueColors.Instance.archie_DialogueBox_Normal;
                        break;
                    case ColorVariants.Highlighted:
                        _image.color = DialogueColors.Instance.archie_DialogueBox_Highlighted;
                        break;
                    case ColorVariants.Selected:
                        _image.color = DialogueColors.Instance.archie_DialogueBox_Selected;
                        break;
                    case ColorVariants.Pressed:
                        _image.color = DialogueColors.Instance.archie_DialogueBox_Pressed;
                        break;

                    default:
                        _image.color = DialogueColors.Instance.archie_DialogueBox_Normal;
                        break;
                }
                break;
            case NPCs.Aisa:
                switch (colorVariants)
                {
                    case ColorVariants.Normal:
                        _image.color = DialogueColors.Instance.aisa_DialogueBox_Normal;
                        break;
                    case ColorVariants.Highlighted:
                        _image.color = DialogueColors.Instance.aisa_DialogueBox_Highlighted;
                        break;
                    case ColorVariants.Selected:
                        _image.color = DialogueColors.Instance.aisa_DialogueBox_Selected;
                        break;
                    case ColorVariants.Pressed:
                        _image.color = DialogueColors.Instance.aisa_DialogueBox_Pressed;
                        break;

                    default:
                        _image.color = DialogueColors.Instance.aisa_DialogueBox_Normal;
                        break;
                }
                break;
            case NPCs.Mossy:
                switch (colorVariants)
                {
                    case ColorVariants.Normal:
                        _image.color = DialogueColors.Instance.mossy_DialogueBox_Normal;
                        break;
                    case ColorVariants.Highlighted:
                        _image.color = DialogueColors.Instance.mossy_DialogueBox_Highlighted;
                        break;
                    case ColorVariants.Selected:
                        _image.color = DialogueColors.Instance.mossy_DialogueBox_Selected;
                        break;
                    case ColorVariants.Pressed:
                        _image.color = DialogueColors.Instance.mossy_DialogueBox_Pressed;
                        break;

                    default:
                        _image.color = DialogueColors.Instance.mossy_DialogueBox_Normal;
                        break;
                }
                break;
            case NPCs.Larry:
                switch (colorVariants)
                {
                    case ColorVariants.Normal:
                        _image.color = DialogueColors.Instance.larry_DialogueBox_Normal;
                        break;
                    case ColorVariants.Highlighted:
                        _image.color = DialogueColors.Instance.larry_DialogueBox_Highlighted;
                        break;
                    case ColorVariants.Selected:
                        _image.color = DialogueColors.Instance.larry_DialogueBox_Selected;
                        break;
                    case ColorVariants.Pressed:
                        _image.color = DialogueColors.Instance.larry_DialogueBox_Pressed;
                        break;

                    default:
                        _image.color = DialogueColors.Instance.larry_DialogueBox_Normal;
                        break;
                }
                break;
            case NPCs.Stepellier:
                switch (colorVariants)
                {
                    case ColorVariants.Normal:
                        _image.color = DialogueColors.Instance.stepellier_DialogueBox_Normal;
                        break;
                    case ColorVariants.Highlighted:
                        _image.color = DialogueColors.Instance.stepellier_DialogueBox_Highlighted;
                        break;
                    case ColorVariants.Selected:
                        _image.color = DialogueColors.Instance.stepellier_DialogueBox_Selected;
                        break;
                    case ColorVariants.Pressed:
                        _image.color = DialogueColors.Instance.stepellier_DialogueBox_Pressed;
                        break;

                    default:
                        _image.color = DialogueColors.Instance.stepellier_DialogueBox_Normal;
                        break;
                }
                break;

            default:
                break;
        }
    }
}

[Serializable]
public class DialogueInfo
{
    public NPCs npcName;
    public List<DialogueSegment> dialogueSegments = new List<DialogueSegment>();

}
[Serializable]
public class DialogueSegment
{
    public string segmentDescription;

    [Header("Segment Info")]
    public bool firstSegment;
    public bool lastSegment;

    [Header("Stats")]
    public List<DialogueStat> statRequired;
    public List<DialogueStat> statToGet;

    [Header("Animations")]
    public List<int> animation_Player = new List<int>();
    public List<int> animation_NPC = new List<int>();
    public List<int> animation_NPC_2 = new List<int>();
    public int cutscene;

    [Header("Dialogue")]
    public List<string> languageDialogueList = new List<string>();

    [Header("Main Link")]
    public int mainLink;

    [Header("Options")]
    public List<LanguageOptions> languageOptionList = new List<LanguageOptions>();
}

[Serializable]
public class LanguageOptions
{
    [Header("Option 1")]
    public string option1_Text;
    public int option1_Linked;
    public int option1_AlternativeLinked;
    public int option1_StoryValue;

    [Header("Option 2")]
    public string option2_Text;
    public int option2_Linked;
    public int option2_AlternativeLinked;
    public int option2_StoryValue;

    [Header("Option 3")]
    public string option3_Text;
    public int option3_Linked;
    public int option3_AlternativeLinked;
    public int option3_StoryValue;

    [Header("Option 4")]
    public string option4_Text;
    public int option4_Linked;
    public int option4_AlternativeLinked;
    public int option4_StoryValue;
}
[Serializable]
public class DialogueStat
{
    public NPCs character;
    public int value;
}

public enum NPCs
{
    None,

    Floriel,
    Granith,
    Archie,
    Aisa,
    Mossy,
    Larry,

    Stepellier
}

public enum ColorVariants
{
    Normal,
    Highlighted,
    Selected,
    Pressed
}
