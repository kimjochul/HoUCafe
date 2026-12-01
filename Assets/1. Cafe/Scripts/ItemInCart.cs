using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ItemInCart : MonoBehaviour
{
    public TextMeshProUGUI productName;
    public TextMeshProUGUI productCount;
    public TextMeshProUGUI productPrice;
    public Button addButton;
    public Button subtractButton;
    
    private int _basePrice; 
    private int _count; 

    private Action _onAddClicked;
    private Action _onSubtractClicked;

    public void Initialize(string name, int price, Action onAdd, Action onSubtract)
    {
        productName.text = name;
        _basePrice = price;
        
        _onAddClicked = onAdd;
        _onSubtractClicked = onSubtract;

        addButton.onClick.AddListener(() => _onAddClicked?.Invoke());
        subtractButton.onClick.AddListener(() => _onSubtractClicked?.Invoke());

        AddCount(); 
    }

    public void AddCount()
    {
        _count++;
        UpdateUI();
    }

    public void SubtractCount()
    {
        _count--;
        UpdateUI();
    }

    private void UpdateUI()
    {
        productCount.text = _count.ToString();
        productPrice.text = (_basePrice * _count).ToString("N0");
    }
    
    public int GetItemTotalPrice()
    {
        return _basePrice * _count;
    }
    
    public int GetItemTotalCount()
    {
        return _count; 
    }
}