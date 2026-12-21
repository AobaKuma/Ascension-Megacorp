using System;
using HarmonyLib;
using Verse;

namespace PAF_FireSupport
{
    [StaticConstructorOnStartup]
    public static class USACIntegration
    {
        public static readonly bool IsUsacActive;

        static USACIntegration()
        {
            try
            {
                Type pageServicesType = AccessTools.TypeByName("USAC.InternalUI.Page_Services");
                if (pageServicesType != null)
                {
                    IsUsacActive = true;
                    USACPatchBootstrap.Apply(pageServicesType);
                }
                else
                {
                    IsUsacActive = false;
                }
            }
            catch (Exception ex)
            {
                IsUsacActive = false;
                Log.Warning($"[PAF Fire Support] Failed to initialize USAC Corporate Services integration: {ex}");
            }
        }
    }
}
