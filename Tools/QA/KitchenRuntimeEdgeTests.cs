using System;
using System.Collections.Generic;
using Podz;
using UnityEngine;

internal static class KitchenRuntimeEdge
{
    static int count, cases;
    static void Check(bool x,string note) { if(!x) throw new Exception(note); ++count; }
    static PortionLedger Make(int n) { var x=new PortionLedger(); for(int i=1;i<n;i++) Check(x.Split(i-1)==i,"split"); return x; }
    // Cross-check every possible partition of 1..15 pieces among two pots, waste and pieces not yet used.
    static void Pattern(int n,int a,int b,int waste,bool reverse)
    {
        int required=(int)Math.Ceiling(.8m*n);
        int ca=0,cb=0,left=n; bool complete=false,lost=false,locked=false;
        var x=Make(n); int slot=0;
        var groups=reverse ? new[]{2,1,0} : new[]{0,1,2};
        foreach(int g in groups)
        {
            int len=g==0?a:g==1?b:waste;
            for(int i=0;i<len;++i,++slot)
            {
                bool open=!complete&&!lost;
                if(g==2) x.Discard(slot);
                else Check(x.Accept(slot,g)==open,"reject/accept");
                if(open) {
                    --left;
                    if(g!=2) { locked=true; if(g==0) ++ca; else ++cb; }
                    complete=ca>=required||cb>=required;
                    int allowed=!locked&&left>0 ? 15-n : 0;
                    lost=!complete&&5*(Math.Max(ca,cb)+left+allowed)<4*(n+allowed);
                }
                Check(x.Complete==complete&&x.Lost==lost&&x.Required==required&&x.Locked==locked&&
                      x.Remaining==left&&x.Count(0)==ca&&x.Count(1)==cb,"state");
                Check(!x.Accept(slot,0)&&!x.Accept(slot,1),"duplicate");
                if(locked||n==15) Check(!x.CanSplit(slot+1),"late split");
            }
        }
        ++cases;
    }
    static Vector3 P(float x,float y,float z=0) => new Vector3(x,y,z);
    static void Rim(Vector3 a,Vector3 b,bool justReleased,bool yes,float expectedX=0)
    {
        bool crossed=RimPass.TryRimPoint(a,b,1,justReleased,out var point);
        Check(crossed==yes && (!yes || Math.Abs(point.x-expectedX)<.00001),"rim");
    }
    // Managed regression for the production ledger + the actual stage recipe catalogue.
    // The application of a completed portion is verified separately in Main (native physics).
    static void RecipeSequence(ItemId[] ids, int[] pieces, int stage, int recipe)
    {
        int[][] orders = { new[]{0,1,2}, new[]{0,2,1}, new[]{1,0,2}, new[]{1,2,0}, new[]{2,0,1}, new[]{2,1,0} };
        foreach (var order in orders)
        {
            var contents = new List<ItemId>();
            var sources = new[]{ Make(pieces[0]), Make(pieces[1]), Make(pieces[2]) };
            for (int i=0; i<order.Length; i++)
            {
                int source=order[i];
                var portion=sources[source];
                for (int slot=0; slot<portion.Required; slot++)
                {
                    Check(portion.Accept(slot,17),"recipe portion accepted");
                    Check(portion.Complete==(slot+1==portion.Required),"credit only at threshold");
                    if (!portion.Complete)
                        Check(Recipes.Match(contents,stage,false)==null,"partial ingredient never matches");
                }
                contents.Add(ids[source]);
                Check(!portion.Accept(portion.Required-1,17),"repeat slot already consumed");
                for (int slot=portion.Required;slot<portion.Total;slot++)
                    Check(!portion.Accept(slot,17),"leftover never credited");
                Check(Recipes.CanBecome(contents,stage,false),"valid prefix remains possible");
                var match=Recipes.Match(contents,stage,false);
                Check(i<2 ? match==null : match!=null && match.Index==recipe,"stage recipe");
                for (int j=i+1;j<order.Length;j++)
                    Check(sources[order[j]].Count(17)==0,"independent future ingredients");
            }
            if(stage>1) Check(Recipes.Match(contents,1,false)==null,"stage lock");
            contents.Add(ids[0]); Check(Recipes.Match(contents,stage,false)==null,"excess item invalid");
        }
    }
    static void Spices()
    {
        var tilt = new TiltGate();
        Check(!tilt.Tip(1f) && !tilt.Tip(0f), "upright or sideways");
        Check(tilt.Tip(-.35f), "tilt dispenses");
        for (int frame=0; frame<150; ++frame)
            Check(!tilt.Tip(frame%2==0 ? -.7f : -.1f), "held and jittering");
        Check(!tilt.Tip(.8f) && tilt.Tip(-1), "upright resets the tilt");

        var first = new Seasoning();
        var second = new Seasoning();
        var icons = new List<RecipePortion>();
        var items = new List<ItemId>();
        foreach (var recipe in Recipes.All)
        {
            first.Clear();
            items.Clear();
            int count = recipe.Items.Length;
            foreach (var kv in recipe.Spices) count += kv.Value;
            RecipePortion.Collect(icons,recipe,items,first);
            Check(icons.Count==count,"all ingredients and doses");
            foreach (var id in recipe.Items)
            {
                items.Add(id);
                RecipePortion.Collect(icons,recipe,items,first);
                Check(icons.Count==--count,"one food removes one icon");
            }
            foreach (var kv in recipe.Spices)
            {
                for (int i=0;i<kv.Value;++i)
                {
                    Check(first.Next(recipe).HasValue && first.Missing(recipe,kv.Key)==kv.Value-i,"required dose");
                    first.Add(kv.Key);
                    RecipePortion.Collect(icons,recipe,items,first);
                    Check(icons.Count==--count,"one dose removes one icon");
                }
            }
            Check(icons.Count==0 && !first.Next(recipe).HasValue, "fully seasoned");
            Check(second.Next(recipe).HasValue, "independent pot");
            foreach (Spice kind in Enum.GetValues(typeof(Spice))) first.Add(kind);
            Check(!first.Oversalted(recipe),"one extra per type");
            foreach (Spice kind in Enum.GetValues(typeof(Spice)))
            {
                second.Clear();
                recipe.Spices.TryGetValue(kind,out int needed);
                for(int n=0;n<needed+2;n++) second.Add(kind);
                Check(second.Oversalted(recipe),"two excess including unlisted");
                if(needed==0) Check(second.Next(recipe).HasValue,"wrong kind cannot substitute");
                second.Clear();
                Check(!second.Oversalted(recipe) && second.Next(recipe).HasValue,"drain resets");
            }
        }
        Console.WriteLine("PASS seasoning, tilt latch, excess and icon counts for "+Recipes.All.Count+" recipes");
    }

