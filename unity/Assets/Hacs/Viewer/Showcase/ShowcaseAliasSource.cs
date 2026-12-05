using System.Collections.Generic;

namespace Hacs.Viewer.Showcase
{
    /// <summary>
    /// A recorded fight shown under another fight's key (slice F1). The helmets, crests and scabbards are baked per fight and man ("duel/0": unity/Tools~/helmetbake.mjs);
    /// the flagship's replay, duel-field, is the duel's same two men on the field, and has no bake of its own yet, so it is shown under the key "duel" and its men wear
    /// the duel's men's pieces (fitted to their own heads, knocked off at their own fight's frames). Everything else is the recording's own, read through.
    /// </summary>
    public sealed class ShowcaseAliasSource : IFrameSource
    {
        private readonly IFrameSource _source;
        private readonly string _key;

        public ShowcaseAliasSource(IFrameSource source, string key)
        {
            _source = source;
            _key = key;
        }

        /// <summary>The recording read through.</summary>
        public IFrameSource Inner => _source;

        public string Title => _source.Title;
        public string Key => _key;
        public int FrameCount => _source.FrameCount;
        public bool Live => _source.Live;
        public int FighterCount => _source.FighterCount;
        public float FrameSeconds => _source.FrameSeconds;
        public ArenaInfo Arena => _source.Arena;
        public FighterInfo Fighter(int index) => _source.Fighter(index);
        public IReadOnlyList<WeaponInfo> Weapons => _source.Weapons;
        public IReadOnlyList<FightEvent> Events => _source.Events;
        public bool HasArms => _source.HasArms;
        public bool HasExprFor(int fighter) => _source.HasExprFor(fighter);
        public bool ReadExpr(int frame, int fighter, FaceExprFrame into) => _source.ReadExpr(frame, fighter, into);
        public IReadOnlyList<ShieldInfo> Shields => _source.Shields;
        public FrameBuffer CreateBuffer() => _source.CreateBuffer();
        public void ReadFrame(int frame, FrameBuffer into) => _source.ReadFrame(frame, into);
    }
}
