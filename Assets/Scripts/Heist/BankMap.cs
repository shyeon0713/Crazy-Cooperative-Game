using UnityEngine;

namespace Heist
{
    /// <summary>
    /// 은행 맵 프리팹의 루트. 벽·가구는 자유롭게 옮기고, 스폰 위치는
    /// 각 묶음 아래의 빈 오브젝트를 옮기거나 복제·삭제해서 바꾼다.
    /// </summary>
    public class BankMap : MonoBehaviour
    {
        [Header("상호작용 대상")]
        public Transform carZone;    // 이 바닥판 안으로 옮기면 획득. Scale이 구역 크기
        public Transform vaultDoor;  // 금고가 열리면 사라진다

        [Header("스폰 위치 (자식 하나 = 한 자리)")]
        public Transform playerSpawns;   // 6개 이상
        public Transform cashSpawns;
        public Transform goldSpawns;
        public Transform customerSpawns; // 이 중 8~10곳에 손님이 랜덤 생성

        [Header("화면 글자 위치")]
        public Transform infoLabel;
        public Transform vipLabel;
        public Transform vaultLabel;

        void OnDrawGizmos()
        {
            Draw(playerSpawns, new Color(0.2f, 0.5f, 1f), 0.45f);
            Draw(cashSpawns, new Color(0.2f, 0.9f, 0.3f), 0.3f);
            Draw(goldSpawns, new Color(1f, 0.8f, 0.1f), 0.3f);
            Draw(customerSpawns, new Color(1f, 0.3f, 0.5f), 0.45f);
        }

        static void Draw(Transform group, Color color, float radius)
        {
            if (group == null) return;
            Gizmos.color = color;
            foreach (Transform spot in group) Gizmos.DrawWireSphere(spot.position + Vector3.up * radius, radius);
        }
    }
}
