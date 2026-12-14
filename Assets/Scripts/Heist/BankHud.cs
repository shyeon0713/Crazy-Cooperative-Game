using UnityEngine;
using UnityEngine.UI;

namespace Heist
{
    /// <summary>은행 스테이지 HUD.</summary>
    public class BankHud : MonoBehaviour
    {
        public Graphic timer;           // 20초 미만이면 빨간색
        public Graphic money;
        public Graphic itemCount;
        public Graphic toast;
        public RectTransform tagArea;   // 화면 전체 크기. 이름표가 여기에 생긴다
        public RectTransform tagTemplate;
    }
}
