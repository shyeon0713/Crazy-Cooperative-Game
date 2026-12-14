using System.Collections.Generic;
using UnityEngine;

namespace Heist
{
    /// <summary>초안용 도형 생성 도우미. 아트가 나오면 프리팹으로 교체한다.</summary>
    public static class Build
    {
        static Material baseMat;
        static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

        public static Material Mat(Color c)
        {
            if (baseMat == null)
            {
                // 에셋으로 참조해야 빌드에도 URP 셰이더가 포함된다. (도형의 기본 머티리얼은 빌드에서 분홍색)
                baseMat = Resources.Load<Material>("HeistBase");
                mats.Clear();
            }
            if (!mats.TryGetValue(c, out var m) || m == null)
                mats[c] = m = new Material(baseMat) { color = c };
            return m;
        }

        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 pos, Vector3 size, Color color, bool solid = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            if (!solid) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }

        public static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Color color, bool solid = false)
            => Shape(PrimitiveType.Cube, parent, pos, size, color, solid);

        public static Transform Node(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        public static Transform Car(Transform parent, Vector3 pos, Color body)
        {
            var car = Node(parent, "Car", pos);
            Box(car, new Vector3(0, 0.8f, 0), new Vector3(2.2f, 0.8f, 4f), body);
            Box(car, new Vector3(0, 1.5f, -0.3f), new Vector3(2f, 0.7f, 2f), body * 0.7f);
            for (int x = -1; x <= 1; x += 2)
                for (int z = -1; z <= 1; z += 2)
                    Box(car, new Vector3(x * 1.15f, 0.45f, z * 1.3f), new Vector3(0.4f, 0.9f, 0.9f), Color.black);
            return car;
        }

        public static Camera Cam(Transform parent, string name, Color background)
        {
            var cam = Node(parent, name, Vector3.zero).gameObject.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = background;
            return cam;
        }
    }
}
