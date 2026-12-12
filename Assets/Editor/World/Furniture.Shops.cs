using System.Collections.Generic;
using UnityEngine;
using M = Game.EditorTools.World.BuildingMaterials;

namespace Game.EditorTools.World
{
    /// <summary>
    /// Stocked shops, home extras and room light switches (Owner, D-147): shelves filled with packaged products
    /// (designs from SignArt), drinks coolers, clothes rails and mannequins, TV walls and laptop tables, bathrooms,
    /// TV units, rugs and floor lamps.
    /// </summary>
    public static partial class Furniture
    {
        /// <summary>What the next shop furnished sells (set by the builder before building a shop).</summary>
        public static SignArt.Style ShopStyle = SignArt.Style.Grocery;

        static int s_Stock;

        // ── Products ─────────────────────────────────────────────────────────────

        static Vector3 ProductSize(int category) => category switch
        {
            0 => new Vector3(0.068f, 0.12f, 0.068f),  // cans
            1 => new Vector3(0.08f, 0.27f, 0.08f),    // bottles
            2 => new Vector3(0.19f, 0.28f, 0.07f),    // cereal and dry goods
            3 => new Vector3(0.17f, 0.24f, 0.07f),    // snacks
            4 => new Vector3(0.14f, 0.26f, 0.09f),    // household jugs
            5 => new Vector3(0.08f, 0.11f, 0.08f),    // jars
            6 => new Vector3(0.09f, 0.12f, 0.045f),   // pharmacy boxes
            _ => new Vector3(0.22f, 0.16f, 0.08f),    // electronics boxes
        };

        static void Product(BuildingKit k, int category, int design, Vector3 at, Vector3 size)
        {
            Rect art = SignArt.Product(category, design);
            switch (category)
            {
                case 0:
                    k.ProductCylinder(art, at, size.x * 0.5f, size.y, -1f, 10);
                    break;
                case 1:
                    k.ProductCylinder(art, at, size.x * 0.5f, size.y * 0.66f, -1f, 10);
                    k.ProductCylinder(SignArt.Patch(category, design), at + Vector3.up * size.y * 0.66f, size.x * 0.5f, size.y * 0.22f, size.x * 0.17f, 8);
                    k.ProductCylinder(SignArt.Patch(4, design), at + Vector3.up * size.y * 0.88f, size.x * 0.17f, size.y * 0.12f, -1f, 6);
                    break;
                case 5:
                    k.ProductCylinder(art, at, size.x * 0.5f, size.y * 0.84f, -1f, 10);
                    k.ProductCylinder(SignArt.Patch(3, design), at + Vector3.up * size.y * 0.84f, size.x * 0.52f, size.y * 0.16f, -1f, 10);
                    break;
                case 4:
                    k.ProductBox(art, at, new Vector3(size.x, size.y * 0.86f, size.z));
                    k.ProductCylinder(SignArt.Patch(2, design), at + new Vector3(size.x * 0.25f, size.y * 0.86f, 0f), 0.022f, size.y * 0.14f, -1f, 6);
                    break;
                default:
                    k.ProductBox(art, at, size);
                    break;
            }
        }

        /// <summary>Fills a shelf board (centred, front at -z) with facings of products two deep, as in a real store.</summary>
        static void Stock(BuildingKit k, float width, float depth, float y, float clear, int[] categories)
        {
            var rng = new System.Random(7919 * ++s_Stock);
            float x = -width * 0.5f + 0.03f;
            while (x < width * 0.5f - 0.08f)
            {
                int cat = categories[rng.Next(categories.Length)], design = rng.Next(32), facings = 2 + rng.Next(4);
                Vector3 size = ProductSize(cat);
                size *= Mathf.Min(1f, (clear - 0.03f) / size.y);
                for (int f = 0; f < facings && x + size.x < width * 0.5f - 0.02f; f++)
                {
                    for (int row = 0; row < 2; row++)
                    {
                        float z = -depth * 0.5f + 0.02f + size.z * 0.5f + row * (size.z + 0.01f);
                        if (z + size.z * 0.5f > depth * 0.5f) break;
                        Product(k, cat, design, new Vector3(x + size.x * 0.5f, y, z), size);
                    }
                    x += size.x + 0.008f;
                }
                x += 0.03f;
            }
        }

