using UnityEngine;
using Photon.Pun;

public class MovingAnchor : MonoBehaviourPun
{
    [Header("이동 설정")]
    [Tooltip("시작 위치를 기준으로 도착할 위치(오프셋)를 정합니다.")]
    public Vector3 targetOffset = new Vector3(5f, 0f, 0f); // X축으로 5만큼 이동이 기본값
    public float moveSpeed = 3f; // 이동 속도 (일정한 속도)
    public bool isActivated = false; // 빛을 받으면 true가 되어 움직임 시작
    private Vector3 startPos;
    private Vector3 endPos;
    private bool movingToEnd = true; // 지금 도착점을 향해 가고 있는가?
    // ⭐ 바인드(정지) 상태를 확인하기 위한 변수 추가
    private BindableObject bindableObj;
    private void Start()
    {
        // 게임 시작 시, 현재 위치를 시작점(A)으로, 오프셋을 더한 위치를 도착점(B)으로 저장
        startPos = transform.position;
        endPos = startPos + targetOffset;
        // ⭐ 시작할 때 BindableObject 컴포넌트를 미리 찾아둡니다.
        bindableObj = GetComponent<BindableObject>();
    }

    private void Update()
    {
        // 빛(E키)을 받아 활성화되었을 때만 움직입니다.
        if (!isActivated)
            return;
        // ⭐ 핵심 추가: 어둠 플레이어의 구속(Bind) 스킬에 맞아 정지 상태라면, 이동 코드를 무시하고 가만히 있습니다!
        if (bindableObj != null && bindableObj.isBound)
            return;
        // 현재 가야 할 목적지 설정 (A -> B, B -> A)
        Vector3 target = movingToEnd ? endPos : startPos;
        // MoveTowards: 일정한 속도로 목표를 향해 부드럽게 이동합니다.
        transform.position = Vector3.MoveTowards(transform.position, target, moveSpeed * Time.deltaTime);
        // 목적지에 거의 다 도착했다면? -> 방향 반전!
        if (Vector3.Distance(transform.position, target) < 0.01f)
        {
            movingToEnd = !movingToEnd; // 반대 방향으로 가도록 스위치 변경
        }
    }

    [PunRPC]
    // 플레이어의 빛(E키)에 닿으면 PlayerController가 호출하는 함수
    public void ActivateAnchor()
    {
        isActivated = true;
    }

    // 에디터에서 이동 경로를 미리 보여주는 기능
    private void OnDrawGizmos()
    {
        // 게임 실행 중일 때와 아닐 때를 구분해서 선을 그립니다.
        Vector3 currentStart = Application.isPlaying ? startPos : transform.position;
        Vector3 currentEnd = currentStart + targetOffset;
        // 눈에 잘 띄는 자주색(Magenta)으로 그립니다.
        Gizmos.color = Color.magenta;
        // 1. 시작점과 도착점을 이어주는 이동 경로 선
        Gizmos.DrawLine(currentStart, currentEnd);
        // 2. 시작 위치(A)와 도착 위치(B)에 동그라미 표시
        Gizmos.DrawWireSphere(currentStart, 0.3f);
        Gizmos.DrawWireSphere(currentEnd, 0.3f);
    }
}
