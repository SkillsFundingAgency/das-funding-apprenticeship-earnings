using AutoFixture;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.TestHelpers;
using SFA.DAS.Funding.ApprenticeshipEarnings.TestHelpers;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using System;
using System.Linq;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.Calculations;

[TestFixture]
public class HiringGrantPaymentsTests
{
    private static readonly DateTime StartDate = new(2026, 10, 1);
    private static readonly DateTime EligibleFrom = new(2026, 10, 1);

    [Test]
    public void Then_Two_Grants_Are_Due_On_Day_90_And_Day_365()
    {
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, null, []);

        result.Should().HaveCount(2);
        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(89), StartDate.AddDays(364));
        result.Should().OnlyContain(x => x.Amount == 1000m && x.IncentiveType == InstalmentTypes.EmployerHiringGrant);
    }

    [Test]
    public void Then_The_Academic_Year_And_Delivery_Period_Follow_The_Due_Date()
    {
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, null, []);

        result[0].AcademicYear.Should().Be(2627);
        result[0].DeliveryPeriod.Should().Be(5);
        result[1].AcademicYear.Should().Be(2728);
        result[1].DeliveryPeriod.Should().Be(2);
    }

    [TestCase(15, false)]
    [TestCase(16, true)]
    [TestCase(24, true)]
    [TestCase(25, false)]
    public void Then_Only_Learners_Aged_16_To_24_Are_Eligible(int age, bool eligible)
    {
        HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, age, StartDate, EligibleFrom, null, []).Any().Should().Be(eligible);
    }

    [Test]
    public void Then_Levy_Employers_Are_Not_Eligible()
    {
        HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.Levy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, null, []).Should().BeEmpty();
    }

    [TestCase("2026-09-30", false)]
    [TestCase("2026-10-01", true)]
    [TestCase("2027-01-01", true)]
    public void Then_Only_Starts_On_Or_After_The_Configured_Date_Are_Eligible(string startDate, bool eligible)
    {
        HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, DateTime.Parse(startDate), EligibleFrom, null, []).Any().Should().Be(eligible);
    }

    [Test]
    public void Then_The_Eligible_From_Date_Is_Whatever_Is_Passed_In()
    {
        var laterEligibleFrom = new DateTime(2027, 1, 1);

        HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, new DateTime(2026, 12, 31), laterEligibleFrom, null, []).Should().BeEmpty();
        HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, laterEligibleFrom, laterEligibleFrom, null, []).Should().HaveCount(2);
    }

    [TestCase(88, 0)]
    [TestCase(89, 1)]
    [TestCase(363, 1)]
    [TestCase(364, 2)]
    public void Then_A_Grant_Is_Only_Earned_When_Its_Due_Date_Is_On_Or_Before_The_Last_Day_Of_Learning(int daysFromStartToLastDay, int expectedGrants)
    {
        var lastDayOfLearning = StartDate.AddDays(daysFromStartToLastDay);

        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, lastDayOfLearning, [Period(0, daysFromStartToLastDay)]);

        result.Should().HaveCount(expectedGrants);
    }

    [Test]
    public void Then_The_Planned_End_Date_Does_Not_Limit_The_Grant()
    {
        var plannedEndDate = StartDate.AddDays(30);
        var period = new ApprenticeshipPeriodInLearning(Guid.Empty, StartDate, null, plannedEndDate);

        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, null, [period]);

        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(89), StartDate.AddDays(364));
    }

    [Test]
    public void Then_The_Due_Dates_Move_By_The_Length_Of_A_Break_In_Learning()
    {
        // 41 day break
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, null, [Period(0, 29), Period(71, null)]);

        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(130), StartDate.AddDays(405));
        result.Select(x => (x.AcademicYear, x.DeliveryPeriod)).Should().Equal(((short)2627, (byte)7), ((short)2728, (byte)4));
    }

    [Test]
    public void Then_A_Break_Between_The_Due_Dates_Only_Moves_The_Second()
    {
        // 10 day break
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, null, [Period(0, 149), Period(160, null)]);

        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(89), StartDate.AddDays(374));
    }

    [Test]
    public void Then_A_Grant_Moved_Past_The_Last_Day_Of_Learning_By_A_Break_Is_Not_Earned()
    {
        // 41 day break
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.Apprenticeship, 18, StartDate, EligibleFrom, StartDate.AddDays(404), [Period(0, 29), Period(71, 404)]);

        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(130));
    }

    [Test]
    public void Then_Two_Grants_Are_Due_On_Day_90_And_Day_242_For_A_Foundation_Apprenticeship()
    {
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.FoundationApprenticeship, 18, StartDate, EligibleFrom, null, []);

        result.Should().HaveCount(2);
        result.Select(x => x.DueDate).Should().Equal(new DateTime(2026, 12, 29), new DateTime(2027, 5, 30));
        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(89), StartDate.AddDays(241));
        result.Should().OnlyContain(x => x.Amount == 1000m && x.IncentiveType == InstalmentTypes.EmployerHiringGrant);
        result.Select(x => (x.AcademicYear, x.DeliveryPeriod)).Should().Equal(((short)2627, (byte)5), ((short)2627, (byte)10));
    }

    [TestCase(LearningType.Apprenticeship, 364)]
    [TestCase(LearningType.FoundationApprenticeship, 241)]
    [TestCase(LearningType.ApprenticeshipUnit, 364)]
    public void Then_Only_A_Foundation_Apprenticeship_Brings_The_Second_Grant_Forward(LearningType learningType, int expectedDaysToSecondGrant)
    {
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, learningType, 18, StartDate, EligibleFrom, null, []);

        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(89), StartDate.AddDays(expectedDaysToSecondGrant));
    }

    [TestCase(88, 0)]
    [TestCase(89, 1)]
    [TestCase(240, 1)]
    [TestCase(241, 2)]
    public void Then_A_Foundation_Apprenticeship_Grant_Is_Only_Earned_When_Its_Due_Date_Is_On_Or_Before_The_Last_Day_Of_Learning(int daysFromStartToLastDay, int expectedGrants)
    {
        var lastDayOfLearning = StartDate.AddDays(daysFromStartToLastDay);

        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.FoundationApprenticeship, 18, StartDate, EligibleFrom, lastDayOfLearning, [Period(0, daysFromStartToLastDay)]);

        result.Should().HaveCount(expectedGrants);
    }

    [Test]
    public void Then_The_Foundation_Apprenticeship_Due_Dates_Move_By_The_Length_Of_A_Break_In_Learning()
    {
        // 41 day break
        var result = HiringGrantPayments.GenerateHiringGrantPayments(EmployerType.NonLevy, LearningType.FoundationApprenticeship, 18, StartDate, EligibleFrom, null, [Period(0, 29), Period(71, null)]);

        result.Select(x => x.DueDate).Should().Equal(StartDate.AddDays(130), StartDate.AddDays(282));
    }

    [TestCase(EmployerType.Levy, 18)]
    [TestCase(EmployerType.NonLevy, 15)]
    [TestCase(EmployerType.NonLevy, 25)]
    public void Then_A_Foundation_Apprenticeship_Still_Needs_A_Non_Levy_Employer_And_A_Learner_Aged_16_To_24(EmployerType employerType, int age)
    {
        HiringGrantPayments.GenerateHiringGrantPayments(employerType, LearningType.FoundationApprenticeship, age, StartDate, EligibleFrom, null, []).Should().BeEmpty();
    }

    private static ApprenticeshipPeriodInLearning Period(int daysFromStartToFirstDay, int? daysFromStartToLastDay) => new(
        Guid.Empty,
        StartDate.AddDays(daysFromStartToFirstDay),
        daysFromStartToLastDay.HasValue ? StartDate.AddDays(daysFromStartToLastDay.Value) : null,
        StartDate.AddYears(2).AddDays(-1));
}
