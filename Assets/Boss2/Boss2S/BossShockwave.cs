using UnityEngine;

public class BossShockwave : MonoBehaviour
{
    private float speed;
    private int damage;
    private LayerMask playerLayer;
    private float direction;
    // ⭐ [수정됨] isMaster 대신 '데미지를 줄 수 있는 진짜 파동인가?'를 판별하는 변수로 변경했습니다.
    private bool canDamage;
    // 보스가 파동을 생성할 때 이 함수를 불러서 속도, 데미지, 방향을 세팅해 줍니다.
    public void Setup(float dir, int dmg, float spd, LayerMask layer, bool canDmg)
    {
        direction = dir;
        damage = dmg;
        speed = spd;
        playerLayer = layer;
        canDamage = canDmg; // Boss2Controller가 넘겨준 '진짜 타겟 여부'를 저장합니다.
        // 왼쪽으로 가는 파동이면 이미지를 좌우 반전시킵니다.
        if (dir < 0)
        {
            Vector3 scale = transform.localScale;
            scale.x = -Mathf.Abs(scale.x);
            transform.localScale = scale;
        }

        // 4초 뒤에는 화면 밖으로 나갔을 테니 메모리 확보를 위해 삭제합니다.
        Destroy(gameObject, 4f);
    }

    private void Update()
    {
        // 매 프레임마다 설정된 방향(좌/우)으로 서서히 전진합니다.
        transform.Translate(Vector3.right * direction * speed * Time.deltaTime);
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        // ⭐ [핵심 수정] 페이크 화면에서 생성된 가짜 파동이면 데미지를 무시합니다!
        if (!canDamage)
            return;
        // 부딪힌 오브젝트가 플레이어 레이어인지 확인합니다.
        if (((1 << col.gameObject.layer) & playerLayer) != 0)
        {
            PlayerController pc = col.GetComponent<PlayerController>();
            if (pc != null)
            {
                pc.TakeDamage(damage);
            }
        }
    }
}
