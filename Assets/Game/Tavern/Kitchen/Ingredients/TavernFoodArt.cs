using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // The kitchen and fridge share food art; dungeon loot keeps its own model.
    // The Blender export has a single indexed, watertight hull per edible item.
    [DisallowMultipleComponent]
    public sealed class TavernFoodArt : MonoBehaviour
    {
        [Serializable]
        class Export
        {
            public Shape[] shapes;
        }

        [Serializable]
        class Shape
        {
            public string name;
            public float[] xyzuv;
            public int[] indices;
            public string inside;
            public float smoothness;
        }

        sealed class Food
        {
            public Mesh mesh;
            public Material skin, cut, clean, cracked, preview;
            public float displaySpan;
        }

        static readonly Dictionary<ItemId, Food> Foods = new Dictionary<ItemId, Food>();
        static Mesh _chip;
        MeshRenderer _surface;
        Food _food;
        float _progress = -1;

        static Material Skin(Texture2D atlas, int index, string name, float smoothness)
        {
            var mat = new Material(GameAssets.I.lit) { name = name };
            mat.SetTexture("_BaseMap", atlas);
            mat.SetTextureScale("_BaseMap", new Vector2(.25f, .25f));
            mat.SetTextureOffset("_BaseMap", new Vector2(index % 4, index / 4) * .25f);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", smoothness);
            return mat;
        }

        static void Load()
        {
            if (Foods.Count != 0 && Foods.TryGetValue(ItemId.Carrot, out var carrot) && carrot.mesh != null) return;
            Foods.Clear();
            var source = Resources.Load<TextAsset>("TavernFood/Shapes");
            var atlas = Resources.Load<Texture2D>("TavernFood/TavernFood");
            if (source == null || atlas == null)
            {
                Debug.LogError("Tavern ingredient mesh or texture export missing.");
                return;
            }
            var shapes = JsonUtility.FromJson<Export>(source.text).shapes;
            for (int i = 0; i < shapes.Length; i++)
            {
                var entry = shapes[i];
                if (!Enum.TryParse(entry.name, out ItemId id)) continue;
                var data = entry.xyzuv;
                var vertices = new Vector3[data.Length / 5];
                var uv = new Vector2[vertices.Length];
                for (int j = 0; j < vertices.Length; ++j)
                {
                    int k = j * 5;
                    vertices[j] = new Vector3(data[k], data[k+1], data[k+2]);
                    uv[j] = new Vector2(data[k+3], data[k+4]);
                }
                var mesh = new Mesh { name = "Tavern_" + entry.name, vertices = vertices, uv = uv, triangles = entry.indices };
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var skin = Skin(atlas, i, mesh.name, entry.smoothness);
                var cut = new Material(GameAssets.I.lit) { name = mesh.name + "_cut" };
                ColorUtility.TryParseHtmlString("#" + entry.inside, out var flesh);
                cut.SetColor("_BaseColor", flesh);
                cut.SetFloat("_Smoothness", Mathf.Clamp(entry.smoothness + .1f, .23f, .7f));
                // Fit using the radial footprint, not just an axis-aligned width:
                // the four copies on each shelf have different headings.
                Vector3 c = mesh.bounds.center;
                float radius2 = 0f;
                foreach (var v in vertices)
                    radius2 = Mathf.Max(radius2, (v.x-c.x)*(v.x-c.x) + (v.z-c.z)*(v.z-c.z));
                var food = new Food { mesh = mesh, skin = skin, cut = cut,
                    displaySpan = Mathf.Max(mesh.bounds.size.y, 2f * Mathf.Sqrt(radius2), .001f) };
                // The five extra atlas tiles are adjacent to the eleven skins.
                switch (id)
                {
                    case ItemId.MushroomLegs: food.clean = Skin(atlas, 11, "Brushed mushroom", .29f); break;
                    case ItemId.MandrakeRoot: food.clean = Skin(atlas, 12, "Rinsed mandrake", .44f); break;
                    case ItemId.ShellfishMeat: food.clean = Skin(atlas, 13, "Rinsed shellfish", .53f); break;
                    case ItemId.MimicMeat:
                        food.cracked = Skin(atlas, 14, "Split shell", .34f);
                        food.clean = Skin(atlas, 15, "Mimic flesh", .41f);
                        break;
                }
                Foods[id] = food;
            }
        }

        // A display is art only: the slot, not an individual miniature, handles grabs.
        // Keep old authored models only as an edit-time or missing-resource fallback.
        internal static Transform FridgeDisplay(ItemId id, Transform parent, float size,
            bool preview = false, Transform previous = null)
        {
            if (Application.isPlaying)
            {
                Load();
                if (Foods.TryGetValue(id, out var food))
                {
                    var root = new GameObject("Food_" + id).transform;
                    root.SetParent(parent, false);
                    if (previous != null)
                    {
                        root.SetLocalPositionAndRotation(previous.localPosition, previous.localRotation);
                        root.gameObject.SetActive(previous.gameObject.activeSelf);
                        previous.gameObject.SetActive(false);
                        Destroy(previous.gameObject);
                    }
                    var surface = new GameObject("DisplayMesh").transform;
                    surface.SetParent(root, false);
                    var b = food.mesh.bounds;
                    float k = size / food.displaySpan;
                    surface.localScale = Vector3.one * k;
                    // Slot origin is 10 mm above the shelf. The optional new-stock
                    // highlight is another millimetre higher; sit on that surface.
                    surface.localPosition = preview
                        ? Vector3.up * .035f - b.center * k
                        : new Vector3(-b.center.x*k, -.009f - b.min.y*k, -b.center.z*k);
                    surface.gameObject.AddComponent<MeshFilter>().sharedMesh = food.mesh;
                    var r = surface.gameObject.AddComponent<MeshRenderer>();
                    r.sharedMaterial = food.skin;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    if (preview)
                    {
                        if (!food.preview)
                        {
                            var shader = Resources.Load<Shader>("TavernFood/FridgePreview");
                            if (shader && shader.isSupported)
                            {
                                food.preview = new Material(shader) { name = food.mesh.name + "_preview" };
                                food.preview.SetTexture("_BaseMap", food.skin.GetTexture("_BaseMap"));
                                food.preview.SetTextureOffset("_BaseMap", food.skin.GetTextureOffset("_BaseMap"));
                                food.preview.SetTextureScale("_BaseMap", food.skin.GetTextureScale("_BaseMap"));
                            }
                        }
                        if (food.preview)
                        {
                            r.sharedMaterial = food.preview;
                            // Above the row background, below its text. Prim.OnTop
                            // leaves renderers with an explicit HUD order untouched.
                            r.sortingOrder = Prim.OnTopOrder + 92;
                        }
                    }
                    return root;
                }
            }
            return previous ? previous : FoodModels.Build(id, parent, size);
        }

        public static MeshFilter Install(ItemId id, Transform model)
        {
            if (!model) return null;
            Load();
            if (!Foods.TryGetValue(id, out var food)) return null;
            if (!model.TryGetComponent<TavernFoodArt>(out var art))
            {
                // These are private copies of the prefab's old primitive hierarchy.
                foreach (Transform child in model)
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
                if (model.TryGetComponent<FoodWobble>(out var wobble)) wobble.enabled = false;
                art = model.gameObject.AddComponent<TavernFoodArt>();
            }
            model.localScale = Vector3.one;
            if (!model.TryGetComponent<MeshFilter>(out var filter)) filter = model.gameObject.AddComponent<MeshFilter>();
            if (!model.TryGetComponent<MeshRenderer>(out var renderer)) renderer = model.gameObject.AddComponent<MeshRenderer>();
            filter.sharedMesh = food.mesh;
            renderer.sharedMaterial = food.skin;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.SetPropertyBlock(null);
            art._food = food;
            art._surface = renderer;
            art._progress = -1;
            return filter;
        }

        public static Material CutMaterial(ItemId id)
        {
            Load();
            return Foods.TryGetValue(id, out var food) ? food.cut : GameAssets.I.lit;
        }

        public static void UpdatePrep(Transform model, ItemId id, float progress)
        {
            if (!model || !model.TryGetComponent<TavernFoodArt>(out var art) || art._food == null) return;
            progress = Mathf.Clamp(progress, 0, 2);
            float previous = art._progress;
            if (Mathf.Approximately(progress, previous)) return;
            art._progress = progress;
            var food = art._food;
            var surface = art._surface;
            if (id == ItemId.DragonMeat)
            {
                var roast = new Color(.64f, .56f, .40f);
                Prim.SetColor(surface, progress <= 1
                    ? Color.Lerp(Color.white, roast, progress)
                    : Color.Lerp(roast, new Color(.075f, .055f, .045f), progress - 1));
            }
            else if (id == ItemId.MimicMeat)
            {
                var skin = progress >= 1 ? food.clean : progress >= .5f ? food.cracked : food.skin;
                if (surface.sharedMaterial == skin) return;
                surface.sharedMaterial = skin;
                if (progress > previous && model.gameObject.activeInHierarchy)
                    art.StartCoroutine(art.FlyingShell(progress >= 1 ? 6 : 3));
            }
            else if (food.clean != null)
            {
                var skin = progress >= 1 ? food.clean : food.skin;
                if (surface.sharedMaterial != skin) surface.sharedMaterial = skin;
                // Cleaning/washing brightens the surface. When complete the actual
                // shared skin carries the clean texture into any later slices.
                if (progress >= 1 || progress <= 0) surface.SetPropertyBlock(null);
                else Prim.SetColor(surface, Color.Lerp(Color.white, new Color(1.34f, 1.35f, 1.38f), progress));
            }
        }

        // Tiny shell flakes are decorative. They never take physics or recipe slots.
        IEnumerator FlyingShell(int count)
        {
            if (_chip == null)
            {
                _chip = new Mesh
                {
                    name = "Mimic shell chip",
                    vertices = new[] { new Vector3(-.007f, 0, 0), new Vector3(.005f, 0, .004f),
                        new Vector3(.004f, 0, -.005f), new Vector3(0, .004f, 0) },
                    triangles = new[] { 0,2,1, 0,1,3, 1,2,3, 2,0,3 }
                };
                _chip.RecalculateNormals();
            }
            var origin = _surface.bounds.center + Vector3.up * .018f;
            var chips = new Transform[count];
            const float duration = .32f;
            for (int i = 0; i < count; ++i)
            {
                var chip = new GameObject("Shell flake");
                chip.AddComponent<MeshFilter>().sharedMesh = _chip;
                var renderer = chip.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _food.skin;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                chips[i] = chip.transform;
                Destroy(chip, duration);
            }
            for (float t = 0; t < duration; t += Time.deltaTime)
            {
                for (int i = 0; i < count; ++i)
                {
                    if (!chips[i]) continue;
                    float a = 2 * Mathf.PI * i / count;
                    var travel = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (.32f*t);
                    chips[i].position = origin + travel + Vector3.up * (t * (1.22f - 4.9f*t));
                    chips[i].localRotation = Quaternion.Euler(t*970f, a*57f, t*620f);
                    chips[i].localScale = Vector3.one * (1 - t/duration);
                }
                yield return null;
            }
        }
    }
}
