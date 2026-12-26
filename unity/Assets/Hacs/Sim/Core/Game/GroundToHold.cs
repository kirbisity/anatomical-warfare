namespace Hacs.Game
{
    /// <summary>
    /// Unity's own: the battles in which one side had ground to hold and the other came to take it, by the level's key. Where such a battle comes to a standstill with men
    /// of that side still fighting, the attack has died away and the field is theirs, whatever the count (BattleEnd.HoldsTheField). A fact of the battle, not of how the men
    /// are drilled: a side that stood because it was surrounded held nothing (Carrhae's square, the Franks at Hattin, the Hungarian camp at Mohi, the British company at
    /// Sanyuanli), and there the heads decide as anywhere.
    /// </summary>
    public static class GroundToHold
    {
        public static string Of(string level)
        {
            switch (level)
            {
                case "agincourt": return "blue";  // The English behind their stakes across the narrow of the field; the French came over the plough to break them.
                case "cerignola": return "blue";  // Gonzalo's ditch and rampart on the vineyard slope; the French horse and the Swiss came at it.
                case "pavia": return "blue";      // The Imperial shot and pike drawn up in the park; Francis rode at them.
                case "nagashino": return "blue";  // Oda's guns behind the palisades beyond the Rengo stream; the Takeda horse charged it.
                case "shiroyama": return "blue";  // The Imperial army's lines round the hill; Saigo's last men came down on them.
                case "qiJiguang": return "blue";  // Qi's squads drawn up behind their earth wall in the town; the raiders came at them.
                case "canton": return "blue";     // The Qing in the forts above the city; the British line came up to storm them.
                case "malta": return "red";       // The Order's garrison on the walls of its fort; the Ottoman assault came at the breach.
                default: return null;
            }
        }
    }
}
