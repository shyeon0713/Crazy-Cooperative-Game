using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// <summary>추격전의 역할별 조작과 화면. 각 플레이어는 자기 역할만 조작한다.</summary>
    public partial class ChaseStage
    {
        public class Gunner
        {
            public int Player, Ammo = 30;
            public Vector2 Aim = new Vector2(0.5f, 0.45f);
            public float Cooldown, Reload, Boost;
        }

        public class Mechanic
        {
            public int Player, Part;
            public float Gauge, Progress;
            public bool Moved;
        }

        public const int PartCount = 5; // 타이어 4 + 엔진
        static readonly string[] PartNames = { "앞왼 타이어", "앞오른 타이어", "뒤왼 타이어", "뒤오른 타이어", "엔진" };
        static readonly Vector3 Garage = new Vector3(0, -200, 0);
        const float ZoneLo = 0.38f, ZoneHi = 0.62f;

        public readonly bool[] Broken = new bool[PartCount];
        public readonly List<Gunner> Gunners = new List<Gunner>();
        public readonly List<Mechanic> Mechanics = new List<Mechanic>();
        public bool Shielding, MapZoomed;

        int driver, navigator;
        Vector2 mapCursor = new Vector2(0.5f, 0.5f);
        Vector3? ping;
        float routeTime, attackYaw = 180;
        readonly Renderer[] partViews = new Renderer[PartCount];

        int FlatTires => (Broken[0] ? 1 : 0) + (Broken[1] ? 1 : 0) + (Broken[2] ? 1 : 0) + (Broken[3] ? 1 : 0);
        bool EngineBroken => Broken[4];

        void SetupRoles(int players)
        {
            for (int i = 0; i < players; i++)
            {
                switch (Game.I.Roles[i])
                {
                    case Role.Driver: driver = i; break;
                    case Role.Map: navigator = i; break;
                    case Role.Attack: Gunners.Add(new Gunner { Player = i }); break;
                    case Role.Repair: Mechanics.Add(new Mechanic { Player = i, Part = Mechanics.Count * 4 }); break;
                }
            }
            BuildGarage();
        }

        void BuildGarage()
        {
            var g = Build.Node(Root, "Garage", Garage);
            var metal = new Color(0.55f, 0.55f, 0.58f);
            Build.Box(g, new Vector3(0, -0.6f, 0), new Vector3(14, 0.2f, 12), new Color(0.3f, 0.25f, 0.2f));
            Build.Box(g, new Vector3(0, 0, 0), new Vector3(3.6f, 0.3f, 6), metal);
            Vector3[] spots = { new Vector3(-2.6f, 0, 2), new Vector3(2.6f, 0, 2), new Vector3(-2.6f, 0, -2), new Vector3(2.6f, 0, -2) };
            for (int i = 0; i < 4; i++)
            {
                var tire = Build.Shape(PrimitiveType.Cylinder, g, spots[i], new Vector3(1.6f, 0.35f, 1.6f), Color.black);
                tire.transform.localRotation = Quaternion.Euler(0, 0, 90);
                partViews[i] = tire.GetComponent<Renderer>();
            }
            partViews[4] = Build.Box(g, new Vector3(0, 0.8f, 1.6f), new Vector3(2, 1.2f, 2), metal).GetComponent<Renderer>();
            repairCam.transform.position = Garage + new Vector3(0, 9, -7);
            repairCam.transform.LookAt(Garage);
            RefreshParts();
        }

        void RefreshParts()
        {
            for (int i = 0; i < PartCount; i++)
                partViews[i].sharedMaterial = Build.Mat(Broken[i] ? new Color(0.9f, 0.15f, 0.1f) : i < 4 ? new Color(0.08f, 0.08f, 0.08f) : new Color(0.55f, 0.55f, 0.58f));
        }

        public void BreakPart(int part)
        {
            if (Broken[part]) return;
            Broken[part] = true;
            RefreshParts();
            Toast($"{PartNames[part]} 고장!");
        }

        Vector2 DriverInput() => PlayerInputs.Pads[driver].Move;

        void TickRoles(float dt)
        {
            Shielding = false;
            foreach (var g in Gunners) TickGunner(g, PlayerInputs.Pads[g.Player], dt);
            foreach (var m in Mechanics) TickMechanic(m, PlayerInputs.Pads[m.Player], dt);
            TickNavigator(PlayerInputs.Pads[navigator], dt);
        }

        // ---------- 공격 ----------

        bool UseItem(ItemType item)
        {
            if (!Game.I.Items.Remove(item)) return false;
            Toast($"{Tables.Items[(int)item].Name} 사용!");
            return true;
        }

        void TickGunner(Gunner g, Pad pad, float dt)
        {
            g.Aim += pad.Move * (0.7f * dt);
            g.Aim = new Vector2(Mathf.Clamp01(g.Aim.x), Mathf.Clamp01(g.Aim.y));
            g.Cooldown -= dt;
            g.Boost -= dt;

            if (pad.CDown)
            {
                if (UseItem(ItemType.SmokeBomb))
                {
                    foreach (var p in Police)
                        if (Vector3.Distance(p.T.position, Car.position) < 35) p.Stun = 6;
                    var smoke = Build.Shape(PrimitiveType.Sphere, Root, Car.position - Car.forward * 6, Vector3.one * 7, Tables.Items[(int)ItemType.SmokeBomb].Color);
                    Object.Destroy(smoke, 2.5f);
                }
                else if (UseItem(ItemType.AmmoBox))
                {
                    g.Ammo = 30;
                    g.Reload = 0;
                    g.Boost = 10;
                }
            }

            if (pad.B) { Shielding = true; return; } // 방어 중에는 쏘지 않는다

            if (g.Ammo <= 0)
            {
                g.Reload += dt;
                if (g.Reload >= 2.5f) { g.Ammo = 30; g.Reload = 0; }
                return;
            }

            if (!pad.A || g.Cooldown > 0) return;
            g.Cooldown = 0.18f;
            g.Ammo--;
            if (Random.value > Game.I.WeaponCondition + 0.1f) { g.Cooldown = 0.8f; return; } // 낡은 무기는 걸린다

            var hit = AimedPolice(g.Aim);
            var ray = attackCam.ViewportPointToRay(g.Aim);
            var end = hit != null ? hit.T.position + Vector3.up : ray.GetPoint(30);
            Tracer(Car.position + Vector3.up * 2.2f, end, Color.yellow);
            if (hit == null) return;
            hit.Hp -= g.Boost > 0 ? 2 : 1;
            if (hit.Hp <= 0) RemovePolice(hit, "경찰차 격파!");
        }

        Mover AimedPolice(Vector2 aim)
        {
            Mover best = null;
            float bestDepth = 60;
            float tan = Mathf.Tan(attackCam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            foreach (var p in Police)
            {
                var v = attackCam.WorldToViewportPoint(p.T.position + Vector3.up);
                if (v.z <= 0 || v.z >= bestDepth) continue;
                var d = new Vector2((v.x - aim.x) * attackCam.aspect, v.y - aim.y);
                if (d.magnitude > Mathf.Max(0.05f, 1.8f / (v.z * tan))) continue;
                best = p;
                bestDepth = v.z;
            }
            return best;
        }

        void TickAttackCamera(float dt)
        {
            // 가장 가까운 경찰 쪽을 바라본다 (없으면 뒤)
            float yaw = Car.eulerAngles.y + 180;
            float best = 60;
            foreach (var p in Police)
            {
                var to = p.T.position - Car.position;
                if (to.magnitude >= best || to.sqrMagnitude < 0.1f) continue;
                best = to.magnitude;
                yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            }
            attackYaw = Mathf.MoveTowardsAngle(attackYaw, yaw, 90 * dt);
            var dir = Quaternion.Euler(0, attackYaw, 0) * Vector3.forward;
            attackCam.transform.position = Car.position + Vector3.up * 4f - dir * 2f;
            attackCam.transform.LookAt(Car.position + dir * 12 + Vector3.up);
        }

        // ---------- 수리 ----------

        void TickMechanic(Mechanic m, Pad pad, float dt)
        {
            if (Mathf.Abs(pad.Move.x) < 0.5f) m.Moved = false;
            else if (!m.Moved)
            {
                m.Moved = true;
                m.Part = (m.Part + (pad.Move.x > 0 ? 1 : PartCount - 1)) % PartCount;
                m.Progress = 0;
            }
            m.Gauge = Mathf.PingPong(elapsed * 0.9f + m.Player * 0.37f, 1);

            if (pad.CDown && UseItem(ItemType.RepairKit))
            {
                Fix(m.Part);
                return;
            }
            if (!pad.ADown) return;

            if (m.Gauge < ZoneLo || m.Gauge > ZoneHi)
            {
                m.Progress = Mathf.Max(0, m.Progress - 1);
                return;
            }
            if (++m.Progress >= 3)
            {
                Fix(m.Part);
                m.Progress = 0;
            }
        }

        void Fix(int part)
        {
            if (Broken[part])
            {
                Broken[part] = false;
                RefreshParts();
                Toast($"{PartNames[part]} 수리 완료!");
            }
            else Game.I.CarHealth = Mathf.Min(100, Game.I.CarHealth + 6); // 멀쩡한 부품은 차체 보강
        }

        // ---------- 지도 ----------

        void TickNavigator(Pad pad, float dt)
        {
            routeTime -= dt;
            mapCursor += pad.Move * (0.6f * dt);
            mapCursor = new Vector2(Mathf.Clamp01(mapCursor.x), Mathf.Clamp01(mapCursor.y));
            if (pad.BDown) MapZoomed = !MapZoomed;
            if (pad.ADown) ping = mapCam.ViewportToWorldPoint(new Vector3(mapCursor.x, mapCursor.y, 100));
            if (pad.CDown && UseItem(ItemType.MapPen)) routeTime = 20;
        }

        /// <summary>아지트까지의 교차로 경로. 경찰 근처 교차로는 피한다(길이 없으면 무시).</summary>
        List<Vector2Int> Route(bool avoidPolice)
        {
            var start = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(Car.position.x / Step), 0, N - 1),
                Mathf.Clamp(Mathf.RoundToInt(Car.position.z / Step), 0, N - 1));
            var goal = new Vector2Int(Mathf.RoundToInt(Hideout.x / Step), Mathf.RoundToInt(Hideout.z / Step));
            var from = new Dictionary<Vector2Int, Vector2Int> { { start, start } };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var n = queue.Dequeue();
                if (n == goal)
                {
                    var path = new List<Vector2Int> { n };
                    while (n != start) path.Add(n = from[n]);
                    return path;
                }
                foreach (var next in Neighbors(n))
                {
                    if (from.ContainsKey(next)) continue;
                    if (avoidPolice && next != goal && Police.Exists(p => Vector3.Distance(p.T.position, NodePos(next)) < 18)) continue;
                    from[next] = n;
                    queue.Enqueue(next);
                }
            }
            return avoidPolice ? Route(false) : new List<Vector2Int>();
        }

        // ---------- HUD ----------

        public override void DrawGUI()
        {
            float w = Game.Width, h = Game.Height, hw = w / 2, hh = h / 2;
            var game = Game.I;

            // 4분할 화면
            void Screen4(Camera cam, float x, float y) => GUI.DrawTexture(new Rect(x, y, hw, hh), cam.targetTexture, ScaleMode.StretchToFill, false);
            Screen4(driveCam, 0, 0);
            Screen4(attackCam, hw, 0);
            Screen4(mapCam, 0, hh);
            Screen4(repairCam, hw, hh);

            // 분할선
            Game.Fill(new Rect(hw - 2, 0, 4, h), Color.black);
            Game.Fill(new Rect(0, hh - 2, w, 4), Color.black);

            string Solo(int p) => $"P{p + 1}{(p == PlayerInputs.Solo ? " ▼" : "")}";
            string gunners = "", mechanics = "";
            foreach (var g in Gunners) gunners += Solo(g.Player) + " ";
            foreach (var m in Mechanics) mechanics += Solo(m.Player) + " ";

            // 운전 (좌상)
            Game.Label(110, 24, $"운전  {Solo(driver)}", Color.white, 22);
            Game.Label(110, hh - 40, $"{Mathf.Abs(Speed) * 4:0} km/h", Color.white, 30);
            Game.Label(hw - 120, 24, $"추격 경찰 {Police.Count}대", Police.Count > 0 ? Color.red : Color.green, 22);
            if (FlatTires > 0 || EngineBroken)
                Game.Label(hw / 2, hh - 40, EngineBroken ? "엔진 손상! 감속" : "타이어 펑크! 감속", Color.red, 22);

            // 공격 (우상)
            Game.Label(hw + 110, 24, $"공격  {gunners}", Color.white, 22);
            foreach (var g in Gunners)
            {
                var c = BankStage.PlayerColors[g.Player];
                float x = hw + g.Aim.x * hw, y = hh - g.Aim.y * hh;
                Game.Fill(new Rect(x - 18, y - 2, 36, 4), c);
                Game.Fill(new Rect(x - 2, y - 18, 4, 36), c);
                Game.Label(x, y + 30, g.Ammo > 0 ? g.Ammo.ToString() : "장전 중", c, 18, 120);
            }
            if (Shielding) Game.Label(hw * 1.5f, hh - 30, "방어 중 (피해 감소)", Color.cyan, 22);

            // 지도 (좌하)
            DrawMap();
            Game.Label(110, hh + 24, $"지도  {Solo(navigator)}", Color.white, 22);

            // 수리 (우하)
            Game.Label(hw + 110, hh + 24, $"수리  {mechanics}", Color.white, 22);
            Game.Label(w - 130, hh + 24, $"차 상태 {game.CarHealth:0}%", game.CarHealth < 35 ? Color.red : Color.green, 22);
            for (int i = 0; i < PartCount; i++)
                if (Game.ToGUI(repairCam, partViews[i].transform.position + Vector3.up, new Rect(hw, hh, hw, hh), out var p))
                    Game.Label(p.x, p.y, PartNames[i] + (Broken[i] ? "\n<b>고장</b>" : ""), Broken[i] ? Color.red : Color.white, 16, 160);
            for (int k = 0; k < Mechanics.Count; k++)
            {
                var m = Mechanics[k];
                var c = BankStage.PlayerColors[m.Player];
                var bar = new Rect(hw + 30 + k * (hw / 2), h - 50, hw / 2 - 60, 22);
                Game.Fill(bar, new Color(0, 0, 0, 0.7f));
                Game.Fill(new Rect(bar.x + bar.width * ZoneLo, bar.y, bar.width * (ZoneHi - ZoneLo), bar.height), new Color(0.2f, 0.8f, 0.3f));
                Game.Fill(new Rect(bar.x + bar.width * m.Gauge - 3, bar.y - 6, 6, bar.height + 12), c);
                Game.Label(bar.center.x, bar.y - 24, $"{Solo(m.Player)}: {PartNames[m.Part]} {m.Progress:0}/3", c, 18);
            }

            // 공통: 아이템과 알림
            var items = new int[Tables.Items.Length];
            foreach (var it in game.Items) items[(int)it]++;
            string inv = "";
            for (int i = 0; i < items.Length; i++)
                if (items[i] > 0) inv += $"{Tables.Items[i].Name} x{items[i]}   ";
            if (inv != "") Game.Label(hw / 2, h - 24, inv, Color.yellow, 18, 800);
            if (toastTime > 0) Game.Label(hw, hh - 14, toast, Color.cyan, 26, 900);
        }

        void DrawMap()
        {
            var area = new Rect(0, Game.Height / 2, Game.Width / 2, Game.Height / 2);
            void Mark(Vector3 world, string text, Color color, int size)
            {
                if (Game.ToGUI(mapCam, world, area, out var p)) Game.Label(p.x, p.y, text, color, size, 120);
            }

            if (routeTime > 0 || Game.I.HasIntel)
            {
                var path = Route(true);
                for (int i = 0; i + 1 < path.Count; i++)
                    for (int s = 0; s < 4; s++)
                        Mark(Vector3.Lerp(NodePos(path[i]), NodePos(path[i + 1]), s / 4f), "●", new Color(1f, 0.3f, 0.8f), 14);
            }

            Mark(Hideout, "★", Color.green, 34);
            foreach (var p in Police) Mark(p.T.position, "●", p.Stun > 0 ? Color.gray : Color.red, 26);
            if (ping.HasValue) Mark(ping.Value, "✕", Color.cyan, 30);

            if (Game.ToGUI(mapCam, Car.position, area, out var car))
            {
                var old = GUI.matrix;
                var pivot = car * Game.Scale;
                GUI.matrix = Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, Car.eulerAngles.y), Vector3.one)
                    * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one) * old;
                Game.Label(car.x, car.y, "▲", Color.yellow, 30, 80);
                GUI.matrix = old;
            }

            // 커서
            float x = mapCursor.x * Game.Width / 2, y = Game.Height - mapCursor.y * Game.Height / 2;
            Game.Fill(new Rect(x - 10, y - 1, 20, 2), Color.white);
            Game.Fill(new Rect(x - 1, y - 10, 2, 20), Color.white);
        }
    }
}
