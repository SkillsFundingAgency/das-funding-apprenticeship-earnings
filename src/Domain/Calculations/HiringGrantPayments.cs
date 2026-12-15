using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.ApprenticeshipFunding;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;

/// <summary>
/// Employer hiring grant for 16-24 year old apprentices of non-levy employers starting on or after the configured start date (1 October 2026 at launch).
/// Sent to payments for every approved learner, including those not opted in, where they are the only earnings sent.
/// </summary>
public static class HiringGrantPayments
{
    private const int MinimumAge = 16;
    private const int MaximumAge = 24;

    /// <summary>
    /// Due on day 90 and day 365 in learning (start date + 89 days and + 364 days), or on day 90 and day 242 (start date + 241 days)
    /// for a foundation apprenticeship. Both are moved on by any breaks in learning.
    /// </summary>
    public static List<IncentivePayment> GenerateHiringGrantPayments(EmployerType employerType, LearningType learningType, int ageAtStartOfLearning, DateTime apprenticeshipStartDate, DateTime eligibleFromDate, DateTime? lastDayOfLearning, IReadOnlyCollection<ApprenticeshipPeriodInLearning> periodsInLearning)
    {
        if (employerType != EmployerType.NonLevy
            || apprenticeshipStartDate < eligibleFromDate
            || ageAtStartOfLearning < MinimumAge
            || ageAtStartOfLearning > MaximumAge)
        {
            return [];
        }

        int[] milestoneDaysAfterStart = [LearningMilestone.FirstIncentiveDaysAfterStart, LearningMilestone.SecondIncentiveDaysAfterStart(learningType)];

        return milestoneDaysAfterStart
            .Select(days => LearningMilestone.GetDateReached(apprenticeshipStartDate, days, lastDayOfLearning, periodsInLearning))
            .OfType<DateTime>()
            .Select(dueDate => new IncentivePayment
            {
                AcademicYear = dueDate.ToAcademicYear(),
                DeliveryPeriod = dueDate.ToDeliveryPeriod(),
                DueDate = dueDate,
                Amount = AdditionalPaymentAmounts.EmployerHiringGrant,
                IncentiveType = InstalmentTypes.EmployerHiringGrant
            })
            .ToList();
    }
}
