using UnityEngine;

public class GameQuitManager : MonoBehaviour
{
    // 💡 버튼을 눌렀을 때 실행될 "게임 종료" 함수입니다.
    public void QuitGame()
    {
        Debug.Log("게임을 종료합니다!");

        // 1. 실제 빌드된 게임(exe 파일 등)에서 프로그램을 끕니다.
        Application.Quit();

        // 2. 유니티 에디터 안에서 테스트할 때 플레이 모드를 꺼주는 역할입니다.
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}