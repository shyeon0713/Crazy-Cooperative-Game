using UnityEngine;
using UnityEngine.UI;

namespace Heist
{
    /// <summary>메뉴 화면 하나 (로비, 아침, 결과 등). 글자는 코드가 넣는다.</summary>
    public class MenuScreen : MonoBehaviour
    {
        public Phase phase;
        public Graphic title;             // Text 또는 TextMeshPro
        public Graphic body;
        public Button[] buttons;          // 선택지 순서대로. 남는 버튼은 숨긴다
        public GameObject[] selectedMarks; // 선택) 게임패드/키보드로 고른 버튼에 켜지는 표시
    }
}