        // ── Casino ───────────────────────────────────────────────────────────────

        /// <summary>A bank of three slot machines with stools, lit screens and pull handles.</summary>
        static Piece SlotMachines() => new Piece(2.7f, 1.5f, k =>
        {
            Material screen = M.Plain("M_B_SlotScreen", new Color(0.95f, 0.75f, 0.2f), 0.8f), body = M.Plain("M_B_SlotBody", new Color(0.45f, 0.06f, 0.1f), 0.6f);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.9f + i * 0.9f;
                k.Box(body, new Vector3(x, 0f, 0.45f), new Vector3(0.75f, 1.7f, 0.6f));
                k.Box(M.DarkTrim, new Vector3(x, 0.78f, 0.1f), new Vector3(0.7f, 0.06f, 0.2f));
                k.Box(M.DarkTrim, new Vector3(x, 0.98f, 0.145f), new Vector3(0.6f, 0.45f, 0.02f));
                for (int r = 0; r < 3; r++) k.Box(M.WhitePaint, new Vector3(x - 0.18f + r * 0.18f, 1.05f, 0.13f), new Vector3(0.15f, 0.3f, 0.02f));
                k.Box(screen, new Vector3(x, 1.5f, 0.14f), new Vector3(0.65f, 0.16f, 0.02f));
                k.Cylinder(M.Steel, new Vector3(x + 0.41f, 0.95f, 0.35f), 0.02f, 0.4f, 6);
                k.Prop("bar_chair_round_01", new Vector3(x, 0f, -0.4f), i * 50f);
            }
        });

        /// <summary>A card table: green felt top with a wooden rim, card places, chips and six stools.</summary>
        static Piece CardTable() => new Piece(3.4f, 2.9f, k =>
        {
            Material felt = M.Plain("M_B_Felt", new Color(0.04f, 0.32f, 0.16f), 0.05f), red = M.Plain("M_B_ChipRed", new Color(0.75f, 0.08f, 0.1f), 0.4f);
            k.Box(M.Wood, Vector3.zero, new Vector3(1.1f, 0.74f, 0.6f));
            k.Box(M.Wood, new Vector3(0f, 0.74f, 0f), new Vector3(2.3f, 0.08f, 1.3f), bottom: true);
            k.Box(felt, new Vector3(0f, 0.82f, 0f), new Vector3(2.1f, 0.012f, 1.1f));
            for (int i = 0; i < 5; i++)
            {
                float x = -0.8f + i * 0.4f;
                k.Box(M.WhitePaint, new Vector3(x, 0.832f, -0.3f), new Vector3(0.07f, 0.003f, 0.1f));
                k.Box(M.WhitePaint, new Vector3(x + 0.08f, 0.832f, -0.3f), new Vector3(0.07f, 0.003f, 0.1f));
                k.Cylinder(i % 2 == 0 ? red : M.DarkTrim, new Vector3(x, 0.832f, -0.05f), 0.022f, 0.02f + i * 0.008f, 8);
            }
            Clutter(k, new Vector3(0f, 0.832f, 0.32f), 0.85f, 0.12f, 4, Mess.Cafe);
            for (int i = 0; i < 3; i++)
            {
                k.Prop("bar_chair_round_01", new Vector3(-0.8f + i * 0.8f, 0f, -1.05f), i * 40f);
                k.Prop("bar_chair_round_01", new Vector3(-0.8f + i * 0.8f, 0f, 1.05f), i * 70f);
            }
        });

        static int[] ShelfGoods => ShopStyle switch
        {
            SignArt.Style.Pharmacy => new[] { 6, 6, 6, 4 },
            SignArt.Style.Electronics => new[] { 7 },
            _ => new[] { 2, 3, 4, 5, 2, 3 },
        };

        // ── Shop fittings ────────────────────────────────────────────────────────

