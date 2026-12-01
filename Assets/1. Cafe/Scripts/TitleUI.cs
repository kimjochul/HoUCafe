using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class TitleUI : MonoBehaviour
{
    public GameObject TitleUIObject;
    public GameObject houImage; 
    public Animator _animator;

    [Header("로딩 화면 UI")]
    public GameObject loadingPanel;     
    public Image loadingProgressBar;    
    
    [Header("튜토리얼 패널")]
    public GameObject tutorialPanel; 

    private List<GameObject> tutorialPages = new List<GameObject>();
    private int currentTutorialIndex = 0;
    private AsyncOperation sceneLoadOperation;

    private void Start()
    {
        TitleUIObject.SetActive(true);
        
        if (loadingPanel != null)
            loadingPanel.SetActive(false);
            
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);
    }

    public void StartButton()
    {
        if (houImage.activeSelf)
        {
            StartCoroutine(LoadSceneAsyncCoroutine(1)); 
        }
    }

    IEnumerator LoadSceneAsyncCoroutine(int sceneIndex)
    {
        // 1. 로딩 패널 및 튜토리얼 부모 패널 켜기
        if (loadingPanel != null) loadingPanel.SetActive(true);
        if (tutorialPanel != null) tutorialPanel.SetActive(true);

        // 2. 자식 패널들을 리스트에 담고 버튼 이벤트 자동 할당
        tutorialPages.Clear();
        foreach (Transform child in tutorialPanel.transform)
        {
            tutorialPages.Add(child.gameObject);
            child.gameObject.SetActive(false);

            // 해당 튜토리얼 패널 하위에 있는 Button 컴포넌트 찾기
            Button nextBtn = child.GetComponentInChildren<Button>();
            if (nextBtn != null)
            {
                // 중복 할당 방지를 위해 기존 리스너 제거 후 추가
                nextBtn.onClick.RemoveAllListeners();
                nextBtn.onClick.AddListener(NextTutorial);
            }
            else
            {
                Debug.LogWarning($"{child.name}에 Next 버튼(Button 컴포넌트)이 없습니다.");
            }
        }

        // 3. 첫 번째 튜토리얼만 켜기 및 변수 초기화
        currentTutorialIndex = 0;
        if (tutorialPages.Count > 0)
        {
            tutorialPages[currentTutorialIndex].SetActive(true);
        }
        UpdateProgressBar();

        // 4. 비동기로 씬 불러오기 시작 (백그라운드 로딩)
        sceneLoadOperation = SceneManager.LoadSceneAsync(sceneIndex);
        sceneLoadOperation.allowSceneActivation = false; 

        yield return null;
    }

    public void NextTutorial()
    {
        if (tutorialPages.Count == 0) return;

        tutorialPages[currentTutorialIndex].SetActive(false);
        currentTutorialIndex++;
        UpdateProgressBar();

        if (currentTutorialIndex < tutorialPages.Count)
        {
            tutorialPages[currentTutorialIndex].SetActive(true);
        }
        else
        {
            // 수정된 부분: 게임 오브젝트가 꺼져도 실행되도록 코루틴 대신 async 호출
            CompleteLoadingAsync();
        }
    }

    private void UpdateProgressBar()
    {
        if (loadingProgressBar != null && tutorialPages.Count > 0)
        {
            loadingProgressBar.fillAmount = (float)currentTutorialIndex / tutorialPages.Count;
        }
    }

    // 수정된 부분: 오브젝트 비활성화 에러를 방지하기 위해 IEnumerator 대신 async/await 사용
    private async void CompleteLoadingAsync()
    {
        // 씬 로딩이 90% 이상 완료될 때까지 프레임 단위로 대기
        while (sceneLoadOperation == null || sceneLoadOperation.progress < 0.9f)
        {
            await System.Threading.Tasks.Task.Yield();
        }
        
        sceneLoadOperation.allowSceneActivation = true;
    }
    
    public void PointerEnter()
    {
        _animator.SetBool("On", true);
    }

    public void PointerExit()
    {
        _animator.SetBool("On", false);
    }
}