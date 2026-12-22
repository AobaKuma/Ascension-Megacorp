using PlayerAbilityFramework;

namespace PAF_FireSupport
{
    public class PlayerResourceWorker_FireSupport : PlayerResourceWorker
    {
        public override float GetMaxValue()
        {
            if (USACIntegration.IsUsacActive)
            {
                var sub = GameComponent_PAFFireSupportSub.Instance;
                if (sub != null)
                {
                    return sub.GetMaxFSP();
                }
            }
            return base.GetMaxValue();
        }

        public override float GetRegenerationPerDay()
        {
            if (USACIntegration.IsUsacActive)
            {
                var sub = GameComponent_PAFFireSupportSub.Instance;
                if (sub != null)
                {
                    return sub.GetRegenPerDay();
                }
            }
            return base.GetRegenerationPerDay();
        }
    }
}
