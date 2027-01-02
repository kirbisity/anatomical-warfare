using System.Collections.Generic;

namespace Hacs.Viewer
{
    public sealed partial class KitWearers
    {
        /// <summary>
        /// Men who wait for the owner, by name: they keep the gear they had, though their men have a kit. Nobody is taken off this list, and no general or leader is given another look, before the
        /// owner has seen a picture and said yes (KitWearersTests pins it). Ridefort: until his white cloak is made and shown.
        /// </summary>
        public static readonly HashSet<string> Waiting = new HashSet<string> { "Gérard de Ridefort" };

        /// <summary>The named generals who have a kit of their own, in every battle and outfit (the owner's yes of 1 January).</summary>
        public static readonly Dictionary<string, string> Named = new Dictionary<string, string>
        {
            { "Gonzalo Fernández de Córdoba", "GeneralCordoba" }, { "Louis d'Armagnac, Duke of Nemours", "GeneralNemours" }, { "Philippe Villiers de L'Isle-Adam", "GeneralVilliers" }, { "Francis I", "GeneralFrance" },
            { "Henry V", "GeneralEngland" }, { "Charles d'Albret", "GeneralAlbret" }, { "Jean de Beaumanoir", "GeneralBeaumanoir" }, { "Robert Bemborough", "GeneralBemborough" },
        };

        /// <summary>
        /// Whose headgear is the one on the owner's sheet whatever design the dice dealt him, by his card or his name: the design of his outfit whose hat or helmet that is. The Spaniards' 0 is the
        /// morion, 2 the cabasset; a helmet that comes with a kit needs no entry.
        /// </summary>
        public static readonly Dictionary<string, int> Headgear = new Dictionary<string, int>
        {
            { "hidalgo", 0 }, { "Charles de Lannoy", 0 }, { "Hernán Cortés", 0 }, { "Gonzalo de Sandoval", 0 }, { "Cristóbal de Olid", 0 }, { "Pedro de Alvarado", 0 }, { "Juan de Salamanca", 0 },
            { "Francisco Pizarro", 2 }, { "Hernando Pizarro", 2 }, { "Juan Pizarro", 2 }, { "Gonzalo Pizarro", 2 }, { "Hernando de Soto", 2 }, { "Sebastián de Benalcázar", 2 },
            { "Pedro Pizarro", 0 }, { "Pedro de Candia", 0 },
        };

