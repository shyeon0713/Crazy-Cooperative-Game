using UnityEngine;

namespace Heist
{
    /// <summary>밸런스 수치와 아이템·손님 표. 기획이 바뀌면 여기부터 고친다.</summary>
    public static class Cfg
    {
        public const int DaysPerWeek = 7;
        public const int WeeklyGoal = 150000;   // 기획서에 없음: 임시값
        public const int BailPerPlayer = 10000; // 기획서에 없음: 임시값
        public const int CashValue = 500;
        public const int GoldValue = 5000;
        public const float BankTime = 120f;
        public const int CarryCapacity = 4;     // 돈 1칸, 금괴 2칸, 아이템 1칸
    }

    public enum ItemType { RepairKit, AmmoBox, SmokeBomb, MapPen }

    public class ItemDef
    {
        public string Name, Effect;
        public Color Color;
    }

    public class CustomerDef
    {
        public string Name;
        public ItemType Item;
        public Color Color;
    }

    // 기획서의 아이템·손님 표는 비어 있어서 아래는 임시 목록이다.
    public static class Tables
    {
        // ItemType 순서와 같아야 한다.
        public static readonly ItemDef[] Items =
        {
            new ItemDef { Name = "수리 키트", Effect = "수리: 선택한 부품 즉시 수리", Color = new Color(0.2f, 0.8f, 0.4f) },
            new ItemDef { Name = "탄약 상자", Effect = "공격: 탄창 즉시 장전 + 2배 피해 10초", Color = new Color(0.9f, 0.5f, 0.1f) },
            new ItemDef { Name = "연막탄", Effect = "공격: 가까운 경찰차 6초 정지", Color = new Color(0.75f, 0.75f, 0.8f) },
            new ItemDef { Name = "형광펜", Effect = "지도: 경찰을 피하는 길 20초 표시", Color = new Color(1f, 0.3f, 0.8f) },
        };

        public static readonly CustomerDef[] Customers =
        {
            new CustomerDef { Name = "정비공", Item = ItemType.RepairKit, Color = new Color(0.2f, 0.4f, 0.9f) },
            new CustomerDef { Name = "경비원", Item = ItemType.AmmoBox, Color = new Color(0.15f, 0.2f, 0.35f) },
            new CustomerDef { Name = "요리사", Item = ItemType.SmokeBomb, Color = new Color(0.95f, 0.95f, 0.95f) },
            new CustomerDef { Name = "대학생", Item = ItemType.MapPen, Color = new Color(0.95f, 0.8f, 0.2f) },
        };
    }
}