        /// <summary>Wall shelving, 2 m wide, five stocked levels.</summary>
        static Piece StockedShelf() => new Piece(2f, 0.5f, k =>
        {
            int[] goods = ShelfGoods;
            k.Box(M.WhitePaint, new Vector3(0f, 0f, 0.22f), new Vector3(2f, 2.1f, 0.06f));
            k.Box(M.DarkTrim, new Vector3(-0.98f, 0f, 0f), new Vector3(0.04f, 2.1f, 0.5f));
            k.Box(M.DarkTrim, new Vector3(0.98f, 0f, 0f), new Vector3(0.04f, 2.1f, 0.5f));
            for (int i = 0; i < 5; i++)
            {
                float y = 0.1f + i * 0.4f;
                k.Box(M.WhitePaint, new Vector3(0f, y - 0.03f, 0f), new Vector3(1.92f, 0.03f, 0.46f), bottom: true);
                k.Box(M.YellowPaint, new Vector3(0f, y - 0.05f, -0.235f), new Vector3(1.92f, 0.05f, 0.01f)); // price strip
                Stock(k, 1.9f, 0.42f, y, 0.36f, goods);
            }
            k.Board(SignArt.SignMaterial, new Vector3(0f, 2.3f, 0.18f), 1.6f, 0.2f, SignArt.Board(ShopStyle == SignArt.Style.Pharmacy ? "PHARMACY" : "FRESH MARKET"));
        });

