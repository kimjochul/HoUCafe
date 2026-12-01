using UnityEngine;

public class BoxObserver : MonoBehaviour
{
    private Box _myBox;

    // Box.cs에서 이 함수를 통해 자신(상자)을 연결해줄 겁니다.
    public void SetBox(Box box)
    {
        _myBox = box;
    }

    // 유니티 내장 함수: 자식 오브젝트(Item)가 들어오거나 나갈 때 자동 실행됨
    private void OnTransformChildrenChanged()
    {
        if (_myBox != null)
        {
            _myBox.CheckEmptyState();
        }
    }
}
