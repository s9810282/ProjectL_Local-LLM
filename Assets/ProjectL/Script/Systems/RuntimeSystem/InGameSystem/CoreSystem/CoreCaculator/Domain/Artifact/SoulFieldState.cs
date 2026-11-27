using System;
using System.Collections.Generic;
using ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Contracts.Combat;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.CoreSystem.CoreCaculator.Domain.Artifact
{
    internal static class SoulFieldState
    {
        internal static SoulFieldChange PlanCountdown(SoulFieldSnapshot field)
        {
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (field.Entries.Count == 0) return new SoulFieldChange(field, field);
            var remaining = new List<SoulFieldFacts>(field.Entries.Count);
            foreach (SoulFieldFacts soul in field.Entries)
                if (soul.RemainingFactionTurns > 1)
                    remaining.Add(new SoulFieldFacts(soul.Id, soul.Origin, soul.Cell,
                        soul.RemainingFactionTurns - 1, soul.HealAmount));
            return new SoulFieldChange(field, new SoulFieldSnapshot(field.NextSoulId, remaining));
        }
    }
}
