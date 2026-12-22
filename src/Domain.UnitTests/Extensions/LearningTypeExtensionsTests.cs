using System;
using FluentAssertions;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using PaymentsLearningType = SFA.DAS.Payments.EarningEvents.Messages.External.LearningType;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.Extensions;

[TestFixture]
public class LearningTypeExtensionsTests
{
    [TestCase(LearningType.Apprenticeship, PaymentsLearningType.Apprenticeship)]
    [TestCase(LearningType.FoundationApprenticeship, PaymentsLearningType.FoundationApprenticeship)]
    [TestCase(LearningType.ApprenticeshipUnit, PaymentsLearningType.ApprenticeshipUnit)]
    public void ToPaymentsLearningType_MapsByName_NotByUnderlyingValue(LearningType learningType, PaymentsLearningType expected)
    {
        learningType.ToPaymentsLearningType().Should().Be(expected);
    }

    [Test]
    public void ToPaymentsLearningType_MapsEveryLearningType()
    {
        foreach (var learningType in Enum.GetValues<LearningType>())
        {
            var mapping = () => learningType.ToPaymentsLearningType();
            mapping.Should().NotThrow();
        }
    }
}
