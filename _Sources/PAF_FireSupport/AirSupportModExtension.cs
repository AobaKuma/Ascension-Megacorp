using Fortified;
using Verse;

namespace PAF_FireSupport
{
    public class AirSupportModExtension : DefModExtension
    {
        public AirSupportDef airSupportDef;
        public bool requireCommsConsole = false;
        public bool disallowUnderground = true;
        public bool disallowThickRoof = true;
        public bool disallowFogged = true;
        public int silverCost = 0;
        public ResearchProjectDef requiredResearch;
        public string inboundMessage;
    }
}
