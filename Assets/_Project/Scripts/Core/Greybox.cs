using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MutuallyAssured
{
    /// <summary>
    /// Builds greybox geometry from Unity primitives and hands out cached colored materials.
    /// Uses the Resources/Greybox material made by the setup menu, so the right shader is
    /// always included in builds. Falls back to URP Lit or Standard if it is missing.
    /// </summary>
    public static class Greybox
    {
        private static Material _base;
        private static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();

        private static Material Base
        {
            get
            {
                if (_base != null) return _base;
                _base = Resources.Load<Material>("Greybox");
                if (_base == null)
                {
                    bool urp = GraphicsSettings.currentRenderPipeline != null;
                    Shader s = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
                    if (s == null) s = Shader.Find("Universal Render Pipeline/Lit");
                    if (s == null) s = Shader.Find("Standard");
                    _base = new Material(s);
                }
                return _base;
            }
        }

        public static Material Mat(Color c, float emission = 0f)
        {
            Color32 c32 = c;
            int key = (c32.r << 24) | (c32.g << 16) | (c32.b << 8) | Mathf.Clamp((int)(emission * 10f), 0, 255);
            if (Cache.TryGetValue(key, out Material m) && m != null) return m;
            m = new Material(Base) { color = c };
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            Cache[key] = m;
            return m;
        }

        public static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Color color, bool collider = true, float emission = 0f)
            => Prim(PrimitiveType.Cube, parent, name, localPos, size, color, collider, emission);

        public static GameObject Cyl(Transform parent, string name, Vector3 localPos, Vector3 size, Color color, bool collider = true, float emission = 0f)
            => Prim(PrimitiveType.Cylinder, parent, name, localPos, size, color, collider, emission);

        public static GameObject Ball(Transform parent, string name, Vector3 localPos, float diameter, Color color, bool collider = true, float emission = 0f)
            => Prim(PrimitiveType.Sphere, parent, name, localPos, Vector3.one * diameter, color, collider, emission);

        public static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 size, Color color, bool collider, float emission)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color, emission);
            if (!collider)
            {
                Object.Destroy(go.GetComponent<Collider>());
            }
            else if (type == PrimitiveType.Cylinder)
            {
                // Unity gives cylinders a capsule collider, which bulges on flat or wide shapes.
                Object.Destroy(go.GetComponent<Collider>());
                go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            }
            return go;
        }

        public static void Recolor(GameObject go, Color c, float emission = 0f)
        {
            Renderer r = go.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = Mat(c, emission);
        }

        public static Color Darken(Color c, float f) => new Color(c.r * f, c.g * f, c.b * f, c.a);
    }
}