        /// <summary>Whose outfit wears a kit, and in which fights , to the kit's name.</summary>
        public static readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            // (the elite's three cloths; his other designs are scale and lamellar)
            { "mingElite/0", "MingOfficer" },
            { "mingElite/1", "MingOfficer" },
            { "mingElite/2", "MingOfficer" },
            // (the tiers under him, and the Qing's: the same parts, KitRecipes; owner 12-25)
            { "mingGarrison/0", "MingGarrison" }, { "mingGarrison/1", "MingGarrison" }, { "mingGarrison/2", "MingGarrison" }, { "mingGarrison/3", "MingGarrison" }, { "mingGarrison/4", "MingGarrison" },
            { "mingBrigandine/0", "MingBrigandine" }, { "mingBrigandine/1", "MingMusketeer" }, { "mingBrigandine/2", "MingBrigandineOchre" }, { "mingBrigandine/3", "MingLamellar" }, { "mingBrigandine/4", "MingLamellar" },
            { "mingEliteInfantry/0", "MingEliteFoot" }, { "mingEliteInfantry/1", "MingEliteFoot" }, { "mingEliteInfantry/2", "MingEliteFoot" }, { "mingEliteInfantry/3", "MingEliteFoot" },
            // (5 to 8: before 1750; the men of 1841, 0 to 3, in their cloth jackets, and the brave, have no kit)
            { "greenStandard/5", "GreenStandard" }, { "greenStandard/6", "GreenStandard" }, { "greenStandard/7", "GreenStandard" }, { "greenStandard/8", "GreenStandard" },
            { "bannerArmour/0", "BannerArmour" }, { "bannerArmour/1", "BannerArmour" }, { "bannerArmour/2", "BannerArmour" }, { "bannerArmour/3", "BannerArmour" },
            { "bannerArmour/4", "BannerArmour" }, { "bannerArmour/5", "BannerArmour" }, { "bannerArmour/6", "BannerArmour" }, { "bannerArmour/7", "BannerArmour" },
            { "bayara/0", "Bayara" }, { "bayara/1", "Bayara" }, { "bayara/2", "Bayara" }, { "bayara/3", "Bayara" },
            // (the European foot, the same way: KitRecipes.Euro. The Order's men, footman 5 and archer 4, are the owner's own and stay as they are)
            { "footman/0", "FootBrigandine" }, { "footman/1", "FootBrigandineSallet" }, { "footman/2", "FootMail" }, { "footman/3", "FootBreastplate" }, { "footman/4", "FootBrigandine" },
            { "footman/6", "Foot1200" }, { "footman/7", "Foot1200" }, { "footman/8", "Foot1200" }, { "footman/9", "JackPuffed" }, { "footman/10", "JackMail" },
            { "archer/0", "Jack" }, { "archer/1", "JackBare" }, { "archer/2", "Jack" }, { "archer/3", "JackSallet" }, { "archer/5", "Jack" }, { "levy/0", "Jack" }, { "levy/1", "JackCape" },
            // (the brothers of the orders; the landsknechts and the Spaniards of 1503 to 1536, in their own hats and helmets; the Dutch of the next century and the jousters keep what they wore)
            { "templar/0", "BrotherKnight" }, { "templar/1", "Brother" }, { "templar/2", "BrotherPale" }, { "templar/3", "BrotherPlain" },
            { "landsknecht/0", "Landsknecht" }, { "landsknecht/1", "Landsknecht" }, { "landsknecht/2", "Landsknecht" },
            { "conquistadorPlate/0", "Conquistador" }, { "conquistadorPlate/1", "Conquistador" }, { "conquistadorPlate/2", "Conquistador" }, { "conquistadorPlate/4", "Conquistador" },
            { "conquistadorQuilted/0", "Escaupil" }, { "conquistadorQuilted/1", "Escaupil" }, { "conquistadorQuilted/2", "Escaupil" }, { "conquistadorQuilted/4", "Escaupil" },
            { "conquistadorPlate/*@hidalgo", "Conquistador" },
            { "joan/0", "KnightMaid" },
            // (the noble knight of about 1480, remade 12-25, wherever he is dealt; the white harness of 1415 and the covered breast. KnightGothic, his first make, is worn by nobody now)
            { "knight/0", "KnightHarness" }, { "knight/2", "KnightHarness" }, { "knight/3", "KnightArmet" }, { "knight/1", "KnightWhite" }, { "knight/4", "KnightWhite" }, { "knight/12", "KnightHarness" }, { "knight/13", "KnightHarness" }, { "knight/14", "KnightHarness" }, { "knight/10", "KnightWhite" }, { "knight/11", "KnightCovered" },
            { "knight/15", "KnightCovered-helmet.k00.visor-helmet.k00.plume" }, { "knight/16", "KnightCovered-helmet.k00.visor-helmet.k00.plume" }, { "knight/17", "KnightCovered-helmet.k00.visor-helmet.k00.plume" },
            // (the harness of about 1400, wherever it is worn: bare, and under the jupon, whose sleeves cover the shoulder plates whole and whose skirt the mail's)
            { "knight/8", "KnightBascinet-surcoat-belt-dagger" },
            { "knight/9", "KnightBascinet-lShoulder-rShoulder-mail.skirt" },
            // (the pointed kabuto and black dou of about 1590 to 1600: the One-Eyed Dragon on his cards, and his outfit in the battles of those years)
            // (Ewan Mill of Dunnottar, 1652: short jacket, breeches gathered at the knee, the shirt's collar over it, bare shins and feet; Tools~ scotsline/fisher.py)
            { "scotsFolk/10", "ScotsFisher" },
            // (The Last Night: its big men all in black under buffalo horns and a snarling mask; the father and the daughter, each kit made on that one's own starved body)
            { "samuraiTosei/9", "NightPatrol" },
            { "joseonCivilian/0", "FugitiveFather" }, { "joseonCivilian/1", "FugitiveDaughter" },
            { "samuraiTosei/*@tosei", "SamuraiTosei" },
            { "samuraiTosei/*@duel-sengoku", "SamuraiTosei" },
            // (the other samurai of those battles, KitRecipes.Japan; his duel cards wear what they wore)
            { "samuraiTosei/0@nagashino", "SamuraiSuji" }, { "samuraiTosei/3@nagashino", "SamuraiZunari" }, { "samuraiTosei/4@nagashino", "SamuraiAntlers" },
            { "samuraiTosei/1@nagashino", "SamuraiZunari-helmet.crest.sun" }, { "samuraiTosei/2@nagashino", "SamuraiSuji" },
            // (the one samurai of a wokou band, 1554 and 1561, without his helmet: BareHeaded; the pointed bowl's harness is of his grandsons' time)
            { "samuraiTosei/0@wokou", "SamuraiSuji" }, { "samuraiTosei/1@wokou", "SamuraiZunari" }, { "samuraiTosei/2@wokou", "SamuraiSuji" }, { "samuraiTosei/3@wokou", "SamuraiZunari" }, { "samuraiTosei/4@wokou", "SamuraiSuji" },
            { "samuraiTosei/0@qiJiguang", "SamuraiSuji" }, { "samuraiTosei/1@qiJiguang", "SamuraiZunari" }, { "samuraiTosei/2@qiJiguang", "SamuraiSuji" }, { "samuraiTosei/3@qiJiguang", "SamuraiZunari" }, { "samuraiTosei/4@qiJiguang", "SamuraiSuji" },
            // (in every other battle, made by the player or by chance, as at Sekigahara and in Korea: russet under the pointed bowl, which has no crest)
            { "samuraiTosei/0", "SamuraiSuji" }, { "samuraiTosei/1", "SamuraiTosei-helmet.crest" }, { "samuraiTosei/2", "SamuraiTosei" }, { "samuraiTosei/3", "SamuraiZunari" }, { "samuraiTosei/4", "SamuraiAntlers" },
            // (the great armour, for the cards known by it: in whichever design and colours the dice of the bout or the army give them)
            { "samurai/*@oyoroi", "GreatArmour" }, { "samurai/*@naginata", "GreatArmour" }, { "samurai/*@archer", "GreatArmourSun" }, { "oyoroi/*@tametomo", "GreatArcher" }, { "samuraiTosei/*@odachi", "OdachiChampion" }, { "samuraiTosei/*@nanban", "ChristianDaimyo" }, { "samuraiTosei/5", "SamuraiOni" }, { "sohei/0", "WarriorMonk" }, { "sohei/1", "WarriorMonk" }, { "sohei/2", "WarriorMonk" },
            // (the raiders in a do-maru)
            { "wokouArmoured/0", "RaiderMaru" }, { "wokouArmoured/1", "RaiderMaruSode" }, { "wokouArmoured/2", "RaiderMaruHat" }, { "wokouArmoured/3", "RaiderMaruSode" },
            // (the ashigaru, the same way as the rest of the foot: KitRecipes.Japan; what hangs on him by the weapon he has, KitRecipes.Armed)
            { "ashigaru/0", "AshigaruSpear" }, { "ashigaru/1", "AshigaruSpear" }, { "ashigaru/2", "AshigaruSpear" }, { "ashigaru/3", "AshigaruSpear" }, { "ashigaru/4", "AshigaruSpear" },
            { "ashigaru/5", "AshigaruBare" }, { "ashigaru/6", "AshigaruBare" },
        };
    }
}
