using System.Linq;
using Verse;
using RimWorld;

namespace ProjectManhattan
{
    public class IncidentWorker_RadioactiveLeak : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            return RadioactiveLeakIncidentUtility.HasRadioactiveBuilding(map) &&
                   map.mapPawns.AllPawnsSpawned.Any(p => p.RaceProps.Humanlike && !p.Dead);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            return RadioactiveLeakIncidentUtility.TriggerRadioactiveIncident((Map)parms.target);
        }
    }
}