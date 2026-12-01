using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.ApprenticeshipFunding;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;

public static class IncentivePayments
{
    public static List<IncentivePayment> GenerateIncentivePayments(int ageAtStartOfLearning, DateTime apprenticeshipStartDate, DateTime apprenticeshipEndDate, bool hasEHCP, bool isCareLeaver, bool careLeaverEmployerConsentGiven, List<ApprenticeshipPeriodInLearning> periodsInLearning)
    {
        var incentivePayments = new List<IncentivePayment>();
        incentivePayments.AddRange(GenerateUnder19sIncentivePayments(ageAtStartOfLearning, apprenticeshipStartDate, apprenticeshipEndDate, periodsInLearning));
        incentivePayments.AddRange(Generate19To24IncentivePayments(ageAtStartOfLearning, apprenticeshipStartDate, apprenticeshipEndDate, hasEHCP, isCareLeaver, careLeaverEmployerConsentGiven, periodsInLearning));
        return incentivePayments;
    }

    public static List<IncentivePayment> GenerateUnder19sIncentivePayments(int ageAtStartOfLearning, DateTime apprenticeshipStartDate, DateTime apprenticeshipEndDate, List<ApprenticeshipPeriodInLearning> periodsInLearning)
    {
        var incentivePayments = new List<IncentivePayment>();

        if (ageAtStartOfLearning is > 18)
        {
            return incentivePayments;
        }

        var firstIncentiveDate = LearningMilestone.GetDateReached(apprenticeshipStartDate, 89, apprenticeshipEndDate, periodsInLearning);
        if (firstIncentiveDate.HasValue)
        {
            incentivePayments.AddIncentivePayment(firstIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.ProviderIncentive);
            incentivePayments.AddIncentivePayment(firstIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.EmployerIncentive);
        }

        var secondIncentiveDate = LearningMilestone.GetDateReached(apprenticeshipStartDate, 364, apprenticeshipEndDate, periodsInLearning);
        if (secondIncentiveDate.HasValue)
        {
            incentivePayments.AddIncentivePayment(secondIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.ProviderIncentive);
            incentivePayments.AddIncentivePayment(secondIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.EmployerIncentive);
        }

        return incentivePayments;
    }
    public static List<IncentivePayment> Generate19To24IncentivePayments(
        int ageAtStartOfLearning,
        DateTime apprenticeshipStartDate,
        DateTime apprenticeshipEndDate,
        bool hasEHCP,
        bool isCareLeaver,
        bool careLeaverEmployerConsentGiven,
        List<ApprenticeshipPeriodInLearning> periodsInLearning)
    {
        var incentivePayments = new List<IncentivePayment>();

        // Does not fit age criteria
        if (ageAtStartOfLearning is < 19 || ageAtStartOfLearning is > 24)
            return incentivePayments;

        // Is not eligible for incentive payments
        if (!hasEHCP && !isCareLeaver)
            return incentivePayments;

        var firstIncentiveDate = LearningMilestone.GetDateReached(apprenticeshipStartDate, 89, apprenticeshipEndDate, periodsInLearning);
        if (firstIncentiveDate.HasValue)
        {
            incentivePayments.AddIncentivePayment(firstIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.ProviderIncentive);

            if ((careLeaverEmployerConsentGiven && isCareLeaver) || hasEHCP)
            {
                incentivePayments.AddIncentivePayment(firstIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.EmployerIncentive);
            }
        }

        var secondIncentiveDate = LearningMilestone.GetDateReached(apprenticeshipStartDate, 364, apprenticeshipEndDate, periodsInLearning);
        if (secondIncentiveDate.HasValue)
        {
            incentivePayments.AddIncentivePayment(secondIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.ProviderIncentive);

            if ((careLeaverEmployerConsentGiven && isCareLeaver) || hasEHCP)
            {
                incentivePayments.AddIncentivePayment(secondIncentiveDate.Value, AdditionalPaymentAmounts.Incentive, InstalmentTypes.EmployerIncentive);
            }
        }

        return incentivePayments;
    }

    private static void AddIncentivePayment(this List<IncentivePayment> incentivePayments, DateTime dueDate, decimal amount, string incentiveType)
    {
        incentivePayments.Add(new IncentivePayment
        {
            AcademicYear = dueDate.ToAcademicYear(),
            DueDate = dueDate,
            Amount = amount,
            DeliveryPeriod = dueDate.ToDeliveryPeriod(),
            IncentiveType = incentiveType
        });
    }
}
