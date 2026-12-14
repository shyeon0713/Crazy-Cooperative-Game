using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Heist
{
    /// <summary>스테이지2: 4분할 추격전. 좌상 운전 / 우상 공격 / 좌하 지도 / 우하 수리.</summary>
    public partial class ChaseStage : Stage
    {
        // 격자 도시: 교차로 N x N, 간격 Step, 도로 폭 Road
        const int N = 7;
        const float Step = 30f;
        const float Road = 10f;
        const float Max = (N - 1) * Step;
        const int MaxPolice = 8;

        /// <summary>도로를 따라 교차로 사이를 움직이는 차량(일반 차, 경찰차).</summary>
        public class Mover
        {
            public Transform T;
            public Vector2Int Node, Target;
            public float Speed, Stun, Far, Fire;
            public int Hp;
        }

        public readonly Transform Car;
        public readonly List<Mover> Police = new List<Mover>();
        public readonly List<Mover> Traffic = new List<Mover>();
        readonly List<Mover> walkers = new List<Mover>();
        public float Speed;
        public Vector3 Hideout;
        float crashCooldown, grace = 3f, elapsed;
        string toast = "경찰을 따돌리고 아지트로!";
        float toastTime = 4;

        readonly Camera driveCam, attackCam, mapCam, repairCam;
        readonly ChaseHud hud;

        public ChaseStage(int players)
        {
            Root = new GameObject("ChaseStage").transform;
            BuildCity();

            Car = Build.Car(Root, Vector3.zero, new Color(0.95f, 0.55f, 0.05f));
            var end = new Vector2Int(Random.Range(4, N), Random.Range(4, N));
            Hideout = NodePos(end);
            Build.Box(Root, Hideout + Vector3.up * 0.1f, new Vector3(Road, 0.2f, Road), new Color(0.2f, 0.8f, 0.3f));
            Build.Box(Root, Hideout + new Vector3(Road / 2, 8, Road / 2), new Vector3(1, 16, 1), new Color(0.2f, 0.9f, 0.3f));

            for (int i = 0; i < 14; i++) Traffic.Add(NewMover(RandomNodeAwayFromCar(1), Color.HSVToRGB(Random.value, 0.4f, 0.8f), 7f));
            for (int i = 0; i < 24; i++) walkers.Add(NewWalker());
            int police = Game.I.HasIntel ? 2 : 3;
            for (int i = 0; i < police; i++) AddPolice();

            hud = Game.I.UI.chase;
            HeistUI.Show(hud, true);
            Canvas.ForceUpdateCanvases(); // 화면 칸의 실제 크기를 알기 위해
            driveCam = View("DriveCamera", hud.driveView);
            attackCam = View("AttackCamera", hud.attackView);
            mapCam = View("MapCamera", hud.mapView);
            repairCam = View("RepairCamera", hud.repairView);
            attackCam.fieldOfView = 70;
            mapCam.orthographic = true;
            mapCam.backgroundColor = new Color(0.05f, 0.08f, 0.12f);
            mapCam.transform.rotation = Quaternion.Euler(90, 0, 0);
            repairCam.backgroundColor = new Color(0.18f, 0.14f, 0.12f);

            SetupRoles(players);
            SetupHud();
            UpdateCameras(1f);
        }

        // 카메라 viewport 분할은 URP 빌드에서 HUD를 덮어써서, 텍스처에 그린 뒤 RawImage에 보여준다.
        static Camera View(Transform root, string name, RawImage target)
        {
            var cam = Build.Cam(root, name, new Color(0.5f, 0.7f, 0.9f));
            var size = target != null ? target.rectTransform.rect.size * target.canvas.scaleFactor : new Vector2(800, 450);
            cam.targetTexture = new RenderTexture(Mathf.Max(64, (int)size.x), Mathf.Max(64, (int)size.y), 24);
            if (target != null) target.texture = cam.targetTexture;
            return cam;
        }

        Camera View(string name, RawImage target) => View(Root, name, target);

        public override void Dispose()
        {
            foreach (var cam in new[] { driveCam, attackCam, mapCam, repairCam })
            {
                var texture = cam.targetTexture;
                cam.targetTexture = null;
                Object.Destroy(texture);
            }
            ClearHud();
        }

        void BuildCity()
        {
            Build.Box(Root, new Vector3(Max / 2, -0.5f, Max / 2), new Vector3(Max + 60, 1, Max + 60), new Color(0.22f, 0.23f, 0.25f));
            for (int i = 0; i < N; i++)
            {
                Build.Box(Root, new Vector3(i * Step, 0.02f, Max / 2), new Vector3(0.3f, 0.02f, Max), new Color(0.9f, 0.8f, 0.2f));
                Build.Box(Root, new Vector3(Max / 2, 0.02f, i * Step), new Vector3(Max, 0.02f, 0.3f), new Color(0.9f, 0.8f, 0.2f));
            }
            // 건물 (블록) - 바깥 한 줄 포함
            for (int i = -1; i < N; i++)
                for (int j = -1; j < N; j++)
                {
                    float h = Random.Range(3f, 9f);
                    var color = Color.HSVToRGB(Random.Range(0.02f, 0.12f), Random.Range(0.2f, 0.5f), Random.Range(0.5f, 0.85f));
                    Build.Box(Root, new Vector3((i + 0.5f) * Step, h / 2, (j + 0.5f) * Step), new Vector3(Step - Road, h, Step - Road), color);
                }
        }

        static Vector3 NodePos(Vector2Int n) => new Vector3(n.x * Step, 0, n.y * Step);

        /// <summary>반지름 r인 차가 건물이나 도시 밖에 걸리는지.</summary>
        static bool Blocked(Vector3 p, float r)
        {
            if (p.x < -Road / 2 + r || p.x > Max + Road / 2 - r || p.z < -Road / 2 + r || p.z > Max + Road / 2 - r) return true;
            float lx = Mathf.Repeat(p.x, Step), lz = Mathf.Repeat(p.z, Step);
            float lo = Road / 2 - r, hi = Step - Road / 2 + r;
            return lx > lo && lx < hi && lz > lo && lz < hi;
        }

        Vector2Int RandomNodeAwayFromCar(float minSteps)
        {
            Vector2Int n;
            do n = new Vector2Int(Random.Range(0, N), Random.Range(0, N));
            while (Vector3.Distance(NodePos(n), Car.position) < minSteps * Step);
            return n;
        }

        static IEnumerable<Vector2Int> Neighbors(Vector2Int n)
        {
            if (n.x > 0) yield return n + Vector2Int.left;
            if (n.x < N - 1) yield return n + Vector2Int.right;
            if (n.y > 0) yield return n + Vector2Int.down;
            if (n.y < N - 1) yield return n + Vector2Int.up;
        }

        Mover NewMover(Vector2Int node, Color color, float speed)
        {
            var t = Build.Car(Root, NodePos(node), color);
            var m = new Mover { T = t, Node = node, Speed = speed };
            var list = new List<Vector2Int>(Neighbors(node));
            m.Target = list[Random.Range(0, list.Count)];
            return m;
        }

        public void AddPolice()
        {
            if (Police.Count >= MaxPolice) return;
            // 차에서 조금 떨어진 교차로에 투입
            var options = new List<Vector2Int>();
            for (int i = 0; i < N; i++)
                for (int j = 0; j < N; j++)
                {
                    float d = Vector3.Distance(NodePos(new Vector2Int(i, j)), Car.position);
                    if (d > 35 && d < 70) options.Add(new Vector2Int(i, j));
                }
            var node = options.Count > 0 ? options[Random.Range(0, options.Count)] : RandomNodeAwayFromCar(1);
            var m = NewMover(node, new Color(0.1f, 0.2f, 0.7f), 18f);
            Build.Box(m.T, new Vector3(-0.4f, 2.1f, -0.3f), new Vector3(0.6f, 0.3f, 0.5f), Color.red);
            Build.Box(m.T, new Vector3(0.4f, 2.1f, -0.3f), new Vector3(0.6f, 0.3f, 0.5f), Color.blue);
            m.Hp = 6;
            m.Fire = 2f;
            Police.Add(m);
        }

        Mover NewWalker()
        {
            // 도로를 가로질러 왕복하는 보행자
            var node = RandomNodeAwayFromCar(1);
            bool alongX = Random.value < 0.5f;
            var basePos = NodePos(node) + (alongX ? new Vector3(0, 0, Step / 2) : new Vector3(Step / 2, 0, 0));
            if (Blocked(basePos, 0.5f)) basePos = NodePos(node) + (alongX ? new Vector3(0, 0, -Step / 2) : new Vector3(-Step / 2, 0, 0));
            var t = Build.Node(Root, "Walker", basePos);
            Build.Shape(PrimitiveType.Capsule, t, Vector3.up, Vector3.one, new Color(0.95f, 0.85f, 0.7f));
            // Node/Target 대신 Far=위상, Stun=방향축
            return new Mover { T = t, Far = Random.value * 10, Stun = alongX ? 1 : 0, Speed = Random.Range(0.4f, 0.8f), Node = node };
        }

        // ---------- 진행 ----------

        public override void Tick(float dt)
        {
            elapsed += dt;
            grace -= dt;
            toastTime -= dt;
            crashCooldown -= dt;

            TickRoles(dt);
            TickCar(dt);
            foreach (var m in Traffic) Follow(m, dt, false);
            foreach (var w in walkers) TickWalker(w);
            TickPolice(dt);
            TickCollisions();
            UpdateCameras(dt);

            if (Game.I.CarHealth <= 0) Game.I.EndChase(false);
            else if (Vector3.Distance(Car.position, Hideout) < Road * 0.7f)
            {
                if (Police.Count == 0) Game.I.EndChase(true);
                else if (toastTime <= 0) Toast("경찰이 붙어 있으면 아지트에 들어갈 수 없다!");
            }
        }

        void TickCar(float dt)
        {
            var input = DriverInput();
            float top = 22f * (1f - 0.2f * Mathf.Min(FlatTires, 3)) * (EngineBroken ? 0.6f : 1f);
            float target = input.y > 0 ? input.y * top : input.y * 9f;
            float accel = input.y == 0 ? 8f : Mathf.Abs(target) < Mathf.Abs(Speed) ? 30f : 14f;
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);

            float steer = input.x;
            if (FlatTires > 0 && Mathf.Abs(Speed) > 2) steer += Mathf.Sin(elapsed * 3f) * 0.12f * FlatTires; // 쏠림
            Car.Rotate(0, steer * 100f * dt * Mathf.Clamp(Speed / 8f, -1f, 1f), 0);

            var delta = Car.forward * (Speed * dt);
            var next = Car.position + delta;
            if (!Blocked(next, 1.4f)) Car.position = next;
            else
            {
                // 벽을 타고 미끄러진다
                var slideX = Car.position + new Vector3(delta.x, 0, 0);
                var slideZ = Car.position + new Vector3(0, 0, delta.z);
                if (!Blocked(slideX, 1.4f)) Car.position = slideX;
                else if (!Blocked(slideZ, 1.4f)) Car.position = slideZ;
                if (Mathf.Abs(Speed) > 12 && crashCooldown <= 0)
                {
                    Damage(4, 0.15f);
                    crashCooldown = 0.8f;
                }
                Speed *= Mathf.Pow(0.2f, dt);
            }
        }

        /// <summary>교차로를 따라 이동. chase=true면 차에 가까워지는 길을 고른다.</summary>
        void Follow(Mover m, float dt, bool chase)
        {
            var goal = NodePos(m.Target);
            // 일반 차량은 우측통행
            if (!chase) goal += Vector3.Cross(Vector3.up, (NodePos(m.Target) - NodePos(m.Node)).normalized) * 2.5f;
            var to = goal - m.T.position;
            float step = m.Speed * dt;
            if (to.magnitude <= step)
            {
                var prev = m.Node;
                m.Node = m.Target;
                var list = new List<Vector2Int>(Neighbors(m.Node));
                if (list.Count > 1 && !chase) list.Remove(prev);
                m.Target = list[Random.Range(0, list.Count)];
                if (chase)
                {
                    float best = float.MaxValue;
                    foreach (var n in list)
                    {
                        float d = (NodePos(n) - Car.position).sqrMagnitude + Random.value * 100;
                        if (d < best) { best = d; m.Target = n; }
                    }
                }
                return;
            }
            m.T.position += to.normalized * step;
            m.T.rotation = Quaternion.LookRotation(to);
        }

        void TickPolice(float dt)
        {
            if (grace > 0) return;
            for (int i = Police.Count - 1; i >= 0; i--)
            {
                var p = Police[i];
                if (p.Stun > 0) { p.Stun -= dt; continue; }

                var to = Car.position - p.T.position;
                float dist = to.magnitude;

                bool direct = dist < 20 && ClearLine(p.T.position, Car.position);
                if (direct)
                {
                    if (dist > 5f) p.T.position += to / dist * p.Speed * dt;
                    p.T.rotation = Quaternion.LookRotation(to);
                    Snap(p);
                }
                else if (!ClearLine(p.T.position, NodePos(p.Target)))
                {
                    Snap(p);
                    p.T.position = Vector3.MoveTowards(p.T.position, NodePos(p.Node), p.Speed * dt);
                }
                else Follow(p, dt, true);

                p.Fire -= dt;
                if (dist < 18 && p.Fire <= 0)
                {
                    p.Fire = 2.2f;
                    Tracer(p.T.position + Vector3.up * 1.5f, Car.position + Vector3.up, Color.red);
                    Damage(Shielding ? 1 : 5, Shielding ? 0.08f : 0.3f);
                }

                // 오래 멀어지면 추적을 포기한다
                p.Far = dist > 70 ? p.Far + dt : 0;
                if (p.Far > 4f) RemovePolice(p, "경찰 한 대를 따돌렸다!");
            }
        }

        /// <summary>직선 이동 뒤, 지금 위치한 도로의 양 끝 교차로를 경로로 잡는다.</summary>
        static void Snap(Mover m)
        {
            var p = m.T.position;
            int nx = Mathf.Clamp(Mathf.RoundToInt(p.x / Step), 0, N - 1);
            int nz = Mathf.Clamp(Mathf.RoundToInt(p.z / Step), 0, N - 1);
            m.Node = new Vector2Int(nx, nz);
            bool onVertical = Mathf.Abs(p.x - nx * Step) < Mathf.Abs(p.z - nz * Step);
            if (onVertical) nz = Mathf.Clamp(p.z > nz * Step ? nz + 1 : nz - 1, 0, N - 1);
            else nx = Mathf.Clamp(p.x > nx * Step ? nx + 1 : nx - 1, 0, N - 1);
            m.Target = new Vector2Int(nx, nz);
        }

        static bool ClearLine(Vector3 a, Vector3 b)
        {
            int steps = Mathf.CeilToInt(Vector3.Distance(a, b) / 2f);
            for (int i = 1; i < steps; i++)
                if (Blocked(Vector3.Lerp(a, b, (float)i / steps), 0.3f)) return false;
            return true;
        }

        void TickWalker(Mover w)
        {
            var home = NodePos(w.Node);
            float offset = Mathf.Sin(elapsed * w.Speed + w.Far) * 6f;
            var p = w.T.position;
            if (w.Stun > 0.5f) p.x = home.x + offset;
            else p.z = home.z + offset;
            w.T.position = p;
        }

        void TickCollisions()
        {
            var pos = Car.position;
            for (int i = 0; i < Traffic.Count; i++)
            {
                var t = Traffic[i];
                if ((t.T.position - pos).sqrMagnitude > 9) continue;
                Damage(8, 0.3f);
                Speed *= 0.3f;
                AddPolice();
                Toast("일반 차량 충돌! 경찰 추가 출동");
                Object.Destroy(t.T.gameObject);
                Traffic[i] = NewMover(RandomNodeAwayFromCar(2), Color.HSVToRGB(Random.value, 0.4f, 0.8f), 7f);
            }
            for (int i = 0; i < walkers.Count; i++)
            {
                var w = walkers[i];
                if (Mathf.Abs(Speed) < 3 || (w.T.position - pos).sqrMagnitude > 4) continue;
                AddPolice();
                Toast("인명피해 발생! 경찰 추가 출동");
                Object.Destroy(w.T.gameObject);
                walkers[i] = NewWalker();
            }
        }

        void Damage(float amount, float faultChance)
        {
            Game.I.CarHealth = Mathf.Max(0, Game.I.CarHealth - amount);
            if (Random.value < faultChance) BreakPart(Random.Range(0, PartCount));
        }

        void RemovePolice(Mover p, string message)
        {
            Object.Destroy(p.T.gameObject);
            Police.Remove(p);
            Toast(Police.Count == 0 ? "추격이 끊겼다! 아지트로 가자." : message);
        }

        void Toast(string text)
        {
            toast = text;
            toastTime = 3;
        }

        void Tracer(Vector3 from, Vector3 to, Color color)
        {
            var d = to - from;
            if (d.sqrMagnitude < 0.01f) return;
            var line = Build.Box(Root, from + d / 2, new Vector3(0.12f, 0.12f, d.magnitude), color);
            line.transform.rotation = Quaternion.LookRotation(d);
            Object.Destroy(line, 0.07f);
        }

        void UpdateCameras(float dt)
        {
            var pos = Car.position;
            driveCam.transform.position = pos - Car.forward * 9 + Vector3.up * 5.5f;
            driveCam.transform.LookAt(pos + Car.forward * 6 + Vector3.up);

            TickAttackCamera(dt);

            if (MapZoomed)
            {
                mapCam.orthographicSize = 45;
                mapCam.transform.position = pos + Vector3.up * 100;
            }
            else
            {
                mapCam.orthographicSize = Max / 2 + 12;
                mapCam.transform.position = new Vector3(Max / 2, 100, Max / 2);
            }
        }
    }
}
