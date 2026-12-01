using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 계통 선택 버튼 하나. 아이콘, 이름, 설명만 보여준다.
/// </summary>
public class UpgradeSlot : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text descriptionText;

    private UpgradeManager _manager;
    private UpgradeData _data;

    public void Bind(UpgradeManager manager)
    {
        _manager = manager;

        button.onClick.RemoveListener(OnClick);
        button.onClick.AddListener(OnClick);
    }

    public void Show(UpgradeData data)
    {
        _data = data;

        titleText.text = data.Title;
        descriptionText.text = data.Description;

        // 아이콘이 비어 있으면 이미지를 숨긴다
        bool hasIcon = data.Icon != null;
        iconImage.enabled = hasIcon;
        if (hasIcon) iconImage.sprite = data.Icon;
    }

    private void OnClick()
    {
        if (_data == null || _manager == null) return;

        _manager.SelectUpgrade(_data);
    }
}