using System;
using System.Collections.Generic;
using System.Linq;

namespace PlateUpBlueShop
{
    /// <summary>A shop builder option (CShopBuilderOption) reduced to the fields the pool filter needs.</summary>
    public struct PoolOption
    {
        public int Appliance;
        public int Tags;            // ShoppingTags as int
        public bool IsRemoved;
        public bool SellAsUpgrade;
        public bool IsStaple;       // Staple != ShopStapleType.NonStaple
    }

    /// <summary>One row of the picker: a blueprint and the price the card would cost after the change.</summary>
    public struct PickerEntry
    {
        public int Appliance;
        public string Name;
        public int Price;
    }

    /// <summary>Pure rules of the mod; no game types so they can be unit tested.</summary>
    public static class BlueprintRules
    {
        /// <summary>Copy of ShoppingTagsExtensions.DefaultShoppingTag: what a normal nightly letter can draw from.</summary>
        public const int DefaultShoppingTags = 0x4 | 0x8 | 0x10 | 0x20 | 0x40 | 0x100 | 0x200;
        public const int DecorationTag = 0x2, SpecialEventTag = 0x2000;

        /// <summary>Basic blueprints the run allows, deduplicated, in first-seen order.</summary>
        public static List<int> AllowedAppliances(IEnumerable<PoolOption> options)
        {
            var seen = new HashSet<int>();
            var result = new List<int>();
            foreach (var o in options)
            {
                if (o.IsRemoved || o.SellAsUpgrade)
                    continue;
                if (!o.IsStaple && (o.Tags & DefaultShoppingTags) == 0)
                    continue;
                if (seen.Add(o.Appliance))
                    result.Add(o.Appliance);
            }
            return result;
        }

        /// <summary>
        /// Price of the card after changing it to an appliance with base price <paramref name="newBase"/>:
        /// keeps the card's current price ratio, or applies the discount multiplier when the current base is 0.
        /// </summary>
        public static int NewPrice(int cardPrice, int currentBase, int newBase, float discountMultiplier)
        {
            if (currentBase <= 0)
                return (int)Math.Ceiling(newBase * (double)discountMultiplier);
            return (int)((newBase * (long)cardPrice + currentBase - 1) / currentBase);
        }

        /// <summary>A card can be changed when it costs money and isn't a decor or special-event item.</summary>
        public static bool IsChangeable(int cardPrice, int currentApplianceTags) =>
            cardPrice > 0 && (currentApplianceTags & (DecorationTag | SpecialEventTag)) == 0;

        public static List<PickerEntry> BuildEntries(IEnumerable<(int appliance, string name, int basePrice)> allowed,
                                                     int cardPrice, int currentBase, float discountMultiplier) =>
            allowed
                .Select(a => new PickerEntry
                {
                    Appliance = a.appliance,
                    Name = a.name,
                    Price = NewPrice(cardPrice, currentBase, a.basePrice, discountMultiplier),
                })
                .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(e => e.Appliance)
                .ToList();
    }
}
