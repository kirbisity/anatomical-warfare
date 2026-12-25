// How a people sits a horse (Unity's own: the web sat every rider in one seat). A rider's foot is where his stirrup hangs, and his knee bends by how short the leather is; standing up in the
// stirrups opens it again. Which people sat how is data: tables/horses.json RIDER_SEAT.
//
// Sources.
// - Long: the man-at-arms' seat "a la brida", long stirrups, the legs straight and thrust forward, against the light horseman's "a la gineta", short stirrups and bent legs (labibliotheque
//   mondialeducheval.org on Dom Duarte's treatise; a Spanish scholar doubts the two were kept so apart by the 1560s).
// - Short: the Mongols of the 1230s at a gallop stand and do not sit, most of the weight in the feet and little in the thighs (Heida shilue, Peng Daya and Xu Ting: the text at zh.wikisource). Eastern horse
//   archers shortened the leathers to stand and shoot (Comitatus, re-enactors). The angle is a judgement: no picture was read for the steppe itself.
// - Ming, about 105: "Departure Herald" (National Palace Museum, Taipei: the guard on horseback) and the late Ming copy of the "Xing jun tu" (National Museum of China): the boots hang at the belly's line.
// - Manchu, about 85, the foot well forward: "The Qianlong Emperor in Ceremonial Armour on Horseback" (Palace Museum, Beijing, 1739 or 1758, attributed to Castiglione): one man, sitting for his portrait.
// - Ottoman, about 112: the raiders in the battle of Mohacs, Suleymanname (Topkapi Palace, 1558).
//   (All read by eye off the pictures on Wikimedia Commons, 24 December 2026, from the hip, a boot's sole and the horse's height, the knee being under the skirts: 15 degrees either way at the best.)
// - Japanese: the open stirrup carries the whole foot, and the archer rides with his weight in it, hips a sheet of paper off the saddle (tachisukashi: Japan Equestrian Archery Association). Angle: a judgement.
// - Hung: no stirrups (RIDER_ERA). The leg hangs from a clasping thigh: no source for the angle.
// - For scale: riders measured today sit with the knee at 107 to 118 degrees, show jumpers' stirrups are set for 90 (kinematic studies). How far each rises at a gallop: judgements.
using Hacs.Sim.Engine;
using Hacs.Sim.Foundation;

namespace Hacs.Sim
{
    /// <summary>One way of sitting a horse (tables/horses.json RIDER_SEAT seats).</summary>
    public sealed class RiderSeat
    {
        /// <summary>The angle of his knee sitting still (rad, pi straight), his foot's before his hip (rad), and how far he rises at a gallop (m).</summary>
        public readonly double Knee, Ahead, Rise;

        internal RiderSeat(DataNode n)
        {
            Knee = n["knee"].Number() * System.Math.PI / 180;
            Ahead = n["ahead"].Number() * System.Math.PI / 180;
            Rise = n["rise"].Number();
        }
    }

    /// <summary>Which people sit how (immutable after Load).</summary>
    public sealed class RiderSeats
    {
        private readonly OrderedMap<string, RiderSeat> _kits = new OrderedMap<string, RiderSeat>(true), _factions = new OrderedMap<string, RiderSeat>(true);

        internal RiderSeats(DataNode n)
        {
            var seats = new OrderedMap<string, RiderSeat>(true);
            foreach (var each in n["seats"].Members) seats[each.Key] = new RiderSeat(each.Value); // js-for-of
            foreach (var each in n["factions"].Members) _factions[each.Key] = seats[each.Value.Text()]; // js-for-of
            foreach (var each in n["kits"].Members) _kits[each.Key] = seats[each.Value.Text()]; // js-for-of
        }

        /// <summary>His kit's seat, else his people's; null: neither says.</summary>
        public RiderSeat Of(string kind, string faction) =>
            kind != null && _kits.TryGetValue(kind, out RiderSeat own) ? own : faction != null && _factions.TryGetValue(faction, out RiderSeat theirs) ? theirs : null;
    }
}
