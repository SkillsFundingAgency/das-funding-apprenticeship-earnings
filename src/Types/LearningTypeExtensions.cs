using PaymentsLearningType = SFA.DAS.Payments.EarningEvents.Messages.External.LearningType;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Types;

public static class LearningTypeExtensions
{
    /// <summary>
    /// Maps by name, as the payments enum has the same members but different values.
    /// </summary>
    public static PaymentsLearningType ToPaymentsLearningType(this LearningType learningType)
    {
        return Enum.Parse<PaymentsLearningType>(learningType.ToString());
    }
}
