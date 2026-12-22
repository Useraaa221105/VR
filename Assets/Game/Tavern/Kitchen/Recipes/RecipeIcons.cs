using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // The two views share the same ordered list of individual missing portions.
    internal readonly struct RecipePortion
    {
        internal readonly ItemId? Food;
        internal readonly Spice Kind;
        internal RecipePortion(ItemId food) { Food = food; Kind = default; }
        internal RecipePortion(Spice spice) { Food = null; Kind = spice; }

        internal static void Collect(List<RecipePortion> missing, Recipe recipe,
            IReadOnlyList<ItemId> ingredients, Seasoning spices)
        {
            missing.Clear();
            var inPot = new List<ItemId>(ingredients);
            foreach (var item in recipe.Items)
                if (!inPot.Remove(item)) missing.Add(new RecipePortion(item));
            foreach (var kind in recipe.Spices.Keys)
                for (int n = spices.Missing(recipe, kind); n > 0; --n)
                    missing.Add(new RecipePortion(kind));
        }
    }

    internal sealed class RecipeIcons
    {
        static readonly Color Brass = new Color(.93f,.63f,.26f);
        static readonly Color Enamel = new Color(.06f,.22f,.23f);
        readonly Transform root;
        readonly bool wall;
        Transform row, strip, progress, clock, ladle, stirFill;
        Recipe previous;
        int revision = -1;
        SoupState state;
        bool stirring, waiting, cold;
        float barWidth;
        public int Count { get; private set; }

        public RecipeIcons(Transform root, bool wall)
        {
            this.root = root;
            this.wall = wall;
            if (wall)
            {
                var bg = root.Find("Bg");
                if (bg) Prim.SetColor(bg.GetComponent<Renderer>(), new Color(.045f,.105f,.12f), new Color(.008f,.023f,.027f));
                foreach (int side in new[] { -1, 1 })
                {
                    Prim.Cube("Trim",root,new Vector3(0,side*.575f,-.006f),new Vector3(1.5f,.009f,.005f),Brass,false);
                    Prim.Cube("Inlay",root,new Vector3(0,side*.575f,-.012f),new Vector3(.039f,.039f,.009f),
                        Brass,false).transform.localRotation = Quaternion.Euler(0,0,45);
                }
            }
            else
            {
                var s = root.parent.lossyScale;
                root.localScale = new Vector3(1f/s.x,1f/s.y,1f/s.z);
            }
        }

        static Transform Replace(Transform old, Transform parent, string name)
        {
            if (old)
            {
                old.gameObject.SetActive(false);
                Object.Destroy(old.gameObject);
            }
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        internal void Draw(Cauldron pot, Recipe recipe)
        {
            bool changed = previous != recipe || state != pot.State || revision != pot.Revision;
            if (changed)
            {
                previous = recipe;
                revision = pot.Revision;
                state = pot.State;
                row = Replace(row, root, "MissingPortions");
                var remaining = pot.Remaining(recipe);
                Count = remaining.Count;
                for (int i = 0; i < Count; ++i) Medallion(remaining[i], i);
            }

            bool noFire = pot.CurrentHeat == 0 && state == SoupState.Cooking && !pot.WaitingForSpices;
            if (changed || stirring != pot.StirNow || waiting != pot.WaitingForSpices || cold != noFire)
            {
                stirring = pot.StirNow;
                waiting = pot.WaitingForSpices;
                cold = noFire;
                Status(recipe, pot.DraftUnlocked);
            }
            if (progress)
            {
                Fill(progress, pot.Progress01);
                clock.localRotation = Quaternion.Euler(0,0,-360 * pot.Progress01);
            }
            if (ladle)
            {
                ladle.localRotation = Quaternion.Euler(0,0,Mathf.Sin(Time.time*6)*30);
                Fill(stirFill, (float)pot.Stirs / Cauldron.StirsNeeded);
            }
        }

        void Medallion(RecipePortion portion, int i)
        {
            int columns = wall ? (Count == 4 ? 2 : 3) : 6;
            int line = i / columns;
            int n = Mathf.Min(columns,Count - columns*line);
            float size = wall ? .385f : .155f;
            float x = (i % columns - (n-1)*.5f) * size * 1.14f;
            float y = wall ? .10f + (Count > columns ? (.5f-line)*.435f : 0) : 0;
            var tile = new GameObject(portion.Food?.ToString() ?? portion.Kind.ToString()).transform;
            tile.SetParent(row,false);
            tile.localPosition = new Vector3(x,y,-.018f);
            Disc(1,0,Brass);
            Disc(.936f,-.007f,Enamel);
            // A shallow relief keeps models inside their brass rims when viewed from below.
            var relief = new GameObject("Relief").transform;
            relief.SetParent(tile, false);
            relief.localPosition = Vector3.back * .013f;
            relief.localScale = new Vector3(1,1,wall ? .24f : .52f);
            Transform model;
            if (portion.Food is ItemId id)
            {
                model = new GameObject("Food_" + id).transform;
                model.SetParent(relief, false);
                if (!TavernFoodArt.Install(id, model))
                {
                    Object.Destroy(model.gameObject);
                    model = FoodModels.Build(id, relief, size);
                }
            }
            else model = SpiceShaker.Model(relief,portion.Kind);
            model.localRotation = portion.Food.HasValue
                ? Quaternion.Euler(-22,32,-7) : Quaternion.Euler(-16,18,7);
            // Fit the rotated silhouette, regardless of the model's authored pivot or units.
            var bounds = new Bounds();
            bool first = true;
            foreach (var mesh in model.GetComponentsInChildren<MeshFilter>())
            {
                if (!mesh.sharedMesh) continue;
                var b = mesh.sharedMesh.bounds;
                var m = relief.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
                for (int j=0;j<8;j++)
                {
                    var v = m.MultiplyPoint3x4(new Vector3((j&1)==0 ? b.min.x : b.max.x,
                        (j&2)==0 ? b.min.y : b.max.y, (j&4)==0 ? b.min.z : b.max.z));
                    if (first) bounds = new Bounds(v,Vector3.zero);
                    else bounds.Encapsulate(v);
                    first = false;
                }
            }
            float scale = size * .76f / Mathf.Max(.001f, bounds.size.x, bounds.size.y);
            model.localScale *= scale;
            model.localPosition = -bounds.center * scale + Vector3.back * (.005f + bounds.extents.z * scale);
            if (portion.Food.HasValue)
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>())
                    Prim.SetColor(renderer, Color.white * 1.85f);
            foreach (var collider in model.GetComponentsInChildren<Collider>()) collider.enabled = false;

            void Disc(float diameter, float z, Color tint)
            {
                float d = size * diameter;
                var obj = Prim.Shape(PrimitiveType.Cylinder,"Rim",tile,new Vector3(0,0,z),
                    new Vector3(d,.003f,d),tint,false);
                obj.transform.localRotation = Quaternion.Euler(90,0,0);
                Prim.SetEmission(obj.GetComponent<Renderer>(),tint*.54f);
            }
        }

        void Status(Recipe recipe, bool showHeat)
        {
            strip = Replace(strip, root, "CookingSignal");
            strip.localPosition = new Vector3(0,wall ? -.43f : .158f,-.035f);
            if (!wall) strip.localScale = Vector3.one * .58f;
            progress = clock = ladle = stirFill = null;
            if (state == SoupState.Ready)
            {
                PicIcons.Bowl(strip, Vector3.up * (wall ? .43f : 0),wall ? .58f : .23f,recipe.SoupColor);
                return;
            }
            if (state == SoupState.Burnt || state == SoupState.Ruined)
            {
                PicIcons.Cauldron(strip,Vector3.up*(wall ? .43f : 0),wall ? .5f : .2f,new Color(.32f,.09f,.04f));
                return;
            }
            if (state == SoupState.Empty)
                PicIcons.Pitcher(strip,Vector3.zero,.19f);
            if (state != SoupState.Cooking || waiting) return;
            barWidth = .68f;
            clock = PicIcons.Timer(strip,new Vector3(-.49f,0,0),.17f).Find("Hand");
            progress = Bar(0,new Color(.19f,.88f,.72f));
            if (stirring)
            {
                ladle = PicIcons.Tool(strip,ToolType.Ladle,new Vector3(.49f,0,0),.235f);
                stirFill = Bar(-.065f,Brass);
            }
            else if (cold || showHeat)
            {
                int flames = cold ? 1 : recipe.Heat;
                for (int i=0;i<flames;i++)
                    PicIcons.Flame(strip,new Vector3(.45f+i*.105f,0,0),cold ? .2f : .126f);
            }
        }

        Transform Bar(float y, Color tint)
        {
            Prim.Cube("Track",strip,new Vector3(0,y,0),new Vector3(barWidth,.045f,.009f),Enamel,false);
            var fill = Prim.Cube("Progress",strip,new Vector3(0,y,-.01f),Vector3.one,tint,false);
            Prim.SetEmission(fill.GetComponent<Renderer>(),tint*.42f);
            return fill.transform;
        }

        void Fill(Transform fill, float fraction)
        {
            float width = Mathf.Max(.001f,barWidth*fraction);
            fill.localScale = new Vector3(width,.033f,.009f);
            fill.localPosition = new Vector3((width-barWidth)*.5f,fill.localPosition.y,-.01f);
        }
    }
}
