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
            return RadioactiveLeakIncidentUtility.HasRadioactiveBuilding((Map)parms.target);
        }

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (!RadioactiveLeakIncidentUtility.HasRadioactiveBuilding(map))
            {
                Log.Warning("PM_IncidentWorker_RadioactiveLeak: No radioactive building found, radioactive leak incident could not be triggered.");
                return false;
            }

            bool incidentTriggered = RadioactiveLeakIncidentUtility.TriggerRadioactiveIncident(map);
            if (!incidentTriggered)
            {
                Log.Warning("PM_IncidentWorker_RadioactiveLeak: Incident could not be triggered, no valid pawn found.");
                return false;
            }

            return true;
        }
    }
}