using System;
using System.Collections.Generic;
using UnityEngine;

namespace CardData
{
    public static class Config
    {
        private static IReadOnlyDictionary<string, Color> rarityColors;
        private static IReadOnlyDictionary<string, Color> classColors;

        public static IReadOnlyDictionary<string, Color> RarityColors
        {
            get { EnsureLoaded(); return rarityColors; }
        }

        public static IReadOnlyDictionary<string, Color> ClassColors
        {
            get { EnsureLoaded(); return classColors; }
        }

        private static void EnsureLoaded()
        {
            if (rarityColors != null) return;
            TextAsset asset = Resources.Load<TextAsset>("CardData/class_colors");
            if (asset == null)
                throw new InvalidOperationException("Missing Resources/CardData/class_colors.json.");

            Dictionary<string, object> sections = CDJsonUtils.JSONToDict(asset.text);
            IReadOnlyDictionary<string, Color> loadedRarities = ParseColors(sections, "rarity");
            IReadOnlyDictionary<string, Color> loadedClasses = ParseColors(sections, "class");
            rarityColors = loadedRarities;
            classColors = loadedClasses;
        }

        private static IReadOnlyDictionary<string, Color> ParseColors(Dictionary<string, object> sections, string section)
        {
            if (!sections.TryGetValue(section, out object value) || value is not Dictionary<string, object> entries)
                throw new FormatException($"Missing '{section}' colors in class_colors.json.");

            Dictionary<string, Color> colors = new(StringComparer.Ordinal);
            foreach (KeyValuePair<string, object> entry in entries)
            {
                if (entry.Value is not string code || !ColorUtility.TryParseHtmlString(code, out Color color))
                    throw new FormatException($"Invalid {section} color for '{entry.Key}' in class_colors.json.");
                colors.Add(entry.Key, color);
            }

            return colors;
        }
    }
}
