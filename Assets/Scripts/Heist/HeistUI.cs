using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Heist
{
    /// <summary>
    /// Canvas 루트. 코드는 여기와 각 패널에 연결된 오브젝트에 값만 넣는다.
    /// 모양·배치·이미지는 자유롭게 바꿔도 되고, 연결이 비어 있으면 그 항목만 건너뛴다.
    /// </summary>
    public class HeistUI : MonoBehaviour
    {
        public MenuScreen[] menus;
        public BankHud bank;
        public ChaseHud chase;

        public void HideAll()
        {
            foreach (var m in menus) Show(m, false);
            Show(bank, false);
            Show(chase, false);
        }

        public MenuScreen Menu(Phase phase) => System.Array.Find(menus, m => m != null && m.phase == phase);

        // ---------- 공통 도우미 ----------

        public static void Show(Component c, bool on)
        {
            if (c != null) c.gameObject.SetActive(on);
        }

        /// <summary>Text와 TextMeshPro 어느 쪽을 연결해도 된다.</summary>
        public static void Set(Graphic graphic, string value)
        {
            if (graphic is Text text) text.text = value;
            else if (graphic is TMP_Text tmp) tmp.text = value;
        }

        /// <summary>root 아래에서 글자를 찾아 넣는다. (배경 이미지를 덧붙여도 동작)</summary>
        public static void SetChild(Component root, string value)
        {
            if (root == null) return;
            var text = root.GetComponentInChildren<Text>(true);
            if (text != null) text.text = value;
            else Set(root.GetComponentInChildren<TMP_Text>(true), value);
        }

        public static void Tint(Component root, Color color)
        {
            if (root == null) return;
            foreach (var g in root.GetComponentsInChildren<Graphic>(true)) g.color = color;
        }

        /// <summary>부모 영역의 비율 좌표(0~1)에 놓는다.</summary>
        public static void Place(Component c, Vector2 point)
        {
            if (c == null) return;
            var rect = (RectTransform)c.transform;
            rect.anchorMin = rect.anchorMax = point;
            rect.anchoredPosition = Vector2.zero;
        }

        /// <summary>월드 좌표가 화면의 어디인지. 보이지 않으면 false.</summary>
        public static bool Viewport(Camera cam, Vector3 world, out Vector2 point)
        {
            var v = cam.WorldToViewportPoint(world);
            point = v;
            return v.z > 0 && v.x >= 0 && v.x <= 1 && v.y >= 0 && v.y <= 1;
        }
    }

    /// <summary>템플릿을 필요한 만큼 복제해 재사용한다. 매 프레임 Next()... 후 End().</summary>
    public class UiPool
    {
        readonly RectTransform template, parent;
        readonly List<RectTransform> items = new List<RectTransform>();
        int used;

        public UiPool(RectTransform template, RectTransform parent)
        {
            this.template = template;
            this.parent = parent;
            HeistUI.Show(template, false);
        }

        public RectTransform Next()
        {
            if (template == null || parent == null) return null;
            if (used == items.Count) items.Add(Object.Instantiate(template, parent));
            var item = items[used++];
            item.gameObject.SetActive(true);
            return item;
        }

        public void End()
        {
            for (int i = used; i < items.Count; i++) items[i].gameObject.SetActive(false);
            used = 0;
        }

        public void Clear()
        {
            foreach (var item in items) if (item != null) Object.Destroy(item.gameObject);
            items.Clear();
            used = 0;
        }
    }
}
