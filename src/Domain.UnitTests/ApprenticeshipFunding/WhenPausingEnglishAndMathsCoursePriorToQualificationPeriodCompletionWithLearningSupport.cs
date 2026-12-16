using FluentAssertions;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Interfaces;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.TestHelpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.ApprenticeshipFunding;

/// <summary>
/// Learning support for an English and maths course must not be earned if the learner starts a break in learning before the end of the qualifying period
/// </summary>
[TestFixture]
public class WhenPausingEnglishAndMathsCoursePriorToQualificationPeriodCompletionWithLearningSupport
{
    private const string CourseName = "English Level 2";

    [TestCase(168, 42, true)]
    [TestCase(168, 41, false)]
    [TestCase(167, 14, true)]
    [TestCase(167, 13, false)]
    [TestCase(14, 14, true)]
    [TestCase(14, 13, false)]
    public void ThenLearningSupportIsKeptOnlyIfLearnerQualified(int plannedDuration, int daysInLearning, bool expectedToQualify)
    {
        // Arrange
        var startDate = new DateTime(2024, 1, 20);
        var endDate = startDate.AddDays(plannedDuration - 1);
        var pauseDate = startDate.AddDays(daysInLearning - 1);

        // Act
        var course = CreateCourse(startDate, endDate, pauseDate);

        // Assert
        if (expectedToQualify)
            course.AdditionalPayments.Should().NotBeEmpty();
        else
            course.AdditionalPayments.Should().BeEmpty();
    }

    [Test]
    public void ThenLearningSupportBeforeBreakInLearningIsKeptWhenLearnerQualified()
    {
        // Arrange
        var startDate = new DateTime(2024, 1, 1);
        var endDate = new DateTime(2024, 12, 31);
        var pauseDate = new DateTime(2024, 3, 31);

        // Act
        var course = CreateCourse(startDate, endDate, pauseDate);

        // Assert
        course.AdditionalPayments.Should().HaveCount(3);
    }

    private static EnglishAndMaths CreateCourse(DateTime startDate, DateTime endDate, DateTime pauseDate)
    {
        var learningSupport = LearningSupportPayments
            .GenerateLearningSupportPayments(startDate, pauseDate)
            .Select(p => new EnglishAndMathsAdditionalPayment(p.AcademicYear, p.DeliveryPeriod, p.Amount, p.DueDate, p.AdditionalPaymentType))
            .ToList();

        var periodInLearning = PeriodInLearningHelper.Create(startDate, pauseDate, endDate);

        return new EnglishAndMaths(startDate, endDate, CourseName, CourseName, 1200m, null, null, pauseDate, null, new List<IPeriodInLearning> { periodInLearning }, learningSupport);
    }
}
