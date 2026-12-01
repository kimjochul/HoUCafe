using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct CookRecipe
{
    public ItemData baseTool;     
    public ItemData ingredient;   
    public ItemData resultItem;  
}

public class StoveManager : MonoBehaviour
{
    public static StoveManager Instance;

    [Header("스토브 요리 조합식 목록")]
    public List<CookRecipe> recipes = new List<CookRecipe>();

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }
    
    public ItemData GetRecipeResult(int baseToolId, int ingredientId)
    {
        foreach (CookRecipe recipe in recipes)
        {
            if (recipe.baseTool.id == baseToolId && recipe.ingredient.id == ingredientId)
            {
                return recipe.resultItem;
            }
        }
        
        return DataManager.Instance.GetItemData(999); 
    }
}