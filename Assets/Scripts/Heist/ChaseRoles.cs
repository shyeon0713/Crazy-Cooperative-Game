using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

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

        UiPool crosshairs, routeDots, policeMarks;

        static RectTransform Layer(RawImage view, string name)
        {
            if (view == null) return null;
            var layer = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(view.transform, false);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = layer.offsetMax = Vector2.zero;
            return layer;
        }

        static void Adopt(Component child, Component parent)
        {
            if (child != null && parent != null) child.transform.SetParent(parent.transform, false);
        }

        readonly List<GameObject> layers = new List<GameObject>();

        void SetupHud()
        {
            // 지도는 겹치는 순서가 중요해서 층을 만든다: 길 < 경찰 < 아지트·표시·차·커서
            var route = Layer(hud.mapView, "RouteLayer");
            var police = Layer(hud.mapView, "PoliceLayer");
            var shots = Layer(hud.attackView, "AimLayer");
            foreach (var layer in new[] { route, police, shots })
                if (layer != null) layers.Add(layer.gameObject);
            crosshairs = new UiPool(hud.crosshairTemplate, shots);
            routeDots = new UiPool(hud.routeDotTemplate, route);
            policeMarks = new UiPool(hud.policeTemplate, police);

            foreach (var mark in new[] { hud.hideoutMarker, hud.pingMarker, hud.carMarker, hud.cursor })
            {
                Adopt(mark, hud.mapView);
                if (mark != null) mark.SetAsLastSibling();
            }
            foreach (var label in hud.partLabels) Adopt(label, hud.repairView);
        }

        void ClearHud()
        {
            crosshairs.Clear();
            routeDots.Clear();
            policeMarks.Clear();
            foreach (var layer in layers) Object.Destroy(layer);
            HeistUI.Show(hud, false);
        }

        static string Who(int player) => $"P{player + 1}{(player == PlayerInputs.Solo ? " ▼" : "")}";

        public override void UpdateUI()
        {
            var game = Game.I;

            // 운전
            HeistUI.Set(hud.driverTitle, $"운전  {Who(driver)}");
            HeistUI.Set(hud.speed, $"{Mathf.Abs(Speed) * 4:0} km/h");
            HeistUI.Set(hud.policeCount, $"추격 경찰 {Police.Count}대");
            if (hud.policeCount != null) hud.policeCount.color = Police.Count > 0 ? Color.red : Color.green;
            HeistUI.Set(hud.carWarning, EngineBroken ? "엔진 손상! 감속" : FlatTires > 0 ? "타이어 펑크! 감속" : "");

            // 공격
            string gunners = "";
            foreach (var g in Gunners)
            {
                gunners += Who(g.Player) + " ";
                var cross = crosshairs.Next();
                if (cross == null) continue;
                HeistUI.Place(cross, g.Aim);
                HeistUI.Tint(cross, BankStage.PlayerColors[g.Player]);
                HeistUI.SetChild(cross, g.Ammo > 0 ? g.Ammo.ToString() : "장전 중");
            }
            crosshairs.End();
            HeistUI.Set(hud.gunnerTitle, $"공격  {gunners}");
            HeistUI.Show(hud.shieldIcon, Shielding);

            UpdateMap();
            UpdateRepair();

            // 공통
            var counts = new int[Tables.Items.Length];
            foreach (var item in game.Items) counts[(int)item]++;
            string inventory = "";
            for (int i = 0; i < counts.Length; i++)
                if (counts[i] > 0) inventory += $"{Tables.Items[i].Name} x{counts[i]}   ";
            HeistUI.Set(hud.items, inventory);
            HeistUI.Set(hud.toast, toastTime > 0 ? toast : "");
        }

        void UpdateMap()
        {
            HeistUI.Set(hud.mapTitle, $"지도  {Who(navigator)}");

            if (routeTime > 0 || Game.I.HasIntel)
            {
                var path = Route(true);
                for (int i = 0; i + 1 < path.Count; i++)
                    for (int s = 0; s < 4; s++)
                        if (HeistUI.Viewport(mapCam, Vector3.Lerp(NodePos(path[i]), NodePos(path[i + 1]), s / 4f), out var dotAt))
                            HeistUI.Place(routeDots.Next(), dotAt);
            }
            routeDots.End();

            foreach (var p in Police)
            {
                if (!HeistUI.Viewport(mapCam, p.T.position, out var at)) continue;
                var mark = policeMarks.Next();
                if (mark == null) continue;
                HeistUI.Place(mark, at);
                var group = mark.GetComponent<CanvasGroup>();
                if (group != null) group.alpha = p.Stun > 0 ? 0.35f : 1; // 연막에 멈춘 차는 흐리게
            }
            policeMarks.End();

            Mark(hud.hideoutMarker, Hideout);
            HeistUI.Show(hud.pingMarker, ping.HasValue);
            if (ping.HasValue) Mark(hud.pingMarker, ping.Value);
            Mark(hud.carMarker, Car.position);
            if (hud.carMarker != null) hud.carMarker.localRotation = Quaternion.Euler(0, 0, -Car.eulerAngles.y);
            HeistUI.Place(hud.cursor, mapCursor);
        }

        void Mark(RectTransform mark, Vector3 world)
        {
            bool visible = HeistUI.Viewport(mapCam, world, out var at);
            HeistUI.Show(mark, visible);
            if (visible) HeistUI.Place(mark, at);
        }

        void UpdateRepair()
        {
            string mechanics = "";
            foreach (var m in Mechanics) mechanics += Who(m.Player) + " ";
            HeistUI.Set(hud.repairTitle, $"수리  {mechanics}");
            float health = Game.I.CarHealth;
            HeistUI.Set(hud.carHealth, $"차 상태 {health:0}%");
            if (hud.carHealth != null) hud.carHealth.color = health < 35 ? Color.red : Color.green;

            for (int i = 0; i < hud.partLabels.Length && i < PartCount; i++)
            {
                var label = hud.partLabels[i];
                if (label == null || !HeistUI.Viewport(repairCam, partViews[i].transform.position + Vector3.up, out var at)) continue;
                HeistUI.Place(label, at);
                HeistUI.Set(label, PartNames[i] + (Broken[i] ? "\n고장" : ""));
                label.color = Broken[i] ? Color.red : Color.white;
            }

            for (int k = 0; k < hud.gauges.Length; k++)
            {
                var gauge = hud.gauges[k];
                HeistUI.Show(gauge.root, k < Mechanics.Count);
                HeistUI.Show(gauge.label, k < Mechanics.Count);
                if (k >= Mechanics.Count) continue;
                var m = Mechanics[k];
                var color = BankStage.PlayerColors[m.Player];
                if (gauge.zone != null)
                {
                    gauge.zone.anchorMin = new Vector2(ZoneLo, 0);
                    gauge.zone.anchorMax = new Vector2(ZoneHi, 1);
                }
                if (gauge.needle != null)
                {
                    gauge.needle.anchorMin = new Vector2(m.Gauge, 0);
                    gauge.needle.anchorMax = new Vector2(m.Gauge, 1);
                    HeistUI.Tint(gauge.needle, color);
                }
                HeistUI.Set(gauge.label, $"{Who(m.Player)}: {PartNames[m.Part]} {m.Progress:0}/3");
                if (gauge.label != null) gauge.label.color = color;
            }
        }
    }
}
