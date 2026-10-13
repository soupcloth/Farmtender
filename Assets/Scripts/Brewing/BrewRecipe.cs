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

    /// <summary>솥에서 끓이는 시간. 모든 술이 게임 시간 1시간으로 같다.</summary>
    public const float BoilHours = 1f;
    public const float BoilMinutes = BoilHours * 60f;

    [Header("Timing (in-game hours)")]
    [Tooltip("발효통에서 발효하는 시간 (게임 시간 기준, 시간 단위). 24 = 게임 하루")]
    [Min(0.1f)] public float fermentHours = 24f;

    /// <summary>발효 시간을 게임 분으로.</summary>
    public float FermentMinutes => Mathf.Max(1f, fermentHours * 60f);

    [Header("Result")]
    [Tooltip("바 선반에서 한 번 뽑을 때마다 받는 아이템 (한 잔)")]
    public ItemData resultItem;
    [Tooltip("예전에 쓰던 값(발효통에서 한꺼번에 받던 개수). 지금은 쓰지 않는다")]
    [Min(1)] public int resultAmount = 3;
    [Tooltip("이 술이 담긴 발효통 하나에서 뽑을 수 있는 횟수. 0이면 종류별 기본값(맥주 15, 와인 20, 증류주 30)을 쓴다")]
    [Min(0)] public int pourCountOverride = 0;

    // 종류별 기본 횟수 (용량이 아니라 "몇 번 뽑을 수 있는지")
    public const int BeerPours = 15;
    public const int WinePours = 20;
    public const int SpiritPours = 30; // 위스키, 럼 등 증류주

    /// <summary>이 술이 담긴 발효통 하나에서 뽑을 수 있는 횟수.</summary>
    public int PourCount
    {
        get
        {
            if (pourCountOverride > 0) return pourCountOverride;
            switch (category)
            {
                case BrewCategory.Beer: return BeerPours;
                case BrewCategory.Wine: return WinePours;
                default: return SpiritPours; // 위스키를 비롯한 증류주
            }
        }
    }

    /// <summary>카테고리별 술 색 (호스 연출의 액체 색 등).</summary>
    public static Color GetCategoryColor(BrewCategory category)
    {
        switch (category)
        {
            case BrewCategory.Beer: return new Color(0.95f, 0.72f, 0.25f, 1f);
            case BrewCategory.Wine: return new Color(0.78f, 0.30f, 0.45f, 1f);
            default: return new Color(0.80f, 0.50f, 0.25f, 1f);
        }
    }

    public static string GetCategoryLabel(BrewCategory category)
    {
        switch (category)
        {
            case BrewCategory.Beer: return BrewingUtil.T("brew_cat_beer");
            case BrewCategory.Wine: return BrewingUtil.T("brew_cat_wine");
            case BrewCategory.Whiskey: return BrewingUtil.T("brew_cat_whiskey");
            default: return category.ToString();
        }
    }

    /// <summary>현재 언어의 레시피 이름. 번역 키는 recipeId이고, 번역이 없으면 displayName을 쓴다.</summary>
    public string GetDisplayName()
    {
        if (!string.IsNullOrEmpty(recipeId))
        {
            string text = BrewingUtil.T(recipeId);
            if (text != recipeId) return text;
        }
        return string.IsNullOrEmpty(displayName) ? name : displayName;
    }

    /// <summary>현재 언어의 설명. 번역 키는 recipeId + "_desc"이고, 번역이 없으면 description을 쓴다.</summary>
    public string GetDescription()
    {
        if (!string.IsNullOrEmpty(recipeId))
        {
            string key = recipeId + "_desc";
            string text = BrewingUtil.T(key);
            if (text != key) return text;
        }
        return description;
    }

    /// <summary>Resources/Recipes 폴더의 모든 레시피를 불러온다.</summary>
    public static BrewRecipe[] LoadAll()
    {
        return Resources.LoadAll<BrewRecipe>(ResourcesFolder);
    }
}
