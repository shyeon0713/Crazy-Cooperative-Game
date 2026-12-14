using System;
using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    public enum Phase { Lobby, Morning, Daily, Bank, Roles, Chase, Result, WeekEnd }
    public enum Role { Driver, Map, Attack, Repair }

    /// <summary>진행 중인 스테이지(은행/추격)의 공통 형태.</summary>
    public abstract class Stage
    {
        public Transform Root;
        public abstract void Tick(float dt);
        public abstract void DrawGUI();
        public virtual void Dispose() { }
    }

    /// <summary>일주일 진행 흐름과 메뉴. 씬 설정 없이 Play만 누르면 시작된다.</summary>
    public class Game : MonoBehaviour
    {
        public static Game I;

        public Phase Phase;
        public int PlayerCount = 4;
        public int Day = 1;
        public int Money;
        public int Heists;
        public float CarHealth = 100f;   // 추격전 피해가 다음 날까지 남는다
        public float WeaponCondition = 1f;
        public bool HasIntel;
        public int CarLoot;              // 차에 실었지만 아직 아지트에 못 가져온 돈
        public readonly List<ItemType> Items = new List<ItemType>();
        public readonly Role[] Roles = new Role[PlayerInputs.Max];
        public Stage Current;

        static readonly Role[] RoleOrder = { Role.Driver, Role.Map, Role.Attack, Role.Repair, Role.Attack, Role.Repair };
        static readonly string[] RoleNames = { "운전", "지도", "공격", "수리" };

        string title = "", body = "";
        readonly List<(string label, Action act)> options = new List<(string, Action)>();
        int cursor, roleShift;
        float stickCooldown, menuDelay;
        Camera menuCam;
        Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() => new GameObject("HeistGame").AddComponent<Game>();

        void Awake()
        {
            I = this;
            PlayerInputs.Solo = 0;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            if (FindFirstObjectByType<Light>() == null)
            {
                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            }
            menuCam = Build.Cam(transform, "MenuCamera", new Color(0.09f, 0.1f, 0.14f));
            menuCam.gameObject.AddComponent<AudioListener>();
            menuCam.cullingMask = 0;
            menuCam.depth = -10;
            ShowLobby();
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            PlayerInputs.Poll(PlayerCount);
            if (Current != null) Current.Tick(dt);
            else TickMenu(dt);
        }

        void TickMenu(float dt)
        {
            stickCooldown -= dt;
            menuDelay -= dt;
            if (options.Count == 0) return;
            float y = 0;
            bool confirm = false;
            for (int i = 0; i < PlayerCount; i++)
            {
                if (Mathf.Abs(PlayerInputs.Pads[i].Move.y) > 0.5f) y = PlayerInputs.Pads[i].Move.y;
                confirm |= PlayerInputs.Pads[i].ADown;
            }
            if (y == 0) stickCooldown = 0;
            else if (stickCooldown <= 0)
            {
                cursor = (cursor + (y > 0 ? options.Count - 1 : 1)) % options.Count;
                stickCooldown = 0.25f;
            }
            if (confirm && menuDelay <= 0) options[cursor].act();
        }

        void Menu(Phase phase, string newTitle, string newBody, params (string, Action)[] choices)
        {
            if (phase != Phase) cursor = 0;
            Phase = phase;
            title = newTitle;
            body = newBody;
            options.Clear();
            options.AddRange(choices);
            cursor = Mathf.Min(cursor, options.Count - 1);
            menuDelay = 0.4f; // 직전 화면의 버튼 연타가 바로 넘어가지 않게
        }

        void SetStage(Stage stage)
        {
            if (Current != null)
            {
                Current.Dispose();
                Destroy(Current.Root.gameObject);
            }
            Current = stage;
            menuCam.enabled = !(stage is BankStage); // 추격전은 4분할 텍스처를 GUI로 그리므로 바탕 카메라가 필요
        }

        // ---------- 흐름 ----------

        void ShowLobby()
        {
            Menu(Phase.Lobby, "도둑단 협동게임",
                $"일주일 안에 {Cfg.WeeklyGoal:N0}원을 마련하세요.\n\n인원: {PlayerCount}명\n" +
                "이동 / A / B / C\n" +
                "P1: WASD / E / Q / R      P2: 방향키 / Enter / 오른Shift / /키\n" +
                "P3: IJKL / O / U / P      P4: 숫자패드 8456 / 7 / 9 / 0\n" +
                "게임패드: 왼스틱 / A / X / Y      혼자 테스트: Tab으로 캐릭터 전환",
                ("일주일 시작", NewWeek),
                ("인원 변경 (4~6)", () => { PlayerCount = PlayerCount == 6 ? 4 : PlayerCount + 1; ShowLobby(); }));
        }

        public void NewWeek()
        {
            Day = 1;
            Money = 0;
            Heists = 0;
            CarHealth = 100;
            WeaponCondition = 1;
            HasIntel = false;
            Items.Clear();
            ShowMorning();
        }

        void ShowMorning()
        {
            Menu(Phase.Morning, $"{Day}일차 아침",
                $"보유 {Money:N0}원 / 목표 {Cfg.WeeklyGoal:N0}원    은행 턴 횟수 {Heists}\n" +
                $"차 상태 {CarHealth:0}%   무기 상태 {WeaponCondition * 100:0}%   정보 {(HasIntel ? "확보" : "없음")}\n" +
                $"보유 아이템: {ItemList()}",
                ("은행을 털러 간다", StartBank),
                ("오늘은 쉰다 (일상생활)", ShowDaily));
        }

        void ShowDaily()
        {
            Menu(Phase.Daily, "일상생활", "오늘 할 일을 하나 고르세요.",
                ("무기 수리 (걸림 없음)", () => { WeaponCondition = 1; EndDay("무기를 손질했습니다."); }),
                ("자동차 수리 (차 상태 100%)", () => { CarHealth = 100; EndDay("차를 고쳤습니다."); }),
                ("정보 수집 (다음 추격 경찰 감소 + 지도 길 표시)", () => { HasIntel = true; EndDay("경찰 순찰 정보를 얻었습니다."); }));
        }

        public void StartBank()
        {
            options.Clear();
            Phase = Phase.Bank;
            CarLoot = 0;
            Heists++;
            SetStage(new BankStage(PlayerCount));
        }

        /// <summary>은행 종료. escaped=차에 탄 인원.</summary>
        public void EndBank(int escaped)
        {
            SetStage(null);
            int caught = PlayerCount - escaped;
            int bail = PayBail(caught);
            if (escaped == 0)
            {
                CarLoot = 0;
                EndDay($"전원 체포! 보석금 {bail:N0}원을 냈습니다.");
                return;
            }
            string note = caught > 0 ? $"{caught}명이 체포되어 보석금 {bail:N0}원 차감." : "전원 탑승 성공!";
            ShowRoles(note);
        }

        void ShowRoles(string note)
        {
            for (int i = 0; i < PlayerCount; i++) Roles[i] = RoleOrder[(i + roleShift) % PlayerCount];
            string list = "";
            for (int i = 0; i < PlayerCount; i++) list += $"P{i + 1}: {RoleNames[(int)Roles[i]]}    ";
            Menu(Phase.Roles, "추격전 역할 배정",
                $"{note}\n차에 실은 돈 {CarLoot:N0}원 / 아이템: {ItemList()}\n\n{list}\n\n" +
                "운전: 좌우 조향, 위/아래 가속·후진\n" +
                "지도: 이동=커서, A=표시, B=확대, C=형광펜\n" +
                "공격: 이동=조준, A=발사, B=방어, C=아이템\n" +
                "수리: 좌우=부품 선택, 초록 구간에서 A, C=수리 키트",
                ("출발!", StartChase),
                ("역할 돌리기", () => { roleShift = (roleShift + 1) % PlayerCount; ShowRoles(note); }));
        }

        public void StartChase()
        {
            options.Clear();
            Phase = Phase.Chase;
            SetStage(new ChaseStage(PlayerCount));
        }

        public void EndChase(bool success)
        {
            SetStage(null);
            HasIntel = false;
            WeaponCondition = Mathf.Max(0.3f, WeaponCondition - 0.25f);
            if (success)
            {
                Money += CarLoot;
                EndDay($"아지트 도착! {CarLoot:N0}원을 챙겼습니다.");
            }
            else
            {
                CarHealth = 30; // 압류된 차를 겨우 되찾음
                int bail = PayBail(PlayerCount);
                EndDay($"검거당했습니다. 실은 돈을 모두 잃고 보석금 {bail:N0}원 차감.");
            }
            CarLoot = 0;
        }

        int PayBail(int people)
        {
            int bail = Mathf.Min(Money, people * Cfg.BailPerPlayer);
            Money -= bail;
            return bail;
        }

        void EndDay(string note)
        {
            Menu(Phase.Result, $"{Day}일차 결과", $"{note}\n\n보유 {Money:N0}원 / 목표 {Cfg.WeeklyGoal:N0}원",
                ("다음", () =>
                {
                    if (Day++ < Cfg.DaysPerWeek) ShowMorning();
                    else ShowWeekEnd();
                }));
        }

        void ShowWeekEnd()
        {
            bool win = Money >= Cfg.WeeklyGoal;
            Menu(Phase.WeekEnd, win ? "생계 유지 성공!" : "생계 유지 실패...",
                $"최종 {Money:N0}원 / 목표 {Cfg.WeeklyGoal:N0}원\n은행 턴 횟수 {Heists}",
                ("처음으로", ShowLobby));
        }

        string ItemList()
        {
            if (Items.Count == 0) return "없음";
            var parts = new List<string>();
            for (int t = 0; t < Tables.Items.Length; t++)
            {
                int n = Items.FindAll(x => (int)x == t).Count;
                if (n > 0) parts.Add($"{Tables.Items[t].Name} x{n}");
            }
            return string.Join(", ", parts);
        }

        // ---------- GUI (1600x900 기준) ----------

        public static float Scale => Screen.height / 900f;
        public static float Width => Screen.width / Scale;
        public const float Height = 900f;

        /// <summary>cam이 area(GUI 좌표)에 그려질 때 월드 좌표의 GUI 위치. 화면 밖이면 false.</summary>
        public static bool ToGUI(Camera cam, Vector3 world, Rect area, out Vector2 gui)
        {
            var v = cam.WorldToViewportPoint(world);
            gui = new Vector2(area.x + v.x * area.width, area.y + (1 - v.y) * area.height);
            return v.z > 0 && area.Contains(gui);
        }

        public static void Label(float x, float y, string text, Color color, int size = 20, float w = 400)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = TextAnchor.MiddleCenter, richText = true };
            var rect = new Rect(x - w / 2, y - 200, w, 400); // 여러 줄도 잘리지 않게 넉넉히
            style.normal.textColor = Color.black;
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, style);
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        public static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void OnGUI()
        {
            if (font == null)
                font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 20);
            GUI.skin.font = font;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));

            if (Current != null)
            {
                Current.DrawGUI();
                return;
            }

            float cx = Width / 2;
            Label(cx, 130, title, Color.white, 48, 1200);
            Label(cx, 340, body, new Color(0.85f, 0.88f, 0.95f), 22, 1300);
            var button = new GUIStyle(GUI.skin.button) { fontSize = 24 };
            for (int i = 0; i < options.Count; i++)
            {
                GUI.backgroundColor = i == cursor ? Color.yellow : Color.white;
                if (GUI.Button(new Rect(cx - 300, 560 + i * 72, 600, 60), options[i].label, button))
                {
                    cursor = i;
                    options[i].act();
                    break;
                }
            }
            GUI.backgroundColor = Color.white;
        }
    }
}
