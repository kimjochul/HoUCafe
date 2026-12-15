using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 하트와 경험치 게이지. Player 오브젝트에 붙는다.
/// UI 오브젝트는 Canvas 쪽에 있으므로 인스펙터로 연결한다.
/// </summary>
[RequireComponent(typeof(PlayerLife), typeof(PlayerExp))]
public class PlayerUI : MonoBehaviour
{
    [Header("생명")]
    [Tooltip("왼쪽부터 순서대로 넣을 것")]
    [SerializeField] private Image[] hearts;

    [Tooltip("가득 찬 하트부터 순서대로. [0]=꽉참, [1]=반쪽. 개수는 hitsPerHeart와 맞출 것")]
    [SerializeField] private Sprite[] heartStages;

    [Header("경험치")]
    [Tooltip("Image Type이 Filled여야 한다. 배경이 아니라 안쪽 채워지는 이미지.")]
    [SerializeField] private Image expFillImage;

    [SerializeField] private TMP_Text expText;

    private PlayerLife _playerLife;
    private PlayerExp _playerExp;

    private void Awake()
    {
        _playerLife = GetComponent<PlayerLife>();
        _playerExp = GetComponent<PlayerExp>();
    }

    private void OnEnable()
    {
        _playerLife.OnHitsChanged += RefreshHearts;
        _playerExp.OnExpChanged += RefreshExp;
    }

    private void OnDisable()
    {
        _playerLife.OnHitsChanged -= RefreshHearts;
        _playerExp.OnExpChanged -= RefreshExp;
    }

    private void RefreshHearts(int remainingHits)
    {
        int stagesPerHeart = heartStages.Length;

        for (int i = 0; i < hearts.Length; i++)
        {
            // 이 하트가 담당하는 구간에서 몇 칸이 남았는지
            int hitsForThisHeart = Mathf.Clamp(remainingHits - i * stagesPerHeart, 0, stagesPerHeart);

            if (hitsForThisHeart == 0)
            {
                // 오브젝트를 끄지 않고 enabled만 false로 둔다.
                // SetActive(false)를 쓰면 레이아웃 그룹에서 하트 간격이 흐트러진다.
                hearts[i].sprite = null;
                hearts[i].enabled = false;
                continue;
            }

            hearts[i].enabled = true;

            // 남은 칸이 많을수록 앞쪽 스프라이트. 2칸→[0], 1칸→[1]
            hearts[i].sprite = heartStages[stagesPerHeart - hitsForThisHeart];
        }
    }

    /// <summary>
    /// 숫자는 누적으로(0/16 → 16/32), 게이지는 레벨마다 0부터 다시 찬다.
    /// next가 0이면 더 오를 레벨이 없다는 뜻이다.
    /// </summary>
    private void RefreshExp(float current, int next, float fill)
    {
        expFillImage.fillAmount = Mathf.Clamp01(fill);

        // 0.1짜리 젬 때문에 소수가 생긴다. 숫자는 정수 부분만 보여 주고, 소수는 게이지에만 반영한다
        expText.text = next > 0 ? $"{Mathf.FloorToInt(current)}/{next}" : "Max/Max";
    }

}