using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Heist
{
    /// <summary>플레이어 한 명의 입력. A=상호작용/발사, B=기절/방어, C=아이템 사용.</summary>
    public struct Pad
    {
        public Vector2 Move;
        public bool A, B, C;             // 누르고 있음
        public bool ADown, BDown, CDown; // 이번 프레임에 눌림
    }

    /// <summary>
    /// 로컬 협동 입력. 게임패드 n번 = 플레이어 n번, 키보드는 4세트까지.
    /// 온라인 멀티를 붙일 때는 Pads를 네트워크에서 채우면 된다.
    /// </summary>
    public static class PlayerInputs
    {
        public const int Max = 6;
        public static readonly Pad[] Pads = new Pad[Max];

        /// <summary>키보드 1번 세트(WASD)가 조종하는 플레이어. 혼자 테스트할 때 Tab으로 바꾼다.</summary>
        public static int Solo;

        static readonly Key[][] Keys =
        {
            //        상          하          좌            우            A            B               C
            new[] { Key.W, Key.S, Key.A, Key.D, Key.E, Key.Q, Key.R },
            new[] { Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.Enter, Key.RightShift, Key.Slash },
            new[] { Key.I, Key.K, Key.J, Key.L, Key.O, Key.U, Key.P },
            new[] { Key.Numpad8, Key.Numpad5, Key.Numpad4, Key.Numpad6, Key.Numpad7, Key.Numpad9, Key.Numpad0 },
        };

        public static void Poll(int playerCount)
        {
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) Solo = (Solo + 1) % playerCount;
            if (Solo >= playerCount) Solo = 0;

            for (int i = 0; i < Max; i++)
            {
                var prev = Pads[i];
                var p = new Pad();

                if (i < Gamepad.all.Count)
                {
                    var g = Gamepad.all[i];
                    p.Move = g.leftStick.ReadValue() + g.dpad.ReadValue();
                    p.A = g.buttonSouth.isPressed;
                    p.B = g.buttonWest.isPressed;
                    p.C = g.buttonNorth.isPressed;
                }

                if (kb != null)
                {
                    if (i == Solo) Add(ref p, kb, Keys[0]);
                    if (i > 0 && i < Keys.Length) Add(ref p, kb, Keys[i]);
                }

                p.Move = Vector2.ClampMagnitude(p.Move, 1f);
                p.ADown = p.A && !prev.A;
                p.BDown = p.B && !prev.B;
                p.CDown = p.C && !prev.C;
                Pads[i] = p;
            }
        }

        static void Add(ref Pad p, Keyboard kb, Key[] k)
        {
            KeyControl Get(int n) => kb[k[n]];
            if (Get(0).isPressed) p.Move.y += 1;
            if (Get(1).isPressed) p.Move.y -= 1;
            if (Get(2).isPressed) p.Move.x -= 1;
            if (Get(3).isPressed) p.Move.x += 1;
            p.A |= Get(4).isPressed;
            p.B |= Get(5).isPressed;
            p.C |= Get(6).isPressed;
        }
    }
}
