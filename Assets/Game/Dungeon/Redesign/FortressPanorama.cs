using System;
using UnityEngine;

namespace Podz
{
    // All coordinates in the prefab use a 36 m reference footprint at the origin.
    // The sides move rigidly with the generated layout; selection never scales a doorway.
    public sealed class FortressPanorama : MonoBehaviour
    {
        public const string Path = "Locations/FortressPanorama/FortressPanorama";
        public const int VariantCount = 9;
        internal enum Region { Centre, Keep, East, West, South, Galleries }
        [SerializeField] Material preview;
        [SerializeField, HideInInspector] Transform[] anchors = new Transform[6];
        [SerializeField, HideInInspector] Transform[] east = new Transform[VariantCount];
        [SerializeField, HideInInspector] Transform[] west = new Transform[VariantCount];
        [SerializeField, HideInInspector] Transform shaft;
        public Material Preview => preview;
        public Transform Shaft => shaft;
        public static float Reach(int variant) => 19f + 7f * (variant / 3) + .75f * (variant % 3);

        internal static int Variant(float span)
        {
            for (int i = 0; i < VariantCount; i++)
                if (Mathf.Abs(Reach(i) - span) < .001f) return i;
            return -1;
        }

        internal static Vector3[] LayoutOffsets(Vector3 min, Vector3 max, Vector3 centre, Vector3 eye) => new[]
        {
            centre,
            new Vector3(Mathf.Lerp(centre.x, eye.x, .48f), 0, max.z - 18f),
            new Vector3(max.x - 18f, 0, centre.z),
            new Vector3(min.x + 18f, 0, centre.z),
            new Vector3(eye.x, 0, min.z + 18f),
            new Vector3(centre.x, 0, max.z - 18f)
        };

        internal Vector3 Offset(Transform t, Vector3[] offsets)
        {
            while (t.parent != null && t.parent != transform) t = t.parent;
            for (int i = 0; i < anchors.Length; i++) if (t == anchors[i]) return offsets[i];
            return offsets[0];
        }

        internal bool Includes(Transform t, int variant)
        {
            for (var p = t; p != null && p != transform; p = p.parent)
            {
                if (p == shaft) return false; // separate transparent material and UVs
                int i = Array.IndexOf(east, p);
                if (i < 0) i = Array.IndexOf(west, p);
                if (i >= 0 ? i != variant : !p.gameObject.activeSelf) return false;
            }
            return true;
        }

#if UNITY_EDITOR
        public void GenerateSource(Material material)
        {
            preview = material;
            RHEnvironment.Backdrop.CreatePanorama(this, anchors, east, west);
            shaft = transform.Find("Atlas - anchored light shafts");
            if (shaft == null) throw new InvalidOperationException("Модель лучей крепости не создана.");
            ApplyPreview(3);
        }

        public void ApplyPreview(int variant)
        {
            for (int i = 0; i < VariantCount; i++)
            {
                Show(east[i], i == variant);
                Show(west[i], i == variant);
            }
            void Show(Transform t, bool on)
            {
                if (t == null || t.gameObject.activeSelf == on) return;
                if (UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage() != null)
                    UnityEditor.Undo.RecordObject(t.gameObject, "Предпросмотр панорамы");
                t.gameObject.SetActive(on);
            }
        }

        public void PlaceOverview(Bounds footprint, Vector3 arrival, Vector3 hall)
        {
            int variant = Variant(footprint.size.z * .5f + 8f);
            if (variant < 0) throw new ArgumentOutOfRangeException(nameof(footprint));
            ApplyPreview(variant);
            var offsets = LayoutOffsets(footprint.min, footprint.max, footprint.center, arrival);
            for (int i = 0; i < anchors.Length; i++)
            {
                var anchor = anchors[i];
                if (anchor == null) continue;
                anchor.localPosition += offsets[i];
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(anchor);
            }
            if (shaft != null)
            {
                shaft.localPosition += hall;
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(shaft);
            }
            RecordVariant(east);
            RecordVariant(west);
            static void RecordVariant(Transform[] variants)
            {
                foreach (var variantRoot in variants)
                    if (variantRoot != null) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(variantRoot.gameObject);
            }
        }

        public int CheckTemplate() => RHEnvironment.Backdrop.CheckPanorama(this);
#endif
    }

    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            FortressPanorama _panorama;

