using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using TMPro; // UI 텍스트용
using UnityEngine.UI; // UI 버튼 제어용

public class LobbyManager : MonoBehaviourPunCallbacks
{
    [Header("빛의 인도자 (방 만들기)")]
    public Button createRoomBtn; // 왼쪽: 방 생성 버튼
    public TextMeshProUGUI roomCodeText; // 왼쪽: 생성된 방 코드를 보여줄 텍스트
    [Header("어둠의 추적자 (방 접속하기)")]
    public Button joinRoomBtn; // 오른쪽: 접속 버튼
    public TMP_InputField joinCodeInput; // 오른쪽: 코드 입력칸
    [Header("공용 UI")]
    public TextMeshProUGUI statusText; // 중앙/하단: 현재 상태 안내 텍스트
    [Header("협동 모드 설정")]
    public byte maxPlayers = 2; // 최대 인원수
    public LobbySettingsUI settingsUI;
    [Header("서버 연결")]
    [Min(5f)] public float connectionTimeout = 30f;

    private bool isConnecting;
    private bool connectionTimedOut;
    private bool isStartingGame;
    private float connectionStartedAt;
    private int lastDisplayedSecond;

    private void Start()
    {
        PhotonNetwork.AutomaticallySyncScene = true;
        roomCodeText.text = "방 코드: 대기중";
        ConnectToServer();
    }

    // 기존 방 만들기/입장 버튼으로도 연결 실패 후 재시도할 수 있습니다.
    public void ConnectToServer()
    {
        if (isConnecting)
            return;

        SetButtonsInteractable(false);
        if (PhotonNetwork.InRoom)
        {
            OnJoinedRoom();
            return;
        }

        if (CanUseMatchmaking())
        {
            OnConnectedToMaster();
            return;
        }

        isConnecting = true;
        connectionTimedOut = false;
        connectionStartedAt = Time.realtimeSinceStartup;
        lastDisplayedSecond = 0;
        statusText.text = "서버에 접속 중...";

        // 진행 중인 연결은 콜백을 기다리고, 새 연결만 요청합니다.
        if (!PhotonNetwork.IsConnected && !PhotonNetwork.ConnectUsingSettings())
            ShowConnectionFailure("서버 연결을 시작하지 못했습니다.");
    }

    private void Update()
    {
        if (!isConnecting)
            return;

        float elapsed = Time.realtimeSinceStartup - connectionStartedAt;
        if (elapsed >= Mathf.Max(5f, connectionTimeout))
        {
            isConnecting = false;
            connectionTimedOut = true;
            statusText.text = "서버 응답이 늦어 연결을 정리하고 있습니다...";
            // 연결 종료 콜백 전에는 재접속을 허용하지 않습니다.
            PhotonNetwork.Disconnect();
            return;
        }

        int seconds = Mathf.FloorToInt(elapsed);
        if (seconds >= 5 && seconds != lastDisplayedSecond)
        {
            lastDisplayedSecond = seconds;
            statusText.text = $"서버에 접속 중... ({seconds}초)";
        }
    }

    private static bool CanUseMatchmaking()
    {
        return PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InRoom &&
            (PhotonNetwork.NetworkClientState == ClientState.ConnectedToMasterServer ||
             PhotonNetwork.NetworkClientState == ClientState.JoinedLobby);
    }

    public override void OnConnectedToMaster()
    {
        isConnecting = false;
        connectionTimedOut = false;
        // 서버 접속이 완료되면 버튼을 활성화합니다.
        statusText.text = "서버 접속 완료! 방을 만들거나 접속하세요.";
        SetButtonsInteractable(true);
        Debug.Log($"[Lobby] 서버 연결 완료: region={PhotonNetwork.CloudRegion}, " +
            $"elapsed={Time.realtimeSinceStartup - connectionStartedAt:F1}s, ping={PhotonNetwork.GetPing()}ms");
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        isStartingGame = false;
        roomCodeText.text = "방 코드: 대기중";
        string message = connectionTimedOut
            ? "서버 연결 시간이 초과되었습니다."
            : "서버 연결이 끊겼습니다.";
        ShowConnectionFailure(message);
        Debug.LogWarning($"[Lobby] 연결 종료: cause={cause}, state={PhotonNetwork.NetworkClientState}");
    }

    private void ShowConnectionFailure(string message)
    {
        isConnecting = false;
        statusText.text = message + " 인터넷 연결을 확인하고 방 만들기/접속 버튼을 눌러 재접속하세요.";
        SetButtonsInteractable(true);
    }

