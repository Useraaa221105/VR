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
            public Material skin, cut, clean, cracked, preview, prepared;
            public float displaySpan;
        }

        static readonly Dictionary<ItemId, Food> Foods = new Dictionary<ItemId, Food>();
        static readonly int Stage = Shader.PropertyToID("_Stage");
        static readonly int Strike = Shader.PropertyToID("_Strike");
        static readonly int Grate = Shader.PropertyToID("_Grate");
        static MaterialPropertyBlock _block;
        MeshRenderer _surface;
        Food _food;
        ItemId _id;
        Vector4 _strike, _grate;
        float _nextSmoke;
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
            var prepShader = Resources.Load<Shader>("TavernFood/PrepSurface");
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
                var cut = new Material(prepShader && prepShader.isSupported ? prepShader : GameAssets.I.lit.shader)
                    { name = mesh.name + "_cut" };
                ColorUtility.TryParseHtmlString("#" + entry.inside, out var flesh);
                cut.SetColor("_BaseColor", flesh);
                if (cut.shader == prepShader)
                {
                    cut.SetFloat("_Mode", 4);
                    // The slicer gives each newly closed face its own planar UVs.
                    int grain = id == ItemId.SlimeJelly ? 2 : id == ItemId.BasiliskMeat || id == ItemId.DragonMeat ||
                        id == ItemId.MimicMeat || id == ItemId.ShellfishMeat ? 1 : 0;
                    cut.SetFloat("_Grain", grain);
                }
                else cut.SetFloat("_Smoothness", Mathf.Clamp(entry.smoothness + .1f, .23f, .7f));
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
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            if (art._id != id) art._progress = -1;
            art._id = id;
            art._food = food;
            art._surface = renderer;
            // Reinstalling the regular art must preserve the work done on this ingredient.
            if (art._progress > 0) art.Draw(art._progress);
            else
            {
                renderer.sharedMaterial = food.skin;
                renderer.SetPropertyBlock(null);
            }
            return filter;
        }

        public static Material CutMaterial(ItemId id)
        {
            Load();
            return Foods.TryGetValue(id, out var food) ? food.cut : GameAssets.I.lit;
        }

        public static void UpdatePrep(Transform model, ItemId id, float progress, Vector3? hitPoint = null)
        {
            if (!model || !model.TryGetComponent<TavernFoodArt>(out var art) || art._food == null || art._id != id) return;
            progress = Mathf.Clamp(progress, 0, 2);
            float previous = Mathf.Max(0, art._progress);
            if (Mathf.Approximately(progress, previous)) return;
            art._progress = progress;
            if (id == ItemId.DragonMeat)
            {
                // Record the bars in meat space so the sear stays on the steak when lifted.
                if (previous == 0 && Kitchen.I != null)
                {
                    var across = Kitchen.I.transform.right;
                    var axis = model.InverseTransformDirection(across);
                    art._grate = new Vector4(axis.x, axis.y, axis.z, Vector3.Dot(model.position - Kitchen.I.GrillPos, across));
                }
                if (progress > 1.35f && DTime.Now >= art._nextSmoke)
                {
                    art._nextSmoke = DTime.Now + Mathf.Lerp(.14f, .055f, progress - 1);
                    PrepParticles.Smoke(art._surface.bounds.center, progress - 1);
                }
            }
            else if (id == ItemId.MimicMeat)
            {
                var p = model.InverseTransformPoint(hitPoint ?? art._surface.bounds.center);
                p.x = Mathf.Clamp(p.x, -.044f, .044f);
                p.z = Mathf.Clamp(p.z, -.018f, .018f);
                if (previous == 0) art._strike = new Vector4(p.x, p.z, p.x, p.z);
                else { art._strike.z = p.x; art._strike.w = p.z; }
                p.y = art._food.mesh.bounds.max.y - .005f;
                PrepParticles.Shatter(model.TransformPoint(p), progress >= 1);
            }
            else if (id == ItemId.MushroomLegs)
            {
                // Desktop reports the completed stroke once. XR reports the distance continuously.
                if (previous == 0 && progress >= 1 && !Ingredient.VrKitchen && art.isActiveAndEnabled)
                {
                    // Bind the prepared material immediately, even on a paused frame.
                    // A cut in the next input event inherits its finished (Stage=1) defaults.
                    art.Draw(.0001f);
                    art.StartCoroutine(art.Brush());
                    return;
                }
                PrepParticles.Brush(art._surface.bounds.center, previous, progress);
            }
            else if (id == ItemId.MandrakeRoot || id == ItemId.ShellfishMeat)
                PrepParticles.Rinse(art._surface.bounds, previous, progress);
            art.Draw(progress);
        }

        IEnumerator Brush()
        {
            float t = 0;
            while (t < 1)
            {
                float next = Mathf.Min(1f, t + DTime.Delta / .22f);
                Draw(next);
                PrepParticles.Brush(_surface.bounds.center, t, next);
                t = next;
                yield return null;
            }
        }

        void Draw(float progress)
        {
            if (progress <= 0)
            {
                _surface.sharedMaterial = _food.skin;
                _surface.SetPropertyBlock(null);
                return;
            }
            if (!_food.prepared)
            {
                var shader = Resources.Load<Shader>("TavernFood/PrepSurface");
                var finish = _food.clean ? _food.clean : _food.skin;
                if (!shader || !shader.isSupported) _food.prepared = finish;
                else
                {
                    var mat = new Material(shader) { name = finish.name + " prepared" };
                    mat.SetTexture("_BaseMap", finish.GetTexture("_BaseMap"));
                    mat.SetTextureScale("_BaseMap", finish.GetTextureScale("_BaseMap"));
                    mat.SetTextureOffset("_BaseMap", finish.GetTextureOffset("_BaseMap"));
                    var initial = _food.cracked ? _food.cracked : _food.skin;
                    var offset = initial.GetTextureOffset("_BaseMap");
                    mat.SetVector("_InitialTile", new Vector4(offset.x, offset.y, 0, 0));
                    mat.SetFloat("_Mode", _id == ItemId.MushroomLegs ? 0 : _id == ItemId.MimicMeat ? 2 :
                        _id == ItemId.DragonMeat ? 3 : 1);
                    _food.prepared = mat;
                }
            }
            // Split pieces inherit this material's default (clean) state, never the temporary wipe.
            if (_surface.sharedMaterial != _food.prepared) _surface.sharedMaterial = _food.prepared;
            _block ??= new MaterialPropertyBlock();
            _block.SetFloat(Stage, progress);
            _block.SetVector(Strike, _strike);
            _block.SetVector(Grate, _grate);
            _surface.SetPropertyBlock(_block);
        }
    }
}