            internal void FortressExterior()
            {
                float reach = (Max.z - Min.z) * .5f + 8f;
                int index = FortressPanorama.Variant(reach);
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("Podz.SkipAuthoredFortressPanorama", false)) index = -1;
#endif
                var asset = index < 0 ? null : Resources.Load<GameObject>(FortressPanorama.Path);
                if (asset != null && asset.TryGetComponent<FortressPanorama>(out var source) && source.Preview != null)
                {
                    _panorama = source; // retains independently authored shaft source and layout variant
                    var offsets = FortressPanorama.LayoutOffsets(Min, Max, C, Eye);
                    if(TryMountPreparedFortressPanorama(index,offsets))return;
#if UNITY_EDITOR
                    // Explicit isolated A/B comparison; never a normal Play fallback.
                    if(UnityEditor.SessionState.GetBool("Podz.UseLegacyFortressPanoramaAppend",false))
                    {
                        int count=AppendPrefabMeshes(source.transform,source.Preview,Vector3.zero,
                            t=>source.Includes(t,index),t=>source.Offset(t,offsets));
                        Debug.Log($"[Fortress authored panorama] legacy comparison variant={index}; reach={reach}; objects={count}");
                        return;
                    }
#endif
                    throw new InvalidOperationException($"Missing or stale prepared fortress panorama variant {index}");
                }
#if UNITY_EDITOR
                if(UnityEditor.SessionState.GetBool("Podz.SkipAuthoredFortressPanorama",false))
                {
                    FortressRim();FortressFlanks(reach);return;
                }
#endif
                throw new InvalidOperationException($"Missing authored panorama source or unexpected fortress reach {reach}");
            }

            void FortressRim()
            {
                var m = new CrownMasonry(this, false);
                PanoramaGroup(FortressPanorama.Region.Centre);
                m.Vault();
                CaptureFortPiece("Свод над крепостью", C);
                m.Horizon();
                CaptureFortPiece("Дальние скалы и башни", C);
                PanoramaGroup(FortressPanorama.Region.Keep);
                var n = m.Front(new Vector3(Mathf.Lerp(C.x, Eye.x, .48f), 0, Max.z), 0);
                m.Stronghold(n);
                CaptureFortPiece("Северная цитадель", n.P(0,0,21));
                PanoramaGroup(FortressPanorama.Region.South);
                var s = m.Front(new Vector3(Eye.x, 0, Min.z), 180);
                m.HighWalk(s, 26, 19, 1.1f, true);
                CaptureFortPiece("Разрушенный мост", s.P(0,0,19));
                m.Outpost(s,-23,20,5.7f,11,false);
                CaptureFortPiece("Южная башня I", s.P(-23,0,20));
                m.Outpost(s,17,21,6.5f,15,true);
                CaptureFortPiece("Южная башня II", s.P(17,0,21));
                m.March(s,4,37,24,6);
                CaptureFortPiece("Южная стена", s.P(4,0,37));
                PanoramaGroup(FortressPanorama.Region.West);
                var w = m.Front(new Vector3(Min.x, 0, C.z), -90);
                m.March(w,1,44,23,13);
                CaptureFortPiece("Западная стена", w.P(1,0,44));
                PanoramaGroup(FortressPanorama.Region.East);
                var e = m.Front(new Vector3(Max.x, 0, C.z), 90);
                m.March(e,6,53,26,15);
                CaptureFortPiece("Восточная стена", e.P(6,0,53));
            }

            void FortressFlanks(float reach)
            {
                var m = new CrownMasonry(this, false);
                var e = m.Front(new Vector3(Max.x, 0, C.z), 90);
                var w = m.Front(new Vector3(Min.x, 0, C.z), -90);
                PanoramaGroup(FortressPanorama.Region.East, reach);
                m.HighWalk(e,reach,13f,8.2f,false);
                CaptureFortPiece("Восточная галерея", e.P(0,0,13f));
                m.Outpost(e,-reach-1,13,6.4f,16,true);
                CaptureFortPiece("Восточная башня I", e.P(-reach-1,0,13));
                m.Outpost(e,reach+1,13,5.6f,12,false);
                CaptureFortPiece("Восточная башня II", e.P(reach+1,0,13));
                PanoramaGroup(FortressPanorama.Region.West, reach);
                m.Outpost(w,-reach+6,18,6.1f,14,true);
                CaptureFortPiece("Западная башня I", w.P(-reach+6,0,18));
                m.Outpost(w,reach-7,21,6.8f,19,false);
                CaptureFortPiece("Западная башня II", w.P(reach-7,0,21));
                m.Hall(w,-1,16,Mathf.Max(10,reach*.84f),9f);
                CaptureFortPiece("Западный зал", w.P(-1,0,16));
            }

            [System.Diagnostics.Conditional("UNITY_EDITOR")]
            void PanoramaGroup(FortressPanorama.Region region, float reach = 0)
            {
#if UNITY_EDITOR
                if (_panoramaAnchors == null) return;
                _fortParent = _panoramaAnchors[(int)region];
                if (reach == 0) return;
                var bank = region == FortressPanorama.Region.East ? _eastBank : _westBank;
                int variant = FortressPanorama.Variant(reach);
                bank[variant] = new GameObject($"Вариант {variant + 1:00} · {reach:0.##} м").transform;
                bank[variant].SetParent(_fortParent, false);
                _fortParent = bank[variant];
#endif
            }

