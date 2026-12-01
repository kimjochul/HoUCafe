using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using System.Text;

public class DataManager : MonoBehaviour
{
    public static DataManager Instance { get; private set; }

    [Header("아이템 데이터 등록")] 
    public List<ItemData> itemDataList = new List<ItemData>();
    
    [Header("아이템 프리펩")]
    public GameObject itemPrefab;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
    }

    /// <summary>
    /// Item Data List의 id, 이름, 가격을 콘솔에 한 번에 찍는다. 플레이하지 않아도 된다.
    /// 인스펙터에서 DataManager 컴포넌트 오른쪽 위 ⋮(또는 우클릭) → "아이템 목록 출력".
    /// 한 줄에 한 아이템, 칸은 탭으로 나눈다. 콘솔에서 로그를 누르고 아래 칸의 글을 통째로 복사하면 된다.
    /// </summary>
    [ContextMenu("아이템 목록 출력")]
    private void LogItemTable()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"[아이템 목록] {itemDataList.Count}개");
        sb.AppendLine("index\tid\titemName\titemPrice");

        for (int i = 0; i < itemDataList.Count; i++)
        {
            ItemData data = itemDataList[i];
            sb.AppendLine(data == null
                ? $"{i}\t(비어 있음)\t\t"
                : $"{i}\t{data.id}\t{data.itemName}\t{data.itemPrice}");
        }

        Debug.Log(sb.ToString(), this);
    }

    public ItemData GetItemData(int id)
    {
        for (int i = 0; i < itemDataList.Count; i++)
        {
            if (itemDataList[i].id == id)
            {
                return itemDataList[i];
            }
        }

        Debug.LogError($"{id}번 ID에 해당하는 아이템 정보가 없다");
        return null;
    }

    public Sprite GetSprite(int id)
    {
        ItemData data = GetItemData(id);

        if (data == null)
        {
            Debug.Log("item id가 없습니다");
            return null;
        }
        
        return data.itemSprite;
    }
    
    public int GetPrice(int id)
    {
        ItemData data = GetItemData(id);
        
        if (data == null)
        {
            Debug.Log("item id가 없습니다");
            return 0;
        }
        
        return data.itemPrice;
    }
    
    public string GetName(int id)
    {
        ItemData data = GetItemData(id);
        
        if (data == null)
        {
            Debug.Log("item id가 없습니다");
            return string.Empty;
        }
        
        return data.itemName;
    }

    public int GetStack(int id)
    {
        ItemData data = GetItemData(id);
        
        if (data == null)
        {
            Debug.Log("item id가 없습니다");
            return 0;
        }
        
        return data.stackAmount;
    }
    
    public void SpawnItem(int id, Transform slotTransform)
    {
        GameObject newProduct = Instantiate(itemPrefab, slotTransform);
        Item newItem = newProduct.GetComponentInChildren<Item>();
        
        newItem.InitializeItem(id); 
    }
    
}