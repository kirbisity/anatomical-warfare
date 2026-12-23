namespace Hacs.Viewer
{
    /// <summary>
    /// Which parts of the men the viewer draws (lane 5, round 3: the per-system frame breakdown, FxBench's <c>-variants</c>): all on unless a bench turns one off to
    /// see what it costs. Bodies (the skins, hands and feet), the armoured leads' own skins, heads and hair, horses and their tack, the kit (weapons, helmets,
    /// shields, the figures' parts: InstanceBatch). The men are posed as before either way; only their draw calls are left out.
    /// </summary>
    public static class DrawParts
    {
        public static bool Bodies = true, Armour = true, Heads = true, Horses = true, Kit = true;
        /// <summary>The modelled armour kits (KitShelf).</summary>
        public static bool Kits = true;

        public static void All(bool on) { Bodies = Armour = Heads = Horses = Kit = Kits = on; }
    }
}
