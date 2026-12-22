using System.Collections.Generic;
using Fortified;
using UnityEngine;
using Verse;

namespace USAC
{
    // 火力支援合约可呼叫的一种打击
    public class USACFireMissionDef : Def
    {
        public AirSupportDef airSupport;
        // 每次呼叫消耗的火力点数
        public int cost;
        public int displayOrder;
        public string iconPath;

        private Texture2D icon;

        public Texture2D Icon => icon ??= ContentFinder<Texture2D>.Get(iconPath);

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors()) yield return error;
            if (airSupport == null) yield return "airSupport is null";
            if (cost <= 0) yield return "cost must be positive";
            if (iconPath.NullOrEmpty()) yield return "iconPath is empty";
        }
    }
}
