using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Only the dropped/stationary dynamic rigidbody uses these soft-contact proxies.
    // Original authored trigger and Tip remain intact for hunting/hit and grab rules.
    internal static class DungeonToolDropShape
    {
        public static Collider[] Create(Tool tool, BoxCollider fallback, bool authored)
        {
            var colliders = new List<Collider>(16);
            var solid = new GameObject("DroppedToolSolid");
            solid.transform.SetParent(tool.transform, false);
            void Box(string name, Vector3 center, Vector3 size, Quaternion rotation)
            {
                var node = new GameObject(name);
                node.transform.SetParent(solid.transform, false);
                node.transform.SetLocalPositionAndRotation(center, rotation);
                var col = node.AddComponent<BoxCollider>();
                col.size = size;
                colliders.Add(col);
            }
            void Rod(string name, Vector3 from, Vector3 to, float radius)
            {
                var node = new GameObject(name);
                node.transform.SetParent(solid.transform, false);
                node.transform.SetLocalPositionAndRotation((from + to) * .5f,
                    Quaternion.FromToRotation(Vector3.up, to - from));
                var col = node.AddComponent<CapsuleCollider>();
                col.direction = 1;
                col.radius = radius;
                col.height = (to - from).magnitude + 2f * radius;
                colliders.Add(col);
            }
            var identity = Quaternion.identity;
            if (!authored)
            {
                Box("Fallback", fallback != null ? fallback.center : Vector3.zero,
                    fallback != null ? fallback.size : Vector3.one * .12f, identity);
                return colliders.ToArray();
            }
            switch (tool.Type)
            {
                case ToolType.Spatula:
                    Rod("Wood handle", new Vector3(0,0,.018f), new Vector3(0,0,.235f), .015f);
                    Box("Steel blade", new Vector3(0,0,.298f), new Vector3(.10f,.008f,.104f), identity);
                    break;
                case ToolType.Net:
                    Rod("Wood handle", new Vector3(0,0,.016f), new Vector3(0,0,.326f), .016f);
                    // The hanging net is soft and the opening stays empty physically.
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * Mathf.PI / 6f, b = (i+1) * Mathf.PI / 6f;
                        Vector3 Point(float t) => new Vector3(.1485f*Mathf.Cos(t),0,.465f+.135f*Mathf.Sin(t));
                        Rod("Wood rim", Point(a), Point(b), .0065f);
                    }
                    break;
                case ToolType.Cleaver:
                    Box("Wood handle", new Vector3(0,.001f,.076f), new Vector3(.026f,.032f,.148f), identity);
                    Box("Steel blade", new Vector3(0,-.035f,.258f), new Vector3(.011f,.134f,.233f), identity);
                    break;
                case ToolType.Hammer:
                    Rod("Wood handle", new Vector3(0,0,.017f), new Vector3(0,0,.30f), .017f);
                    if (ToolRules.InDungeon)
                        Rod("Oak and metal head", new Vector3(-.044f,0,.32f), new Vector3(.044f,0,.32f), .059f);
                    else
                        Rod("Oak and metal head", new Vector3(-.037f,0,.32f), new Vector3(.037f,0,.32f), .050f);
                    break;
                case ToolType.Shield:
                    // Nested crown and annular shell strips approximate the curved small bowl;
                    // avoid the old full 47 cm square bounding-box corners.
                    Box("Metal crown", new Vector3(0,0,.080f), new Vector3(.20f,.20f,.040f), identity);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30f;
                        var q = Quaternion.Euler(0,0,a);
                        Box("Metal bowl", q * new Vector3(.174f,0,.034f), new Vector3(.116f,.116f,.066f),
                            q * Quaternion.Euler(0,28f,0));
                    }
                    for (int i = -1; i <= 1; i += 2)
                        Box("Metal side handle", new Vector3(i*.258f,0,.007f), new Vector3(.04f,.082f,.018f), identity);
                    break;
                default:
                    Box("Fallback", fallback != null ? fallback.center : Vector3.zero,
                        fallback != null ? fallback.size : Vector3.one * .12f, identity);
                    break;
            }
            return colliders.ToArray();
        }
    }
}
