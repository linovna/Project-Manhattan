using RimWorld;
using Verse;

namespace ProjectManhattan
{
    public class IncidentWorker_RadioactiveLeak : IncidentWorker
    {
        protected override bool CanFireNowSub(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            return RadioactiveLeakIncidentUtility.HasRadioactiveBuilding(map)
                && RadioactiveLeakIncidentUtility.HasPotentialVictim(map);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            return RadioactiveLeakIncidentUtility.TriggerRadioactiveIncident((Map)parms.target);
        }
    }
}
