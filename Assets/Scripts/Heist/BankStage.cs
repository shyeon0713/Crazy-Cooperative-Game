using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// <summary>스테이지1: 탑뷰 은행. 2분 안에 돈·금괴·아이템을 차로 옮긴다.</summary>
    public class BankStage : Stage
    {
        public enum LootType { Cash, Gold, Item }

        public class Loot
        {
            public LootType Type;
            public ItemType Item;
            public Transform T;
            public int Weight => Type == LootType.Gold ? 2 : 1;
        }

        public class Thief
        {
            public CharacterController Body;
            public readonly List<Loot> Bag = new List<Loot>();
            public float Cooldown;
            public float Fall;
            public int Weight { get { int w = 0; foreach (var l in Bag) w += l.Weight; return w; } }
        }

        public class Customer
        {
            public CustomerDef Def;
            public Transform T;
            public float Threat;
            public bool Done;
        }

        public static readonly Color[] PlayerColors =
        {
            new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 1f), new Color(0.2f, 0.85f, 0.3f),
            new Color(1f, 0.75f, 0.1f), new Color(0.75f, 0.3f, 0.9f), new Color(0.1f, 0.85f, 0.85f),
        };

        static readonly Vector3 CarPos = new Vector3(0, 0, -19);
        static readonly Vector3 VaultDoorPos = new Vector3(10, 3, 9.5f);
        const float CarZone = 5f;
        const float VaultTime = 6f;
        const float UpperY = 3f;

        public readonly List<Thief> Thieves = new List<Thief>();
        public readonly List<Loot> Floor = new List<Loot>();
        public readonly List<Customer> Customers = new List<Customer>();
        public float TimeLeft = Cfg.BankTime;
        public float VaultProgress;
        public bool VaultOpen => VaultProgress >= VaultTime;

        readonly Camera cam;
        Transform vaultDoor;
        float leaveHold;
        string toast = "돈을 차로 옮기세요!";
        float toastTime = 4;

        public BankStage(int players)
        {
            Root = new GameObject("BankStage").transform;
            BuildMap();
            SpawnLoot();
            SpawnCustomers();
            for (int i = 0; i < players; i++) Thieves.Add(SpawnThief(i));

            cam = Build.Cam(Root, "TopViewCamera", new Color(0.55f, 0.55f, 0.55f));
            cam.fieldOfView = 40;
            cam.transform.rotation = Quaternion.Euler(68, 0, 0);
            cam.transform.position = new Vector3(0, 0, -4) - cam.transform.forward * 56;
        }

        // ---------- 맵 ----------

        void BuildMap()
        {
            var floor = new Color(0.72f, 0.7f, 0.66f);
            var wood = new Color(0.62f, 0.4f, 0.22f);
            var wall = new Color(0.45f, 0.28f, 0.16f);
            var white = new Color(0.92f, 0.92f, 0.9f);

            Build.Box(Root, new Vector3(0, -0.5f, -4), new Vector3(52, 1, 40), new Color(0.3f, 0.32f, 0.35f), true); // 바깥 바닥
            Build.Box(Root, new Vector3(0, -0.49f, 0), new Vector3(40, 1, 28), floor, true);

            // 외벽 (아래쪽 가운데가 출입구)
            Wall(new Vector3(-20, 2, 0), new Vector3(0.6f, 4, 28), wall);
            Wall(new Vector3(20, 2, 0), new Vector3(0.6f, 4, 28), wall);
            Wall(new Vector3(0, 2.5f, 14), new Vector3(40, 5, 0.6f), wall);
            Wall(new Vector3(-11.75f, 0.6f, -14), new Vector3(16.5f, 1.2f, 0.6f), wall);
            Wall(new Vector3(11.75f, 0.6f, -14), new Vector3(16.5f, 1.2f, 0.6f), wall);
            // 바깥 인도 경계
            Wall(new Vector3(-26, 0.5f, -4), new Vector3(0.6f, 2, 40), wall);
            Wall(new Vector3(26, 0.5f, -4), new Vector3(0.6f, 2, 40), wall);
            Wall(new Vector3(0, 0.5f, -24), new Vector3(52, 2, 0.6f), wall);
            Wall(new Vector3(-23, 0.5f, 14), new Vector3(6, 2, 0.6f), wall);
            Wall(new Vector3(23, 0.5f, 14), new Vector3(6, 2, 0.6f), wall);

            // 2층 (뒤쪽 단)과 계단
            Build.Box(Root, new Vector3(0, UpperY / 2, 10), new Vector3(39.4f, UpperY, 8), new Color(0.82f, 0.74f, 0.62f), true);
            var slope = Quaternion.Euler(-Mathf.Atan2(UpperY, 6f) * Mathf.Rad2Deg, 0, 0);
            var ramp = Build.Box(Root, new Vector3(0, UpperY / 2, 3) - slope * Vector3.up * 0.25f,
                new Vector3(5, 0.5f, Mathf.Sqrt(36 + UpperY * UpperY)), wood, true);
            ramp.transform.localRotation = slope;
            Wall(new Vector3(-11.25f, UpperY + 0.5f, 6.15f), new Vector3(17.5f, 1, 0.3f), wall); // 난간
            Wall(new Vector3(11.25f, UpperY + 0.5f, 6.15f), new Vector3(17.5f, 1, 0.3f), wall);

            // VIP룸 (2층 왼쪽)
            var vip = new Color(0.15f, 0.13f, 0.13f);
            Wall(new Vector3(-10, UpperY + 1, 12.5f), new Vector3(0.3f, 2, 3), vip);
            Wall(new Vector3(-10, UpperY + 1, 7.25f), new Vector3(0.3f, 2, 2), vip);
            Build.Box(Root, new Vector3(-16, UpperY + 0.5f, 12.8f), new Vector3(4, 1, 1.4f), new Color(0.55f, 0.25f, 0.12f), true);
            // 사무 공간 (2층 가운데)
            foreach (float x in new[] { -5f, 0f, 5f }) Desk(new Vector3(x, UpperY, 12), wood);
            // 금고 (2층 오른쪽)
            var steel = new Color(0.6f, 0.62f, 0.65f);
            Wall(new Vector3(10, UpperY + 1.25f, 12.5f), new Vector3(0.6f, 2.5f, 3), white);
            Wall(new Vector3(10, UpperY + 1.25f, 7), new Vector3(0.6f, 2.5f, 2), white);
            vaultDoor = Build.Box(Root, VaultDoorPos + Vector3.up * 1.25f, new Vector3(0.5f, 2.5f, 3), steel, true).transform;
            for (int i = 0; i < 6; i++)
                Build.Box(Root, new Vector3(12 + i * 1.3f, UpperY + 0.9f, 13.3f), new Vector3(1.2f, 1.8f, 0.6f), steel, true);

            // 상담 창구 2열 (1층 왼쪽)
            foreach (float x in new[] { -15f, -8f })
                for (float z = -9; z <= 3; z += 3)
                {
                    Desk(new Vector3(x, 0, z), wood);
                    Build.Box(Root, new Vector3(x, 0.8f, z + 1.3f), new Vector3(2.6f, 1.6f, 0.2f), wood, true);
                }

            // INFORMATION 데스크
            for (int i = 0; i < 8; i++)
            {
                if (i == 2) continue; // 직원 출입구
                var r = Quaternion.Euler(0, i * 45, 0);
                var seg = Build.Box(Root, new Vector3(10, 0.6f, -2) + r * new Vector3(0, 0, 3.2f), new Vector3(2.8f, 1.2f, 0.7f), white, true);
                seg.transform.localRotation = r;
            }

            // 직원 책상 (1층 아래)
            foreach (float x in new[] { 7f, 10.2f, 13.4f }) Desk(new Vector3(x, 0, -10), wood);

            // 도주 차량
            Build.Box(Root, CarPos + Vector3.up * 0.02f, new Vector3(CarZone * 2, 0.04f, CarZone * 1.4f), new Color(0.25f, 0.55f, 0.3f));
            Build.Car(Root, CarPos, new Color(0.95f, 0.55f, 0.05f)).localRotation = Quaternion.Euler(0, 90, 0);
        }

        void Wall(Vector3 pos, Vector3 size, Color color) => Build.Box(Root, pos, size, color, true);

        void Desk(Vector3 pos, Color color) => Build.Box(Root, pos + Vector3.up * 0.5f, new Vector3(2.6f, 1, 1.2f), color, true);

        void SpawnLoot()
        {
            // 돈다발: 창구·책상 주변
            foreach (float x in new[] { -15f, -8f })
                for (float z = -9; z <= 3; z += 3)
                {
                    AddLoot(LootType.Cash, new Vector3(x - 0.7f, 0, z - 1.1f));
                    AddLoot(LootType.Cash, new Vector3(x + 0.7f, 0, z - 1.1f));
                }
            foreach (float x in new[] { 7f, 10.2f, 13.4f }) AddLoot(LootType.Cash, new Vector3(x, 0, -8.7f));
            foreach (float x in new[] { -5f, 0f, 5f }) AddLoot(LootType.Cash, new Vector3(x, UpperY, 10.6f));
            for (int i = 0; i < 4; i++) AddLoot(LootType.Cash, new Vector3(9 + i * 0.7f, 0, -2));
            // 금괴: 금고 안
            for (int i = 0; i < 12; i++) AddLoot(LootType.Gold, new Vector3(13 + i % 4 * 1.6f, UpperY, 7.8f + i / 4 * 1.8f));
        }

        Loot AddLoot(LootType type, Vector3 pos, ItemType item = 0)
        {
            var color = type == LootType.Cash ? new Color(0.25f, 0.7f, 0.3f)
                : type == LootType.Gold ? new Color(1f, 0.8f, 0.1f)
                : Tables.Items[(int)item].Color;
            var size = type == LootType.Item ? Vector3.one * 0.7f : new Vector3(0.8f, 0.3f, 0.45f);
            var t = Build.Box(Root, pos + Vector3.up * size.y / 2, size, color).transform;
            var loot = new Loot { Type = type, Item = item, T = t };
            Floor.Add(loot);
            return loot;
        }

        void SpawnCustomers()
        {
            var spots = new List<Vector3>();
            foreach (float x in new[] { -17.5f, -11.5f, -5f })
                for (float z = -9; z <= 3; z += 4) spots.Add(new Vector3(x, 0, z));
            spots.AddRange(new[]
            {
                new Vector3(4, 0, -6), new Vector3(16, 0, -2), new Vector3(15, 0, 3), new Vector3(5, 0, 2),
                new Vector3(-16, UpperY, 9), new Vector3(-12, UpperY, 11), new Vector3(2, UpperY, 9),
            });

            int count = Random.Range(8, 11);
            for (int i = 0; i < count; i++)
            {
                int s = Random.Range(0, spots.Count);
                var def = Tables.Customers[Random.Range(0, Tables.Customers.Length)];
                var t = Build.Node(Root, def.Name, spots[s]);
                Build.Shape(PrimitiveType.Capsule, t, Vector3.up * 0.8f, new Vector3(0.8f, 0.8f, 0.8f), def.Color);
                Build.Shape(PrimitiveType.Sphere, t, Vector3.up * 1.85f, Vector3.one * 0.6f, new Color(0.95f, 0.75f, 0.6f));
                spots.RemoveAt(s);
                Customers.Add(new Customer { Def = def, T = t });
            }
        }

        Thief SpawnThief(int i)
        {
            var t = Build.Node(Root, "P" + (i + 1), new Vector3(-3.75f + i * 1.5f, 0.1f, -16));
            Build.Shape(PrimitiveType.Capsule, t, Vector3.up * 0.9f, new Vector3(0.9f, 0.9f, 0.9f), PlayerColors[i]);
            Build.Box(t, new Vector3(0, 1.45f, 0.4f), new Vector3(0.6f, 0.2f, 0.2f), Color.black); // 복면
            var cc = t.gameObject.AddComponent<CharacterController>();
            cc.center = Vector3.up * 0.9f;
            cc.height = 1.8f;
            cc.radius = 0.45f;
            return new Thief { Body = cc };
        }

        // ---------- 진행 ----------

        public override void Tick(float dt)
        {
            TimeLeft -= dt;
            toastTime -= dt;
            for (int i = 0; i < Thieves.Count; i++) TickThief(Thieves[i], PlayerInputs.Pads[i], dt);

            int inCar = 0;
            bool wantsLeave = false;
            for (int i = 0; i < Thieves.Count; i++)
                if (InCar(Thieves[i]))
                {
                    inCar++;
                    wantsLeave |= PlayerInputs.Pads[i].B;
                }

            leaveHold = inCar == Thieves.Count && wantsLeave ? leaveHold + dt : 0;
            if (TimeLeft <= 0 || leaveHold > 1.2f) Game.I.EndBank(inCar);
        }

        static bool InCar(Thief t)
        {
            var d = t.Body.transform.position - CarPos;
            return Mathf.Abs(d.x) <= CarZone && Mathf.Abs(d.z) <= CarZone * 0.7f + 0.5f;
        }

        static bool Near(Vector3 a, Vector3 b, float range)
        {
            if (Mathf.Abs(a.y - b.y) > 1.8f) return false;
            a.y = b.y;
            return (a - b).sqrMagnitude <= range * range;
        }

        void TickThief(Thief thief, Pad pad, float dt)
        {
            var body = thief.Body;
            var move = new Vector3(pad.Move.x, 0, pad.Move.y);
            float speed = 8f - thief.Weight * 0.8f;
            thief.Fall = body.isGrounded ? -4f : thief.Fall - 25f * dt;
            body.Move((move * speed + Vector3.up * thief.Fall) * dt);
            if (move.sqrMagnitude > 0.01f) body.transform.rotation = Quaternion.LookRotation(move);
            thief.Cooldown -= dt;

            var pos = body.transform.position;

            if (InCar(thief) && thief.Bag.Count > 0) Deposit(thief);

            var customer = Customers.Find(c => !c.Done && Near(pos, c.T.position, 2.2f));
            if (customer != null)
            {
                if (pad.BDown && thief.Cooldown <= 0)
                {
                    thief.Cooldown = 4f;
                    Rob(customer, true);
                }
                else if (pad.A)
                {
                    customer.Threat += dt;
                    if (customer.Threat >= 1.5f) Rob(customer, false);
                }
                if (pad.A || pad.BDown) return;
            }

            if (!VaultOpen && Near(pos, VaultDoorPos, 3f) && pad.A)
            {
                VaultProgress += dt; // 여럿이 붙으면 더 빨리 열린다
                if (VaultOpen)
                {
                    Object.Destroy(vaultDoor.gameObject);
                    Toast("금고가 열렸다!");
                }
                return;
            }

            if (pad.ADown) TryPickUp(thief);
        }

        void Rob(Customer c, bool knockOut)
        {
            c.Done = true;
            if (knockOut) c.T.rotation = Quaternion.Euler(0, 0, 90);
            else c.T.localScale = new Vector3(1, 0.6f, 1);
            var drop = c.T.position;
            drop.y = drop.y > 1.5f ? UpperY : 0;
            var item = AddLoot(LootType.Item, drop + new Vector3(0, 0, -0.9f), c.Def.Item);
            Toast($"{c.Def.Name}에게서 {Tables.Items[(int)item.Item].Name} 획득! 차로 옮기세요.");
        }

        void TryPickUp(Thief thief)
        {
            var pos = thief.Body.transform.position;
            foreach (var loot in Floor)
            {
                if (!Near(pos, loot.T.position, 1.8f) || thief.Weight + loot.Weight > Cfg.CarryCapacity) continue;
                loot.T.SetParent(thief.Body.transform, true);
                loot.T.localPosition = new Vector3(0, 2.3f + thief.Bag.Count * 0.4f, 0);
                loot.T.localRotation = Quaternion.identity;
                thief.Bag.Add(loot);
                Floor.Remove(loot);
                return;
            }
        }

        void Deposit(Thief thief)
        {
            var game = Game.I;
            foreach (var loot in thief.Bag)
            {
                if (loot.Type == LootType.Cash) game.CarLoot += Cfg.CashValue;
                else if (loot.Type == LootType.Gold) game.CarLoot += Cfg.GoldValue;
                else game.Items.Add(loot.Item);
                Object.Destroy(loot.T.gameObject);
            }
            thief.Bag.Clear();
        }

        void Toast(string text)
        {
            toast = text;
            toastTime = 3;
        }

        // ---------- HUD ----------

        public override void DrawGUI()
        {
            float cx = Game.Width / 2;
            var urgent = TimeLeft < 20 ? Color.red : Color.white;
            Game.Label(cx, 40, $"{(int)TimeLeft / 60}:{(int)TimeLeft % 60:00}", urgent, 52);
            Game.Label(150, 40, $"차에 실은 돈\n{Game.I.CarLoot:N0}원", Color.yellow, 24);
            Game.Label(Game.Width - 170, 40, $"아이템 {Game.I.Items.Count}개", Color.white, 24);
            if (toastTime > 0) Game.Label(cx, 100, toast, Color.cyan, 24, 900);
            Game.Label(cx, Game.Height - 24, "A: 줍기 / 협박(길게) / 금고 열기(길게)    B: 기절시키기    전원 탑승 후 B 길게: 먼저 출발", Color.white, 18, 1200);

            Tag(CarPos + Vector3.up * 3, "도주 차량", Color.green);
            Tag(new Vector3(10, 2.5f, -2), "INFORMATION", Color.white);
            Tag(new Vector3(-15, UpperY + 2.5f, 10), "VIP룸", Color.white);
            Tag(new Vector3(15, UpperY + 3, 10), VaultOpen ? "금고내부" : $"금고 {VaultProgress / VaultTime * 100:0}%", Color.yellow);

            foreach (var c in Customers)
                if (!c.Done)
                    Tag(c.T.position + Vector3.up * 2.6f, c.Threat > 0 ? $"{c.Def.Name} {c.Threat / 1.5f * 100:0}%" : c.Def.Name, Color.white);

            for (int i = 0; i < Thieves.Count; i++)
            {
                var t = Thieves[i];
                string bag = t.Bag.Count > 0 ? $" [{t.Weight}/{Cfg.CarryCapacity}]" : "";
                Tag(t.Body.transform.position + Vector3.up * 1.2f, $"P{i + 1}{bag}{(i == PlayerInputs.Solo ? " ▼" : "")}", Color.white);
            }
        }

        void Tag(Vector3 world, string text, Color color)
        {
            if (Game.ToGUI(cam, world, new Rect(0, 0, Game.Width, Game.Height), out var p)) Game.Label(p.x, p.y, text, color, 16, 200);
        }
    }
}
