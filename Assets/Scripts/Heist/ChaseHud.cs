using UnityEngine;
using UnityEngine.UI;

namespace Heist
{
    /// <summary>
    /// 추격전 HUD. 네 화면은 RawImage에 그려지므로 크기와 위치를 마음대로 바꿔도 된다.
    /// 조준점·지도 표시·부품 이름은 해당 화면 안에 코드가 위치를 잡는다.
    /// </summary>
    public class ChaseHud : MonoBehaviour
    {
        [System.Serializable]
        public class Gauge
        {
            public RectTransform root;   // 게이지 바
            public RectTransform zone;   // 성공 구간 (root의 자식)
            public RectTransform needle; // 바늘 (root의 자식)
            public Graphic label;
        }

        [Header("4분할 화면")]
        public RawImage driveView;
        public RawImage attackView;
        public RawImage mapView;
        public RawImage repairView;

        [Header("운전")]
        public Graphic driverTitle;
        public Graphic speed;
        public Graphic policeCount;
        public Graphic carWarning;

        [Header("공격")]
        public Graphic gunnerTitle;
        public RectTransform crosshairTemplate; // 자식 글자 = 남은 탄
        public RectTransform shieldIcon;

        [Header("지도")]
        public Graphic mapTitle;
        public RectTransform cursor;
        public RectTransform routeDotTemplate;
        public RectTransform hideoutMarker;
        public RectTransform policeTemplate;
        public RectTransform pingMarker;
        public RectTransform carMarker;          // 위쪽을 향하게 만들면 진행 방향으로 회전

        [Header("수리")]
        public Graphic repairTitle;
        public Graphic carHealth;
        public Graphic[] partLabels; // 앞왼, 앞오른, 뒤왼, 뒤오른, 엔진
        public Gauge[] gauges;       // 수리 담당 2명까지

        [Header("공통")]
        public Graphic items;
        public Graphic toast;
    }
}
