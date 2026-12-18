using System;
using UnityEngine;
using UnityEngine.EventSystems;

public class OptionCategoryButton : MonoBehaviour, ISelectHandler
{
    public static event Action Action_CategoryButtonHasBeenSelected;

    [Header("Option Category")]
    public MenuCategories optionCategory;

    public void OnSelect(BaseEventData eventData)
    {
        // Row navigation and adjustment can arrive before the next Update.
        MenuManager.Instance.ChangeMenuCategory(optionCategory);
    }
}