        /// <summary>Double sided island shelf, 3 m long, three stocked levels each side.</summary>
        static Piece StockedGondola() => new Piece(3f, 1.1f, k =>
        {
            int[] goods = ShopStyle == SignArt.Style.Grocery ? new[] { 0, 2, 3, 5, 3 } : ShelfGoods;
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(3f, 1.55f, 0.1f));
            k.Box(M.DarkTrim, new Vector3(0f, 0f, 0f), new Vector3(3.04f, 0.1f, 1.04f));
            for (int side = -1; side <= 1; side += 2)
            {
                k.Push(new Vector3(0f, 0f, side * 0.29f), side < 0 ? 0f : 180f);
                for (int i = 0; i < 3; i++)
                {
                    float y = 0.12f + i * 0.47f;
                    k.Box(M.WhitePaint, new Vector3(0f, y - 0.03f, 0f), new Vector3(2.96f, 0.03f, 0.46f), bottom: true);
                    Stock(k, 2.9f, 0.44f, y, 0.42f, goods);
                }
                k.Pop();
            }
            for (int end = -1; end <= 1; end += 2) // end caps with a poster
            {
                k.Push(new Vector3(end * 1.52f, 0f, 0f), end * -90f);
                k.Board(SignArt.PosterMaterial, new Vector3(0f, 0.85f, -0.01f), 0.5f, 1f, SignArt.Poster(s_Stock + end));
                k.Pop();
            }
        });

        /// <summary>Glass door drinks cooler with lit shelves of cans and bottles.</summary>
        static Piece Cooler() => new Piece(1.6f, 0.75f, k =>
        {
            k.Box(M.WhitePaint, new Vector3(0f, 0f, 0.05f), new Vector3(1.6f, 2.1f, 0.65f));
            for (int i = 0; i < 5; i++)
            {
                float y = 0.12f + i * 0.38f;
                k.Box(M.Steel, new Vector3(0f, y - 0.02f, -0.26f), new Vector3(1.5f, 0.02f, 0.5f), bottom: true);
                k.Push(new Vector3(0f, 0f, -0.26f));
                Stock(k, 1.48f, 0.48f, y, 0.34f, new[] { 0, 1, 1 });
                k.Pop();
            }
            k.Box(M.Plain("M_B_CoolerLight", new Color(0.85f, 0.95f, 1f), 0.6f), new Vector3(0f, 2.02f, -0.3f), new Vector3(1.5f, 0.04f, 0.06f));
            k.Box(M.Glass, new Vector3(0f, 0.05f, -0.52f), new Vector3(1.56f, 2f, 0.02f));
            k.Box(M.DarkTrim, new Vector3(0f, 0.05f, -0.525f), new Vector3(0.03f, 2f, 0.03f));
            k.Board(SignArt.SignMaterial, new Vector3(0f, 2.22f, -0.53f), 1.5f, 0.19f, SignArt.Board("FRESH MARKET"));
        });

        /// <summary>Clothes rail with a row of hanging garments in shop colours.</summary>
        static Piece ClothesRail() => new Piece(1.8f, 0.7f, k =>
        {
            foreach (float x in new[] { -0.85f, 0.85f })
            {
                k.Cylinder(M.Steel, new Vector3(x, 0f, 0f), 0.02f, 1.55f, 6);
                k.Box(M.Steel, new Vector3(x, 0f, 0f), new Vector3(0.06f, 0.03f, 0.6f));
            }
            k.Box(M.Steel, new Vector3(0f, 1.52f, 0f), new Vector3(1.72f, 0.025f, 0.025f));
            int start = ++s_Stock * 5;
            for (int i = 0; i < 12; i++)
            {
                Rect colour = SignArt.Patch(i % 8, start + i / 3);
                float x = -0.75f + i * 0.135f;
                k.Box(M.DarkTrim, new Vector3(x, 1.4f, 0f), new Vector3(0.01f, 0.12f, 0.4f));
                k.ProductBox(colour, new Vector3(x, 0.62f + (i % 3) * 0.05f, 0f), new Vector3(0.05f, 0.78f - (i % 3) * 0.05f, 0.48f));
            }
        });

        /// <summary>Dressed mannequin on a stand.</summary>
        static Piece Mannequin() => new Piece(0.6f, 0.6f, k =>
        {
            k.Cylinder(M.DarkTrim, Vector3.zero, 0.22f, 0.03f, 12);
            k.Cylinder(M.Steel, Vector3.zero, 0.02f, 0.95f, 6);
            Rect top = SignArt.Patch(++s_Stock % 8, s_Stock), bottom = SignArt.Patch((s_Stock + 3) % 8, s_Stock + 1);
            k.ProductCylinder(bottom, new Vector3(0f, 0.75f, 0f), 0.15f, 0.35f, 0.17f, 10);
            k.ProductCylinder(top, new Vector3(0f, 1.1f, 0f), 0.17f, 0.45f, 0.2f, 10);
            k.Cylinder(M.WhitePaint, new Vector3(0f, 1.55f, 0f), 0.05f, 0.08f, 8);
            k.Dome(M.WhitePaint, new Vector3(0f, 1.63f, 0f), 0.1f, 0.24f, 10);
        });

        /// <summary>Table with stacks of folded clothes.</summary>
        static Piece FoldedTable() => new Piece(1.6f, 0.9f, k =>
        {
            k.Box(M.Wood, new Vector3(0f, 0.72f, 0f), new Vector3(1.6f, 0.05f, 0.9f));
            Legs(k, 1.6f, 0.9f, 0.72f, M.DarkTrim);
            int start = ++s_Stock * 3;
            for (int i = 0; i < 6; i++)
                for (int j = 0; j < 3 + i % 3; j++)
                    k.ProductBox(SignArt.Patch((start + i) % 8, start + i), new Vector3(-0.6f + (i % 3) * 0.6f, 0.77f + j * 0.055f, i < 3 ? -0.2f : 0.2f), new Vector3(0.4f, 0.05f, 0.32f));
        });

        /// <summary>Electronics wall: two levels of TVs and stocked boxes below.</summary>
        static Piece TvWall()
        {
            Vector3 tv = InteriorProps.Size("Television_01");
            return new Piece(2.4f, Mathf.Max(0.5f, tv.z + 0.1f), k =>
            {
                k.Box(M.DarkTrim, new Vector3(0f, 0f, 0.2f), new Vector3(2.4f, 2.2f, 0.06f));
                k.Box(M.WhitePaint, new Vector3(0f, 0.08f, 0f), new Vector3(2.4f, 0.03f, 0.46f), bottom: true);
                Stock(k, 2.3f, 0.44f, 0.11f, 0.3f, new[] { 7 });
                foreach (float y in new[] { 0.6f, 1.3f })
                {
                    k.Box(M.WhitePaint, new Vector3(0f, y - 0.03f, 0f), new Vector3(2.4f, 0.03f, 0.46f), bottom: true);
                    for (int i = -1; i <= 1; i++) k.Prop("Television_01", new Vector3(i * 0.78f, y, 0f));
                }
            });
        }

        /// <summary>Display table with laptops and boxed gadgets.</summary>
        static Piece LaptopTable() => new Piece(1.8f, 1f, k =>
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(1.8f, 0.9f, 1f));
            for (int i = -1; i <= 1; i++) k.Prop("classic_laptop", new Vector3(i * 0.55f, 0.9f, 0.1f));
            k.Push(new Vector3(0f, 0.9f, -0.3f));
            Stock(k, 1.7f, 0.3f, 0f, 0.18f, new[] { 7 });
            k.Pop();
        });

        /// <summary>Glass display counter with boxed phones inside.</summary>
        static Piece PhoneCounter() => new Piece(2.2f, 0.7f, k =>
        {
            k.Box(M.DarkTrim, Vector3.zero, new Vector3(2.2f, 0.45f, 0.7f));
            k.Box(M.WhitePaint, new Vector3(0f, 0.45f, 0f), new Vector3(2.1f, 0.02f, 0.6f));
            for (int i = 0; i < 8; i++)
                k.ProductBox(SignArt.Product(7, ++s_Stock), new Vector3(-0.9f + i * 0.26f, 0.47f, 0f), new Vector3(0.16f, 0.03f, 0.24f));
            k.Box(M.Glass, new Vector3(0f, 0.47f, 0f), new Vector3(2.16f, 0.5f, 0.66f));
            k.Box(M.Wood, new Vector3(0f, 0.97f, 0f), new Vector3(2.2f, 0.04f, 0.7f));
            k.Prop("CashRegister_01", new Vector3(0.75f, 1.01f, 0.1f));
        });

        /// <summary>Back bar: shelves of bottles behind the counter.</summary>
        static Piece BackBar() => new Piece(2.4f, 0.4f, k =>
        {
            k.Box(M.Wood, new Vector3(0f, 0f, 0.05f), new Vector3(2.4f, 0.9f, 0.4f));
            k.Box(M.DarkTrim, new Vector3(0f, 0.9f, 0.18f), new Vector3(2.4f, 1.4f, 0.04f));
            foreach (float y in new[] { 0.92f, 1.4f, 1.85f })
            {
                k.Box(M.Glass, new Vector3(0f, y - 0.02f, 0f), new Vector3(2.3f, 0.02f, 0.3f), bottom: true);
                Stock(k, 2.25f, 0.3f, y, 0.36f, new[] { 1, 1, 0 });
            }
        });

        static Piece[] ShopWall() => ShopStyle switch
        {
            SignArt.Style.Fashion => new[] { ClothesRail(), Mannequin(), ClothesRail(), Model("ornate_mirror_01"), ClothesRail(), Mannequin(), Counter() },
            SignArt.Style.Electronics => new[] { TvWall(), StockedShelf(), PhoneCounter(), TvWall(), StockedShelf(), Extinguisher() },
            SignArt.Style.Pharmacy => new[] { StockedShelf(), StockedShelf(), Counter(), StockedShelf(), Cooler(), Extinguisher() },
            _ => new[] { StockedShelf(), StockedShelf(), Cooler(), Counter(), Cooler(), StockedShelf(), TrashCan(), Extinguisher() },
        };

        static Piece ShopCentre(out Vector2 spacing)
        {
            switch (ShopStyle)
            {
                case SignArt.Style.Fashion: spacing = new Vector2(3.2f, 2.6f); return ++s_Stock % 2 == 0 ? FoldedTable() : ClothesRail();
                case SignArt.Style.Electronics: spacing = new Vector2(3.4f, 2.8f); return LaptopTable();
                default: spacing = new Vector2(4.4f, 3.4f); return StockedGondola();
            }
        }

        // ── Homes ────────────────────────────────────────────────────────────────

        /// <summary>Low TV cabinet with a TV, a vase and a lamp.</summary>
        static Piece TvUnit() => new Piece(1.9f, 0.5f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(1.9f, 0.5f, 0.45f));
            k.Box(M.DarkTrim, new Vector3(0f, 0.12f, -0.226f), new Vector3(1.7f, 0.26f, 0.01f));
            k.Prop("Television_01", new Vector3(0f, 0.5f, 0.02f));
            k.Prop("ceramic_vase_02", new Vector3(-0.75f, 0.5f, 0f));
            k.Prop("book_encyclopedia_set_01", new Vector3(0.72f, 0.5f, 0f));
        });

        /// <summary>Standing lamp with a fabric shade.</summary>
        static Piece FloorLamp() => new Piece(0.5f, 0.5f, k =>
        {
            k.Cylinder(M.DarkTrim, Vector3.zero, 0.16f, 0.03f, 10);
            k.Cylinder(M.Steel, Vector3.zero, 0.015f, 1.45f, 6);
            k.Cylinder(M.WhiteCanvas, new Vector3(0f, 1.35f, 0f), 0.22f, 0.3f, 14, 0.14f);
        });

        static Piece Toilet() => new Piece(0.5f, 0.75f, k =>
        {
            k.Box(M.WhitePaint, new Vector3(0f, 0f, 0.27f), new Vector3(0.42f, 0.8f, 0.2f));
            k.Lathe(M.WhitePaint, new Vector3(0f, 0f, -0.05f), new[] { new Vector2(0.14f, 0f), new Vector2(0.2f, 0.38f), new Vector2(0.18f, 0.42f) }, 14);
            k.Cylinder(M.Plain("M_B_Seat", new Color(0.97f, 0.97f, 0.96f), 0.6f), new Vector3(0f, 0.42f, -0.05f), 0.2f, 0.025f, 14);
        });

        static Piece Vanity() => new Piece(1f, 0.55f, k =>
        {
            k.Box(M.Wood, Vector3.zero, new Vector3(1f, 0.82f, 0.5f));
            k.Box(M.WhitePaint, new Vector3(0f, 0.82f, 0f), new Vector3(1.02f, 0.05f, 0.52f));
            k.Lathe(M.WhitePaint, new Vector3(0f, 0.87f, 0f), new[] { new Vector2(0.06f, -0.12f), new Vector2(0.2f, 0f), new Vector2(0.22f, 0.05f) }, 14, false);
            k.Cylinder(M.Steel, new Vector3(0f, 0.87f, 0.17f), 0.015f, 0.22f, 6);
            k.Box(M.Glass, new Vector3(0f, 1.1f, 0.24f), new Vector3(0.8f, 0.9f, 0.02f));
            k.Box(M.Fabric(new Color(0.3f, 0.55f, 0.65f)), new Vector3(0.62f, 0.9f, 0.2f), new Vector3(0.08f, 0.5f, 0.3f));
        });

        static Piece Shower() => new Piece(1f, 1f, k =>
        {
            k.Box(M.WhitePaint, Vector3.zero, new Vector3(1f, 0.08f, 1f));
            k.Box(M.Glass, new Vector3(0f, 0.08f, -0.49f), new Vector3(1f, 2f, 0.02f));
            k.Box(M.Glass, new Vector3(-0.49f, 0.08f, 0f), new Vector3(0.02f, 2f, 1f));
            k.Cylinder(M.Steel, new Vector3(0.3f, 0.08f, 0.45f), 0.015f, 1.9f, 6);
            k.Cylinder(M.Steel, new Vector3(0.3f, 1.98f, 0.35f), 0.09f, 0.03f, 10);
        });

        static Piece[] Bathroom() => new[] { Shower(), Toilet(), Vanity(), Plant(0) };

        // ── Light switches ───────────────────────────────────────────────────────

        /// <summary>One switch per room: by the front door (ground floor) or on the side wall, and inside each back room's doorway.</summary>
        static void Switches(BuildingKit kit, Interior interior, int floor, float y, Rect front, Partitioned? layout)
        {
            float top = interior.CeilingY(floor);
            (Vector3, float) Lamp(Rect a) => (new Vector3(a.center.x, top - 0.45f, a.center.y), Mathf.Max(a.width, a.height) * 0.75f + 1.5f);
            if (floor == 0)
                kit.LightSwitch(new Vector3(Mathf.Min(interior.DoorX + 1.15f, interior.Room.xMax - 0.3f), y + 1.2f, interior.Room.yMin + 0.012f), 180f, new[] { Lamp(front) });
            else
                kit.LightSwitch(new Vector3(interior.Room.xMin + 0.012f, y + 1.2f, interior.Room.yMin + 1.2f), -90f, new[] { Lamp(front) });
            if (layout == null) return;
            Partitioned l = layout.Value;
            for (int i = 0; i < l.Cells.Count && i < l.Doorways.Count; i++)
            {
                Rect cell = l.Cells[i];
                float x = Mathf.Min(l.Doorways[i].x + 0.85f, cell.xMax - 0.2f);
                kit.LightSwitch(new Vector3(x, y + 1.2f, cell.yMin + 0.012f), 180f, new[] { Lamp(cell) });
            }
        }
    }
}
