using System.Collections.Generic;

namespace Podz
{
    // Одна запись на порцию, независимо от числа видимых крупинок.
    internal sealed class Seasoning
    {
        readonly Dictionary<Spice, int> doses = new Dictionary<Spice, int>();

        internal void Clear() => doses.Clear();
        internal int Count(Spice kind) => doses.TryGetValue(kind, out int n) ? n : 0;
        internal void Add(Spice kind) => doses[kind] = Count(kind) + 1;

        internal int Missing(Recipe recipe, Spice kind) =>
            recipe.Spices.TryGetValue(kind, out int n) ? System.Math.Max(0, n - Count(kind)) : 0;

        internal Spice? Next(Recipe recipe)
        {
            foreach (var kind in recipe.Spices.Keys)
                if (Missing(recipe, kind) > 0) return kind;
            return null;
        }

        internal bool Oversalted(Recipe recipe)
        {
            foreach (var pair in doses)
            {
                recipe.Spices.TryGetValue(pair.Key, out int needed);
                if (pair.Value >= needed + 2) return true;
            }
            return false;
        }
    }
}
