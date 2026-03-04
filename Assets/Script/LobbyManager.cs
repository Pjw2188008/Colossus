using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using TMPro; // UI 텍스트용

public class LobbyManager : MonoBehaviourPunCallbacks
{
    [Header("UI 패널 연결")]
    public GameObject mainMenuPanel;    // 메인 화면
    public GameObject multiplayerPanel; // 방 만들기/입장 화면
    public GameObject inRoomPanel;      // 대기실 화면

    [Header("UI 텍스트/입력칸 연결")]
    public TMP_InputField joinCodeInput; // 코드 입력칸
    public TextMeshProUGUI roomCodeText; // 내 방 코드 보여줄 텍스트
    public TextMeshProUGUI statusText;   // 현재 상태 안내 텍스트

    [Header("협동 모드 설정")]
    public byte maxPlayers = 2; // 최대 인원수

    void Start()
    {
        PhotonNetwork.AutomaticallySyncScene = true;
        PhotonNetwork.ConnectUsingSettings();
        statusText.text = "서버에 접속 중...";

        // 처음엔 버튼이 있는 패널을 모두 꺼둡니다!
        mainMenuPanel.SetActive(false);
        multiplayerPanel.SetActive(false);
        inRoomPanel.SetActive(false);
    }

    public override void OnConnectedToMaster()
    {
        // 접속이 완료되면 그때 메인 화면(버튼들)을 짠! 하고 보여줍니다.
        statusText.text = "서버 접속 완료! 모드를 선택하세요.";
        mainMenuPanel.SetActive(true);
    }

    // =====================================
    // 버튼 기능 1: 싱글 / 멀티 화면 전환
    // =====================================
    public void OnClickSinglePlayer()
    {
        // 싱글 모드는 포톤 연결을 끊고 바로 씬을 넘기거나 오프라인 모드를 켭니다.
        PhotonNetwork.OfflineMode = true;
        PhotonNetwork.CreateRoom("SingleRoom");
        PhotonNetwork.LoadLevel("GameScene"); // 싱글 게임 씬으로 이동
    }

    public void OnClickMultiplayer()
    {
        // ? 안전장치: 서버 접속이 완벽히 안 끝났으면 멀티 버튼이 안 눌리게 막기!
        if (!PhotonNetwork.IsConnectedAndReady)
        {
            statusText.text = "아직 서버에 연결 중입니다. 잠시만 기다려주세요!";
            return;
        }

        mainMenuPanel.SetActive(false);
        multiplayerPanel.SetActive(true);
        statusText.text = "방을 만들거나 코드를 입력하세요.";
    }

    // =====================================
    // 버튼 기능 2: 방 만들기 / 입장하기
    // =====================================
    public void OnClickCreateRoom()
    {
        // ? 방 만들기 전에도 한 번 더 확인!
        if (!PhotonNetwork.IsConnectedAndReady) return;

        string randomCode = GenerateRoomCode(); // 5자리 랜덤 코드 생성

        RoomOptions roomOptions = new RoomOptions();
        roomOptions.MaxPlayers = maxPlayers; // 최대 인원 설정
        roomOptions.IsVisible = false;       // 리스트에 안 보이게 숨김

        PhotonNetwork.CreateRoom(randomCode, roomOptions);
        statusText.text = "방 생성 중...";
    }

    public void OnClickJoinRoom()
    {
        // ? 방 입장 전에도 확인!
        if (!PhotonNetwork.IsConnectedAndReady) return;

        string code = joinCodeInput.text.ToUpper();
        if (string.IsNullOrEmpty(code))
        {
            statusText.text = "방 코드를 입력해주세요!";
            return;
        }

        PhotonNetwork.JoinRoom(code);
        statusText.text = "방에 입장하는 중...";
    }

    // =====================================
    // 포톤 콜백: 방 입장 성공 시
    // =====================================
    public override void OnJoinedRoom()
    {
        statusText.text = "방 입장 완료!";

        // 대기실 화면 켜기
        multiplayerPanel.SetActive(false);
        inRoomPanel.SetActive(true);

        if (PhotonNetwork.IsMasterClient)
        {
            roomCodeText.text = "내 방 코드: " + PhotonNetwork.CurrentRoom.Name;
        }
        else
        {
            roomCodeText.text = "방장 대기 중... (방 코드: " + PhotonNetwork.CurrentRoom.Name + ")";
        }

        CheckAndStartGame();
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        CheckAndStartGame();
    }

    private void CheckAndStartGame()
    {
        // 인원이 꽉 차면 게임 시작!
        if (PhotonNetwork.CurrentRoom.PlayerCount == maxPlayers && PhotonNetwork.IsMasterClient)
        {
            statusText.text = "동료 접속 완료! 게임을 시작합니다...";
            PhotonNetwork.LoadLevel("GameScene");
        }
    }

    // 에러 처리
    public override void OnCreateRoomFailed(short returnCode, string message) { statusText.text = "방 만들기 실패: " + message; }
    public override void OnJoinRoomFailed(short returnCode, string message) { statusText.text = "방 입장 실패! 코드를 확인해주세요."; }

    // 랜덤 방 코드 생성 함수
    private string GenerateRoomCode()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        string code = "";
        for (int i = 0; i < 5; i++) code += chars[Random.Range(0, chars.Length)];
        return code;
    }
}