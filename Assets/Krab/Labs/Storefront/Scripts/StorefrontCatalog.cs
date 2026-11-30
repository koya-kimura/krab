using System;
using System.Collections.Generic;
using Krab.ImageLayer.Unity.Library;

namespace Krab.Labs.Storefront
{
    /// <summary>One card of the feed: a photo clip from the image library, or a procedural motion.</summary>
    public sealed class StorefrontProduct
    {
        public string Category;
        public string Name;
        public int Price;
        public int SalePercent;
        public float Rating;
        public int Reviews;
        public string Badge;
        public ImageClip Clip;

        /// <summary>-1 for photo products; otherwise the motion drawn as the product image.</summary>
        public int Motion = -1;

        public int Seed;
    }

    /// <summary>Makes product names, prices and badges from the library's set and clip names.</summary>
    public static class StorefrontCatalog
    {
        private static readonly string[] Badges = { null, null, null, "NEW", "BEST SELLER", "LIMITED", "ONLY 2 LEFT" };
        private static readonly string[] MotionNames = { "ORBIT", "EQUALIZER", "PULSE GRID", "RINGS" };
        private static readonly string[] Suffixes = { "", " PRO", " LITE", " MAX", " 2.0", " ORIGINAL" };

        public static List<StorefrontProduct> Build(ImageLibrary library, int motionEvery, int seed)
        {
            var products = new List<StorefrontProduct>();
            var random = new Random(seed);
            if (library != null)
            {
                foreach (var set in library.Sets)
                {
                    foreach (var clip in set.Clips)
                        products.Add(Create(set.Name.ToUpperInvariant(), clip, -1, random));
                }
            }

            // Motion products are spread through the photos, so every few cards one of them moves on its own.
            motionEvery = Math.Max(motionEvery, 1);
            var motionCount = Math.Max(products.Count / motionEvery, MotionNames.Length);
            for (var i = 0; i < motionCount; i++)
            {
                var motion = i % MotionNames.Length;
                var index = Math.Min(products.Count, (i + 1) * motionEvery - 1);
                products.Insert(index, Create("MOTION", null, motion, random));
            }

            return products;
        }

        public static void Shuffle(List<StorefrontProduct> products, int seed)
        {
            var random = new Random(seed);
            for (var i = products.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                (products[i], products[j]) = (products[j], products[i]);
            }
        }

        private static StorefrontProduct Create(string category, ImageClip clip, int motion, Random random)
        {
            var baseName = motion >= 0 ? MotionNames[motion] : category;
            var number = random.Next(1, 99);
            return new StorefrontProduct
            {
                Category = category,
                Name = $"{baseName} {number:00}{Suffixes[random.Next(Suffixes.Length)]}",
                Price = (random.Next(8, 300) * 100) - 20,
                SalePercent = 10 * random.Next(2, 8),
                Rating = 3.5f + (float)random.NextDouble() * 1.5f,
                Reviews = random.Next(3, 4000),
                Badge = Badges[random.Next(Badges.Length)],
                Clip = clip,
                Motion = motion,
                Seed = random.Next()
            };
        }
    }
}