    private bool EnsureMatchmakingReady()
    {
        if (CanUseMatchmaking())
            return true;
        if (!PhotonNetwork.IsConnected)
            ConnectToServer();
        return false;
    }

    // =====================================
    // 왼쪽 패널: 방 만들기 (빛의 인도자)
    // =====================================
    public void OnClickCreateRoom()
    {
        if (!EnsureMatchmakingReady())
            return;
        // 중복 클릭을 막기 위해 버튼들을 잠급니다.
        createRoomBtn.interactable = false;
        joinRoomBtn.interactable = false;
        string randomCode = GenerateRoomCode(); // 5자리 랜덤 코드 생성
        RoomOptions roomOptions = new RoomOptions();
        roomOptions.MaxPlayers = maxPlayers;
        roomOptions.IsVisible = false; // 랜덤 매칭 방지 (코드로만 접속 가능)
        statusText.text = "방을 생성하는 중...";
        if (!PhotonNetwork.CreateRoom(randomCode, roomOptions))
        {
            statusText.text = "방 생성 요청을 보내지 못했습니다. 다시 시도해주세요.";
            ResetButtons();
        }
    }

    // =====================================
    // 오른쪽 패널: 방 접속 (어둠의 추적자)
    // =====================================
    public void OnClickJoinRoom()
    {
        if (!EnsureMatchmakingReady())
            return;
        // Trim()을 써서 유저가 실수로 스페이스바(공백)를 넣어도 무시하고 대문자로 변환합니다.
        string code = joinCodeInput.text.ToUpper().Trim();
        if (string.IsNullOrEmpty(code))
        {
            statusText.text = "방 코드를 먼저 입력해주세요!";
            return;
        }

        createRoomBtn.interactable = false;
        joinRoomBtn.interactable = false;
        statusText.text = "방에 접속하는 중...";
        if (!PhotonNetwork.JoinRoom(code))
        {
            statusText.text = "방 입장 요청을 보내지 못했습니다. 다시 시도해주세요.";
            ResetButtons();
        }
    }

    // =====================================
    // 포톤 네트워크 콜백 (방 입장/생성 결과)
    // =====================================
    public override void OnJoinedRoom()
    {
        isConnecting = false;
        SetButtonsInteractable(false);
        if (PhotonNetwork.IsMasterClient)
        {
            // 방을 판 사람(빛)의 화면: 코드를 화면에 띄워줍니다.
            roomCodeText.text = "방 코드: " + PhotonNetwork.CurrentRoom.Name;
            statusText.text = "방 생성 완료! 플레이어2의 접속을 기다립니다...";
        }
        else
        {
            // 방에 접속한 사람(어둠)의 화면
            statusText.text = "방 접속 완료! 게임을 준비합니다...";
        }

        CheckAndStartGame();
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        // 누군가 방에 들어오면 인원이 다 찼는지 체크합니다.
        CheckAndStartGame();
    }

    private void CheckAndStartGame()
    {
        // 2명이 꽉 찼다면 게임 씬으로 이동!
        if (!isStartingGame && PhotonNetwork.InRoom &&
            PhotonNetwork.CurrentRoom.PlayerCount == maxPlayers && PhotonNetwork.IsMasterClient)
        {
            isStartingGame = true;
            statusText.text = "동료 접속 완료! 게임을 시작합니다...";
            PhotonNetwork.LoadLevel("GameScene"); // 씬 이름이 맞는지 확인하세요!
        }
    }

    // 에러 처리
    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        statusText.text = "방 만들기 실패: " + message;
        ResetButtons();
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        statusText.text = "방 입장 실패! 코드가 틀렸거나 없는 방입니다.";
        ResetButtons();
    }

    private void ResetButtons()
    {
        // 실패했을 경우 다시 누를 수 있게 버튼 잠금 해제
        SetButtonsInteractable(CanUseMatchmaking());
    }

    private void SetButtonsInteractable(bool interactable)
    {
        createRoomBtn.interactable = interactable;
        joinRoomBtn.interactable = interactable;
    }

    // 랜덤 방 코드 생성 (5자리)
    private string GenerateRoomCode()
    {
        const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        string code = "";
        for (int i = 0; i < 5; i++)
            code += chars[Random.Range(0, chars.Length)];
        return code;
    }

    // =====================================
    // 중앙 패널: 공용 버튼 (설정 / 나가기)
    // =====================================
    public void OnClickSettings()
    {
        if (settingsUI != null)
            settingsUI.Open();
    }

    public void OnClickExitGame()
    {
        // 게임 완전 종료
        Debug.Log("게임 종료!");
        Application.Quit();
    }
}
