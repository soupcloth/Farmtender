using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>주류 카테고리. 레시피 선택 UI에서 이 단위로 묶어 보여준다.</summary>
public enum BrewCategory
{
    Beer,
    Wine,
    Whiskey
}

/// <summary>레시피가 요구하는 재료 한 종류와 수량.</summary>
[Serializable]
public class IngredientRequirement
{
    public ItemData item;
    [Min(1)] public int amount = 1;
}

/// <summary>
/// 솥에서 끓이기가 끝난 "원액". 이송 기계가 이 데이터를 발효통에 주입(Inject)한다.
/// 지금은 레시피만 담지만, 품질 같은 값을 여기에 추가하면 솥 → 이송 기계 → 발효통으로 그대로 전달된다.
/// </summary>
[Serializable]
public class WortData
{
    public BrewRecipe recipe;

    public WortData(BrewRecipe recipe)
    {
        this.recipe = recipe;
    }
}

/// <summary>
/// 주류 한 종류의 레시피. 데이터만 담은 ScriptableObject라서 새 주류는 에셋만 만들면 추가된다.
/// Assets > Create > Farmtender > Brew Recipe 로 생성하고, Assets/Resources/Recipes 폴더에 두면
/// 레시피 선택 UI가 자동으로 불러온다.
/// </summary>
[CreateAssetMenu(fileName = "NewBrewRecipe", menuName = "Farmtender/Brew Recipe")]
public class BrewRecipe : ScriptableObject
{
    public const string ResourcesFolder = "Recipes";

    [Header("Identification")]
    public string recipeId;
    public string displayName;
    public BrewCategory category;
    [TextArea(2, 3)] public string description;

    [Header("Ingredients")]
    public List<IngredientRequirement> ingredients = new List<IngredientRequirement>();

    [Header("Timing (real seconds)")]
    [Tooltip("솥에서 끓이는 시간(초)")]
    [Min(0.1f)] public float boilSeconds = 20f;
    [Tooltip("발효통에서 발효하는 시간(초)")]
    [Min(0.1f)] public float fermentSeconds = 40f;

    [Header("Result")]
    [Tooltip("발효가 끝났을 때 발효통에서 받는 아이템")]
    public ItemData resultItem;
    [Min(1)] public int resultAmount = 3;

    public static string GetCategoryLabel(BrewCategory category)
    {
        switch (category)
        {
            case BrewCategory.Beer: return "맥주 (Beer)";
            case BrewCategory.Wine: return "와인 (Wine)";
            case BrewCategory.Whiskey: return "위스키 (Whiskey)";
            default: return category.ToString();
        }
    }

    public string GetDisplayName()
    {
        return string.IsNullOrEmpty(displayName) ? name : displayName;
    }

    /// <summary>Resources/Recipes 폴더의 모든 레시피를 불러온다.</summary>
    public static BrewRecipe[] LoadAll()
    {
        return Resources.LoadAll<BrewRecipe>(ResourcesFolder);
    }
}
