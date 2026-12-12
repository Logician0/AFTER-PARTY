namespace Game.World
{
    /// <summary>Biomes of the tropical island (Owner environment sheets, DECISIONS D-123).</summary>
    public enum Biome : byte
    {
        Ocean,
        Beach,     // white sand at the water
        Jungle,    // dense palms, canopy trees, ferns
        Grassland, // open grassy hills with lone palms
        Highland,  // rainforest on the central mountain
        Peak,      // bare rock near the summit and radio tower
        Farmland,  // the rural farm district in the east
        Mangrove,  // low wet ground in the south east
        Frost,     // foot of the snow mountain: frosted grass, firs, snow patches (D-154)
        Snow,      // lasting snow on the mountain
    }
}
