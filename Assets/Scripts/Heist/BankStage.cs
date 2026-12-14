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

        const float VaultTime = 6f;

        public readonly List<Thief> Thieves = new List<Thief>();
        public readonly List<Loot> Floor = new List<Loot>();
        public readonly List<Customer> Customers = new List<Customer>();
        public float TimeLeft = Cfg.BankTime;
        public float VaultProgress;
        public bool VaultOpen => VaultProgress >= VaultTime;

        public readonly BankMap Map;
        readonly Camera cam;
        readonly BankHud hud;
        readonly UiPool tags;
        readonly Color timerColor;
        float leaveHold;
        string toast = "돈을 차로 옮기세요!";
        float toastTime = 4;

        public BankStage(int players)
        {
            Root = new GameObject("BankStage").transform;
            // 맵은 프리팹(BankMap). 판마다 새로 복제해서 금고 문 등이 원래대로 돌아온다.
            Map = Object.Instantiate(Game.I.BankTemplate, Root);
            Map.gameObject.SetActive(true);
            SpawnLoot();
            SpawnCustomers();
            for (int i = 0; i < players; i++) Thieves.Add(SpawnThief(i));

            cam = Build.Cam(Root, "TopViewCamera", new Color(0.55f, 0.55f, 0.55f));
            cam.fieldOfView = 40;
            cam.transform.rotation = Quaternion.Euler(68, 0, 0);
            cam.transform.position = Map.transform.position + new Vector3(0, 0, -4) - cam.transform.forward * 56;

            hud = Game.I.UI.bank;
            HeistUI.Show(hud, true);
            tags = new UiPool(hud.tagTemplate, hud.tagArea);
            if (hud.timer != null) timerColor = hud.timer.color;
        }

        // ---------- 스폰 ----------

        void SpawnLoot()
        {
            foreach (Transform spot in Map.cashSpawns) AddLoot(LootType.Cash, spot.position);
            foreach (Transform spot in Map.goldSpawns) AddLoot(LootType.Gold, spot.position);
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
            foreach (Transform spot in Map.customerSpawns) spots.Add(spot.position);

            int count = Mathf.Min(Random.Range(8, 11), spots.Count);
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
            var spawn = Map.playerSpawns.GetChild(i % Map.playerSpawns.childCount).position;
            var t = Build.Node(Root, "P" + (i + 1), spawn + Vector3.up * 0.1f);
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

        bool InCar(Thief t)
        {
            var d = t.Body.transform.position - Map.carZone.position;
            var size = Map.carZone.lossyScale;
            return Mathf.Abs(d.x) <= size.x / 2 && Mathf.Abs(d.z) <= size.z / 2 + 0.5f;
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

            if (!VaultOpen && Near(pos, Map.vaultDoor.position, 3f) && pad.A)
            {
                VaultProgress += dt; // 여럿이 붙으면 더 빨리 열린다
                if (VaultOpen)
                {
                    Object.Destroy(Map.vaultDoor.gameObject);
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

        public override void UpdateUI()
        {
            HeistUI.Set(hud.timer, $"{(int)TimeLeft / 60}:{(int)TimeLeft % 60:00}");
            if (hud.timer != null) hud.timer.color = TimeLeft < 20 ? Color.red : timerColor;
            HeistUI.Set(hud.money, $"차에 실은 돈\n{Game.I.CarLoot:N0}원");
            HeistUI.Set(hud.itemCount, $"아이템 {Game.I.Items.Count}개");
            HeistUI.Set(hud.toast, toastTime > 0 ? toast : "");

            Tag(Map.carZone.position + Vector3.up * 3, "도주 차량", Color.green);
            Tag(Map.infoLabel.position, "INFORMATION", Color.white);
            Tag(Map.vipLabel.position, "VIP룸", Color.white);
            Tag(Map.vaultLabel.position, VaultOpen ? "금고내부" : $"금고 {VaultProgress / VaultTime * 100:0}%", Color.yellow);

            foreach (var c in Customers)
                if (!c.Done)
                    Tag(c.T.position + Vector3.up * 2.6f, c.Threat > 0 ? $"{c.Def.Name} {c.Threat / 1.5f * 100:0}%" : c.Def.Name, Color.white);

            for (int i = 0; i < Thieves.Count; i++)
            {
                var t = Thieves[i];
                string bag = t.Bag.Count > 0 ? $" [{t.Weight}/{Cfg.CarryCapacity}]" : "";
                Tag(t.Body.transform.position + Vector3.up * 1.2f, $"P{i + 1}{bag}{(i == PlayerInputs.Solo ? " ▼" : "")}", Color.white);
            }
            tags.End();
        }

        public override void Dispose()
        {
            tags.Clear();
            HeistUI.Show(hud, false);
        }

        void Tag(Vector3 world, string text, Color color)
        {
            if (!HeistUI.Viewport(cam, world, out var point)) return;
            var tag = tags.Next();
            if (tag == null) return;
            HeistUI.Place(tag, point);
            HeistUI.SetChild(tag, text);
            HeistUI.Tint(tag, color);
        }
    }
}