    static void Main()
    {
        Spices();
        for(int n=1;n<=15;n++) for(int a=0;a<=n;a++) for(int b=0;b<=n-a;b++)
            for(int waste=0;waste<=n-a-b;waste++) foreach(bool rev in new[]{false,true})
                Pattern(n,a,b,waste,rev);
        var z=Make(5); z.Accept(0,1); z.Accept(1,1);
        z.Drain(0); Check(z.Count(1)==2&&z.Remaining==3,"wrong pot drained");
        z.Drain(1); Check(z.Lost&&!z.Complete&&z.Count(1)==0,"two drained");
        z=Make(5); z.Accept(0,1); z.Drain(1); Check(!z.Lost&&z.Locked&&z.Count(1)==0,"one drained");
        Check(!z.Accept(0,1),"drained slot cannot be reused");
        for(int i=1;i<=4;i++) Check(z.Accept(i,1),"surviving slots");
        Check(z.Complete&&z.Count(1)==4,"fresh batch");
        var other=Make(5); Check(other.Count(1)==0&&!other.Locked,"other ingredient isolated");
        var pass=new RimPass(); Check(pass.Crossed(P(0,.98f))==null,"first free sample is not a drop");
        Rim(P(.4f,1.5f),P(0,.5f),true,true,.2f); // fast hand or board release
        Rim(P(.4f,1.5f),P(0,.5f),false,true,.2f);
        Rim(P(.1f,.96f),P(.25f,.91f),true,true,.1f); // already inserted then released
        Rim(P(0,.96f),P(0,.96f),true,true); // static release inside
        Rim(P(0,.96f),P(0,.91f),false,false); // moving under, never crossed
        Rim(P(0,.80f),P(0,.70f),true,false); // below permitted release zone
        Rim(P(0,.96f),P(0,1.06f),true,false); // upward through rim
        Rim(P(0,1.06f),P(0,1.03f),false,false); // above
        Rim(P(0,1),P(0,1),false,false); // sliding along rim
        Check(KitchenLoad.RestingContact(0f,0f),"settled on deck");
        Check(KitchenLoad.RestingContact(.003f,-.04f),"solver contact tolerance");
        Check(!KitchenLoad.RestingContact(.12f,0f),"hover above board is not deck support");
        Check(!KitchenLoad.RestingContact(-.04f,0f),"under board is not deck support");
        Check(!KitchenLoad.RestingContact(.004f,-1.7f),"crossing deck in flight is not resting");
        RecipeSequence(new[]{ItemId.SlimeJelly,ItemId.SlimeJelly,ItemId.Cabbage},new[]{3,5,4},1,0);
        RecipeSequence(new[]{ItemId.Carrot,ItemId.Onion,ItemId.BasiliskMeat},new[]{5,3,4},2,3);
        Console.WriteLine("Recipe checks: 12 complete source orders across stage 1 jelly soup and stage 2 basilisk broth; exact ingredient multiplicities, stage gate and no duplicates.");
        Console.WriteLine("PASS "+count+" assertions; "+cases+" ledger partitions/orders; two-pot, drain, duplicates, split cap, independent sources, swept rim and release zone. Managed code, not Unity physics.");
    }
}

