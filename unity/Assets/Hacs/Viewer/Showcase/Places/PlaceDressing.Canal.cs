namespace Hacs.Viewer.Showcase.Places
{
    /// <summary>The canal town's part that is a battle card's own (12-22: the one Jiangnan town, PlaceAlias): the trench Qi Jiguang's men dug across its square.</summary>
    public sealed partial class PlaceDressing
    {
        /// <summary>Where a card's ditch may be drawn on the canal town's square (Unity z): from the near row's house fronts to the canal's quay.</summary>
        public static (double near, double far) CanalSquare(double halfZ) => (-(halfZ + 7) - 0.4, halfZ + PlaceDress.Keep + PlaceDress.For("canaltown").SeaFrom - 0.9);

        private void Trench()
        {
            (double near, double far) = CanalSquare(_hz);
            foreach (PlaceTrench trench in PlaceTrench.Of(PlaceLookApplier.Level, near, far))
            {
                var mesh = new TownMesh();
                trench.Lay(mesh);
                Kit.Lay("trench", mesh, low: true);
            }
        }
    }
}
