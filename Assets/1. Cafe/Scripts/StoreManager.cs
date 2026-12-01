using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StoreManager : MonoBehaviour
{
    public static StoreManager Instance;
    
    [Header("Store")]
    public GameObject store;
    public Button[] categoryButtons;
    public Sprite[] storeCategoryImages;
    
    [Header("Product")]
    public Button[] productButtons; // 9개로 고정됨
    public Button prevButton;
    public Button nextButton;
    
    [Header("버튼")]
    public Button buyButton;
    public Button clearButton;
    
    private int[] _mealIDs = { 11, 12, 13, 14, 19, 20, 26, 25 };
    private int[] _drinkIDs = { 15, 16, 17, 22, 24, 27, 28, 29, 30, 31, 32, 61};
    private int[] _dessertIDs = { 14, 15, 18, 19, 21, 22, 23, 24, 30 };
    private int[] _cookerIDs = { 33, 34, 35, 36, 37, 301, 302, 303, 304, 305, 306, 307, 308, 309 };


    // 페이지 관리를 위한 변수
    private int[] _currentTargetIDs; // 현재 선택된 카테고리 배열
    private int _currentPage = 0;    // 현재 페이지 번호 (0부터 시작)
    private int _itemsPerPage = 9; // 한 페이지당 보여줄 개수

    [Header("Shopping Cart")] 
    public GameObject itemInCart;
    public GameObject cartContent;
    public TextMeshProUGUI totalPriceText;
    public TextMeshProUGUI notice;
    private Dictionary<int, ItemInCart> _cartItems = new Dictionary<int, ItemInCart>();

    [Header("Product Delivery")] 
    public GameObject[] boxes;
    public GameObject itemPrefab;

    void Awake()
    {
        if (Instance == null)
            Instance = this;
    }
    
    private void Start()
    {
        prevButton.onClick.AddListener(OnClickPrev);
        nextButton.onClick.AddListener(OnClickNext);
        
        for (int i = 0; i < categoryButtons.Length; i++)
        {
            int index = i;
            categoryButtons[i].onClick.AddListener(() => StoreCategoryChange(index));
        }
        
        buyButton.onClick.AddListener(BuyProduct);
        clearButton.onClick.AddListener(ClearCart);
        
        StoreCategoryChange(0);
    }

    // Store의 상품 배치 (9개의 칸을 넘어서면 다음 칸을 열 수 있는 prevButton,nextButton 활성화
    public void StoreCategoryChange(int index)
    {
        store.GetComponent<Image>().sprite = storeCategoryImages[index];

        _currentPage = 0;
        switch (index)
        {
            case 0: _currentTargetIDs = _mealIDs; break;
            case 1: _currentTargetIDs = _drinkIDs; break;
            case 2: _currentTargetIDs = _dessertIDs; break;
            case 3: _currentTargetIDs = _cookerIDs; break;
            default: return;
        }

        UpdateStoreUI();
    }

    private void UpdateStoreUI()
    {
        for (int i = 0; i < productButtons.Length; i++)
        {
            productButtons[i].gameObject.SetActive(false);
            productButtons[i].onClick.RemoveAllListeners();
        }

        // 1. 현재 페이지의 시작 인덱스 계산 (0페이지는 0번부터, 1페이지는 9번부터)
        int startIndex = _currentPage * _itemsPerPage;

        // 2. 현재 페이지에 해당하는 아이템들만 배치
        for (int i = 0; i < _itemsPerPage; i++)
        {
            int dataIndex = startIndex + i;

            // 전체 데이터 개수를 벗어나면 중단
            if (dataIndex >= _currentTargetIDs.Length) break;

            int currentID = _currentTargetIDs[dataIndex];
            Sprite itemSprite = DataManager.Instance.GetSprite(currentID);

            if (itemSprite != null)
            {
                productButtons[i].gameObject.SetActive(true);
                Image img = productButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = itemSprite;
                }
                int captureID = currentID;
                productButtons[i].onClick.AddListener(() => AddToCart(captureID));
            }
        }

        UpdateButtonStates();
    }
    
    private void UpdateButtonStates()
    {
        prevButton.interactable = (_currentPage > 0);

        int totalPages = (_currentTargetIDs.Length - 1) / _itemsPerPage;
        nextButton.interactable = (_currentPage < totalPages);
    }

    public void OnClickNext()
    {
        _currentPage++;
        UpdateStoreUI();
    }

    public void OnClickPrev()
    {
        _currentPage--;
        UpdateStoreUI();
    }
    
    // 상품을 누르면 장바구니에 담는 기능
    private void AddToCart(int id)
    {
        if (GetTotalCount() >= 9)
        {
            notice.text = "장바구니가 가득 찼습니다. (최대 9개)";
            notice.transform.parent.gameObject.SetActive(true);
            return; 
        }
        
        // 이미 장바구니에 있는 아이템
        if (_cartItems.ContainsKey(id))
        {
            _cartItems[id].AddCount(); // 수량과 가격만 증가
        }
        // 장바구니에 없는 새로운 아이템
        else
        {
            GameObject newCartObj = Instantiate(itemInCart, cartContent.transform);
            ItemInCart cartScript = newCartObj.GetComponent<ItemInCart>();
            
            // Initialize에 람다식으로 Add,Subtract Button이 눌렸을 때 실행될 메서드를 넘겨줍니다.
            cartScript.Initialize(
                DataManager.Instance.GetName(id), 
                DataManager.Instance.GetPrice(id),
                () => IncreaseCartItem(id),
                () => DecreaseCartItem(id)
            );
            
            _cartItems.Add(id, cartScript);
        }
        
        UpdateTotalPriceUI();
    }

    // 장바구니 내 아이템의 화살표 클릭 시 증가
    private void IncreaseCartItem(int id)
    {
        if (GetTotalCount() >= 9)
        {
            notice.text = "장바구니가 가득 찼습니다. (최대 9개)";
            notice.transform.parent.gameObject.SetActive(true);
            return; 
        }

        if (_cartItems.ContainsKey(id))
        {
            _cartItems[id].AddCount();
            UpdateTotalPriceUI();
        }
    }
    
    // 장바구니 내 아이템의 화살표 클릭 시 감소
    private void DecreaseCartItem(int id)
    {
        if (_cartItems.ContainsKey(id))
        {
            _cartItems[id].SubtractCount();
            
            // 수량이 0이 되면 장바구니 목록에서 완전히 삭제
            if (_cartItems[id].GetItemTotalCount() <= 0)
            {
                Destroy(_cartItems[id].gameObject);
                _cartItems.Remove(id);
            }

            UpdateTotalPriceUI();
        }
    }
    
    private int GetTotalCount()
    {
        int totalCount = 0;
        foreach (var item in _cartItems.Values)
        {
            totalCount += item.GetItemTotalCount(); 
        }
        return totalCount;
    }
    
    private int GetTotalPrice()
    {
        int total = 0;
        foreach (var item in _cartItems.Values)
        {
            total += item.GetItemTotalPrice();
        }
        return total;
    }

    private void UpdateTotalPriceUI()
    {
        int total = GetTotalPrice();

        if (totalPriceText != null)
        {
            totalPriceText.text = total.ToString("N0"); 
        }
    }

    public void BuyProduct()
    {
        // 1. 장바구니가 비어있는지 확인
        if (_cartItems.Count == 0)
        {
            notice.text = "장바구니가 비어있습니다.";
            notice.transform.parent.gameObject.SetActive(true);
            return;
        }

        // 2. 플레이어의 소지금이 충분한지 확인
        int totalPrice = GetTotalPrice();
        if (SaveManager.Instance.Money < totalPrice)
        {
            notice.text = "돈이 부족합니다.";
            notice.transform.parent.gameObject.SetActive(true);
            return; 
        }

        // 3. 배열(boxes) 중에서 비활성화된(꺼져있는) 빈 상자 찾기
        GameObject availableBox = null;
        for (int i = 0; i < boxes.Length; i++) 
        {
            if (!boxes[i].activeSelf) 
            {
                availableBox = boxes[i];
                break; 
            }
        }

        // 4. 빈 상자가 없으면 구매 실패 처리
        if (availableBox == null)
        {
            notice.text = "빈 상자가 없습니다. (최대 4개)";
            notice.transform.parent.gameObject.SetActive(true);
            return;
        }

        // 5. 결제 진행 (플레이어 돈 차감 및 UI 업데이트)
        SaveManager.Instance.AddMoney(-totalPrice);

        // 6. 상자 활성화 및 초기화 후 슬롯(Slot) 목록 한 번에 가져오기
        availableBox.SetActive(true);
        
        Box boxComponent = availableBox.GetComponent<Box>();
        if (boxComponent != null)
            boxComponent.InitializeBox(); 
        
        Slot[] slots = availableBox.GetComponentsInChildren<Slot>(true); 
        int slotIndex = 0;
    
        // 7. 장바구니에 있는 물품들을 슬롯에 생성
        foreach (var kvp in _cartItems)
        {
            int itemId = kvp.Key; 
            int itemCount = kvp.Value.GetItemTotalCount(); 
            GameStats.RecordBought(DataManager.Instance.GetItemData(itemId), itemCount);   // 엔딩 기록
        
            for (int i = 0; i < itemCount; i++)
            {
                if (slotIndex < slots.Length) 
                {
                    SpawnProduct(itemId, slots[slotIndex]);
                    slotIndex++;
                }
            }
        }

        // 8. 구매 완료 후 장바구니 비우기
        ClearCartAfterBuy();
    }

    public void SpawnProduct(int id, Slot slot)
    {
        GameObject newProduct = Instantiate(itemPrefab, slot.transform);
        Item newItem = newProduct.GetComponentInChildren<Item>();
        
        newItem.InitializeItem(id); 
    }
    
    private void ClearCartAfterBuy()
    {
        ClearCart();
        
        // 3. 성공 메시지 띄우기
        notice.text = "배달이 완료되었습니다!";
        notice.transform.parent.gameObject.SetActive(true);
    }

    public void ClearCart()
    {
        // 장바구니 UI 목록 아래 자식 전체 삭제
        foreach (Transform child in cartContent.transform)
        {
            Destroy(child.gameObject);
        }
    
        // UI 업데이트
        _cartItems.Clear();
        UpdateTotalPriceUI();
    }
}