using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace BigSmallCatfolk
{
    // Sphinx's riddle: every pawn (other than the caster) within the radius hears the riddle.
    // Stump chance per pawn = chancePerPoint x (caster wits - target wits), clamped to [minChance, maxChance],
    // where wits = Intellectual + Social skill level (0 for pawns without skills: animals, mechs).
    // Stumped pawns take Stun damage (20 = 10 s, the same as Big and Small's point-blank petrification).
    // Each pawn that solves it gives the caster one stack of solvedThought.
    // Radius = baseRadius x psychic sensitivity x body size, clamped to [minRadius, maxRadius].
    public class CompProperties_SphinxRiddle : CompProperties_AbilityEffect
    {
        public float baseRadius = 3f;
        public float minRadius = 1f;
        public float maxRadius = 20f;
        public float chancePerPoint = 0.1f;
        public float minChance = 0.01f;
        public float maxChance = 0.99f;
        public float stunAmount = 20f;
        public ThoughtDef solvedThought;

        public CompProperties_SphinxRiddle()
        {
            compClass = typeof(CompAbilityEffect_SphinxRiddle);
        }
    }

    public class CompAbilityEffect_SphinxRiddle : CompAbilityEffect
    {
        public new CompProperties_SphinxRiddle Props => (CompProperties_SphinxRiddle)props;

        public float Radius
        {
            get
            {
                Pawn caster = parent.pawn;
                float r = Props.baseRadius * caster.GetStatValue(StatDefOf.PsychicSensitivity) * caster.BodySize;
                return Mathf.Clamp(r, Props.minRadius, Mathf.Min(Props.maxRadius, GenRadial.MaxRadialPatternRadius - 1f));
            }
        }

        public static int Wits(Pawn pawn)
        {
            if (pawn.skills == null)
            {
                return 0;
            }
            return pawn.skills.GetSkill(SkillDefOf.Intellectual).Level + pawn.skills.GetSkill(SkillDefOf.Social).Level;
        }

        public float StumpChance(Pawn target)
        {
            return Mathf.Clamp((Wits(parent.pawn) - Wits(target)) * Props.chancePerPoint, Props.minChance, Props.maxChance);
        }

        private List<Pawn> PawnsInRadius(IntVec3 center, Map map)
        {
            return GenRadial.RadialDistinctThingsAround(center, map, Radius, true)
                .OfType<Pawn>()
                .Where(p => p != parent.pawn && !p.Dead)
                .ToList();
        }

        public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
        {
            base.Apply(target, dest);
            Pawn caster = parent.pawn;
            Map map = caster.Map;
            if (map == null)
            {
                return;
            }
            foreach (Pawn pawn in PawnsInRadius(target.Cell, map))
            {
                if (Rand.Chance(StumpChance(pawn)))
                {
                    pawn.TakeDamage(new DamageInfo(DamageDefOf.Stun, Props.stunAmount, 0f, -1f, caster));
                    MoteMaker.ThrowText(pawn.DrawPos, map, "DZ_SphinxRiddle_Stumped".Translate(), 3.65f);
                }
                else
                {
                    if (Props.solvedThought != null)
                    {
                        caster.needs?.mood?.thoughts?.memories?.TryGainMemory(Props.solvedThought);
                    }
                    MoteMaker.ThrowText(pawn.DrawPos, map, "DZ_SphinxRiddle_Solved".Translate(), 3.65f);
                }
            }
        }

        public override void DrawEffectPreview(LocalTargetInfo target)
        {
            GenDraw.DrawRadiusRing(target.Cell, Radius);
        }

        public override string ExtraLabelMouseAttachment(LocalTargetInfo target)
        {
            Pawn pawn = target.Pawn;
            if (pawn == null || pawn == parent.pawn)
            {
                return null;
            }
            return "DZ_SphinxRiddle_StumpChance".Translate(StumpChance(pawn).ToStringPercent());
        }

        // AI only aims it at an enemy.
        public override bool AICanTargetNow(LocalTargetInfo target)
        {
            return target.Pawn != null && target.Pawn.HostileTo(parent.pawn);
        }
    }
}