#if UNITY_EDITOR
            Transform[] _panoramaAnchors, _eastBank, _westBank;

            static Backdrop PanoramaBuilder(FortressPanorama module)
            {
                var b = new Backdrop(module.transform, module.transform, null, 3, Vector3.zero);
                b.SetAtlas(3);
                if (b._atlas == null || !b.Ready || module.Preview == null)
                    throw new InvalidOperationException("Не найден материал крепости.");
                b._fortMaterial = module.Preview;
                return b;
            }

            internal static void CreatePanorama(FortressPanorama module, Transform[] anchors, Transform[] east, Transform[] west)
            {
                var b = PanoramaBuilder(module);
                b._panoramaAnchors = anchors;
                b._eastBank = east;
                b._westBank = west;
                string[] labels = { "Небосвод", "Цитадель", "Восток", "Запад", "Юг", "Дальние галереи" };
                var pivots = new[] { Vector3.zero, Vector3.forward * 18f, Vector3.right * 18f,
                    Vector3.left * 18f, Vector3.back * 18f, Vector3.forward * 18f };
                for (int i = 0; i < anchors.Length; i++)
                {
                    anchors[i] = new GameObject(labels[i]).transform;
                    anchors[i].SetParent(module.transform, false);
                    anchors[i].localPosition = pivots[i];
                }
                b.FortressRim();
                for (int i = 0; i < FortressPanorama.VariantCount; i++) b.FortressFlanks(FortressPanorama.Reach(i));
                b.PanoramaGroup(FortressPanorama.Region.Keep);
                b.FortressWaterfront();
                b.CaptureFortPiece("Мостовые аркады", Vector3.forward * 29f);
                b.PanoramaGroup(FortressPanorama.Region.Galleries);
                b.FortressTerraces();
                b.CaptureFortPiece("Надвратные галереи", Vector3.forward * 75f);
                b.BuildAtlasShafts(3, null);
            }

            internal static int CheckPanorama(FortressPanorama source)
            {
                var b = PanoramaBuilder(source);
                int Take()
                {
                    int n = 0;
                    foreach (var chunk in b._chunks.Values) n += chunk.V.Count / 3;
                    b._chunks.Clear();
                    return n;
                }
                b.FortressRim();
                b.FortressWaterfront();
                b.FortressTerraces();
                int common = Take();
                var filters = source.GetComponentsInChildren<MeshFilter>(true);
                for (int variant = 0; variant < FortressPanorama.VariantCount; variant++)
                {
                    b.FortressFlanks(FortressPanorama.Reach(variant));
                    int expected = common + Take(), result = 0;
                    foreach (var filter in filters)
                        if (source.Includes(filter.transform, variant) && filter.GetComponent<MeshRenderer>().enabled)
                            result += (int)filter.sharedMesh.GetIndexCount(0) / 3;
                    if (result != expected)
                        throw new InvalidOperationException($"Panorama variant {variant}: {result} != {expected}");
                }
                if (source.Shaft == null || !source.Shaft.TryGetComponent<MeshFilter>(out var shaft) ||
                    shaft.sharedMesh.GetIndexCount(0) != 864) throw new InvalidOperationException("Проверьте оба луча.");
                return FortressPanorama.VariantCount;
            }
#endif
        }
    }
}
