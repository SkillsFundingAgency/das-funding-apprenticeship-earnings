using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;

internal static class LearningMilestone
{
    /// <summary>
    /// The date a learner reaches a number of days after starting, not counting breaks in learning. Null if that is after the end date, when there is one.
    /// </summary>
    internal static DateTime? GetDateReached(DateTime startDate, int daysAfterStart, DateTime? endDate, IReadOnlyCollection<ApprenticeshipPeriodInLearning> periodsInLearning)
    {
        var milestoneDate = AdjustForBreaks(startDate, daysAfterStart, periodsInLearning);

        return endDate == null || milestoneDate <= endDate ? milestoneDate : null;
    }

    private static DateTime AdjustForBreaks(DateTime startDate, int daysAfterStart, IReadOnlyCollection<ApprenticeshipPeriodInLearning> periodsInLearning)
    {
        var milestoneDate = startDate.AddDays(daysAfterStart);

        var orderedPeriods = periodsInLearning
            .OrderBy(x => x.StartDate)
            .ToList();

        for (var i = 0; i < orderedPeriods.Count; i++)
        {
            var periodInLearning = orderedPeriods[i];

            // Case 1: break started before milestone date, with a return recorded
            if (periodInLearning.EffectiveEndDate < milestoneDate && i + 1 < orderedPeriods.Count)
                milestoneDate = milestoneDate.AddDays(periodInLearning.GetBreakDurationUntilNextPeriod(orderedPeriods[i + 1]));

            // Case 2: break started before milestone date, with no return recorded, no need to do anything because the milestone will not be reached regardless
            // Case 3: break starts after the current milestone date - no effect
        }

        return milestoneDate;
    }
}
