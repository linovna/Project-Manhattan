using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class LetterApplication
    {
        public int countdown;

        public string letterText;

        public string letterTitle;

        public LetterDef letterType;

        public LetterDef LetterTypeOrDefault => letterType ?? LetterDefOf.NeutralEvent;
    }
}
