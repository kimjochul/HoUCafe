using System.Collections.Generic;
using UnityEngine;

public class BatchBox : MonoBehaviour
{
    public bool isbatch; // true일 때 장비가 배치된 상태
    public GameObject q; // Q 키 UI
    
    private SpriteRenderer _spriteRenderer;

    // ★ 맵에 있는 모든 BatchBox를 담아둘 리스트
    public static List<BatchBox> AllBoxes = new List<BatchBox>();

    private void Awake()
    {
        _spriteRenderer = GetComponent<SpriteRenderer>();
        SetAlpha(0f); 
    }

    private void OnEnable()
    {
        AllBoxes.Add(this); 
    }

    private void OnDisable()
    {
        AllBoxes.Remove(this); 
    }

    public static void ShowAllBoxes(bool show)
    {
        foreach (var box in AllBoxes)
        {
            // 장비를 들었고 && 박스가 비어있을 때만 보이게(0.5) 처리
            if (show && !box.isbatch)
            {
                box.SetAlpha(0.5f);
            }
            else
            {
                box.SetAlpha(0f);
            }
        }
    }

    private void SetAlpha(float alpha)
    {
        if (_spriteRenderer != null && _spriteRenderer.color.a != alpha)
        {
            Color c = _spriteRenderer.color;
            c.a = alpha;
            _spriteRenderer.color = c;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            PlayerInteract.instance.nearbyBoxes.Add(this);
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.gameObject.layer == LayerMask.NameToLayer("Player"))
        {
            PlayerInteract.instance.nearbyBoxes.Remove(this);
            SetPrompt(false);
        }
    }

    public void SetPrompt(bool show)
    {
        if (q != null && q.activeSelf != show)
        {
            q.SetActive(show);
        }
    }

    // 실제 상호작용(배치) 로직. 손에 든 장비(EquipmentData)의 프리팹을 이 자리에 놓는다
    public void TryBatch(Item playerItem)
    {
        if (isbatch || playerItem == null) return;
        if (!(playerItem.itemData is EquipmentData equipment)) return;

        if (equipment.prefab == null)
        {
            Debug.LogWarning($"[BatchBox] {equipment.itemName}의 Prefab이 비어 있어 배치할 수 없다.", equipment);
            return;
        }

        GameObject batchEquipment = Instantiate(equipment.prefab, transform.position, Quaternion.identity);
        batchEquipment.transform.localScale = new Vector3(12.5f, 12.5f, 1f);
        batchEquipment.transform.SetParent(transform); 
        batchEquipment.transform.localPosition = new Vector3(0.119f, 0.352f, 0);
        
        Destroy(playerItem.gameObject);
        
        isbatch = true; 
        SetPrompt(false);
        
        // 방금 장비를 바닥에 내려놓았으므로, 모든 박스를 다시 안 보이게 만듦!
        ShowAllBoxes(false);
    }
}