using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace USAC
{
    // 门户合约参数，挂在 QuestScriptDef 上
    // 合约页显示任务 Def 的 label 与 description，点数门槛沿用 rootMinPoints
    public class ModExtension_USACContract : DefModExtension
    {
        public Type workerClass = typeof(USACContractWorker);

        public IntRange goodwill = new IntRange(6, 10);

        // 合约页抽选权重，与说书人的 rootSelectionWeight 无关
        public float selectionWeight = 1f;

        // 只在敌对时出现，完成后恢复中立
        public bool restoresRelations;

        // 同一批可重复出现，用来补足数量
        public bool repeatable;

        // 期限（天），沿用原任务期限时不填
        public IntRange durationDays;

        // 供应合约：一张债券对应的物品价值
        public float valuePerBond = 850f;
        public bool givesBonds = true;
        public List<USACSupplyOption> supplies = new List<USACSupplyOption>();

        // 采矿授权
        public float mineralShare;
        public List<USACContractAttack> attacks = new List<USACContractAttack>();

        [Unsaved(false)]
        public QuestScriptDef quest;

        [Unsaved(false)]
        private USACContractWorker workerInt;

        public USACContractWorker Worker
        {
            get
            {
                if (workerInt == null)
                {
                    workerInt = (USACContractWorker)Activator.CreateInstance(workerClass);
                    workerInt.contract = this;
                }
                return workerInt;
            }
        }

        public static IEnumerable<ModExtension_USACContract> All => DefDatabase<QuestScriptDef>.AllDefsListForReading
            .Select(d => d.GetModExtension<ModExtension_USACContract>())
            .Where(c => c != null);

        public override void ResolveReferences(Def parentDef)
        {
            base.ResolveReferences(parentDef);
            quest = parentDef as QuestScriptDef;
            if (quest == null)
            {
                Log.Error($"[USAC] ModExtension_USACContract on {parentDef.defName} only works on QuestScriptDef.");
                return;
            }
            // TestRun 时取不到所属任务，先把参数交给节点
            if (quest.root is QuestNode_USAC_Contract node) node.contract = this;
        }
    }

    // 供应合约可能要求的物品
    public class USACSupplyOption
    {
        public ThingDef thingDef;
        public float weight = 1f;
        public float minPoints;
    }

    // 采矿授权期间的袭击，时间为期限的比例
    public class USACContractAttack
    {
        public float atFraction = 0.5f;
        public float pointsFactor = 0.5f;
    }
}
