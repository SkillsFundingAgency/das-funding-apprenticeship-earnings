using AutoFixture;
using FluentAssertions;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.ApprenticeshipFunding;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using System;
using System.Collections.Generic;
using System.Linq;
using IncentivePaymentsCalculator = SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations.IncentivePayments;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.IncentivePayments
{
    [TestFixture]
    public class IncentivePaymentsTests
    {
        private Fixture _fixture;

        [SetUp]
        public void SetUp()
        {
            _fixture = new Fixture();
        }

        [Test]
        public void Should_Return_No_IncentivePayments_When_Outside_Age_Range()
        {
            // Arrange
            var apprenticeshipStartDate = _fixture.Create<DateTime>();
            var apprenticeshipEndDate = apprenticeshipStartDate.AddYears(1);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning> { new(Guid.NewGuid(), apprenticeshipStartDate, apprenticeshipEndDate, apprenticeshipEndDate) };

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(19, apprenticeshipStartDate, apprenticeshipEndDate, periodsInLearning);

            // Assert
            result.Should().BeEmpty();
        }

        [TestCase(150)]
        [TestCase(364)]
        public void Should_Return_90_Day_Incentives_For_Each_Party_When_Less_Than_365_Apprenticeship(int duration)
        {
            // Arrange
            var ageAtStartOfLearning = 17;
            var apprenticeshipStartDate = _fixture.Create<DateTime>();
            var apprenticeshipEndDate = apprenticeshipStartDate.AddDays(duration - 1);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning> { new(Guid.NewGuid(), apprenticeshipStartDate, apprenticeshipEndDate, apprenticeshipEndDate) };

            var expectedIncentiveDate = apprenticeshipStartDate.AddDays(89);

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(ageAtStartOfLearning, apprenticeshipStartDate, apprenticeshipEndDate, periodsInLearning);

            // Assert
            result.Should().HaveCount(2);
            var expectedPayments = new[]
            {
                ExpectedIncentivePayment(expectedIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expectedIncentiveDate, "EmployerIncentive")
            };
            result.Should().BeEquivalentTo(expectedPayments);
        }

        [Test]
        public void Should_Return_90_Day_and_365_Day_Incentives_For_Each_Party_When_Apprenticeship_Longer_Than_A_Year()
        {
            // Arrange
            var ageAtStartOfLearning = 17;
            var apprenticeshipStartDate = _fixture.Create<DateTime>();
            var apprenticeshipEndDate = apprenticeshipStartDate.AddYears(1);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning> { new(Guid.NewGuid(), apprenticeshipStartDate, apprenticeshipEndDate, apprenticeshipEndDate) };

            var firstIncentiveDate = apprenticeshipStartDate.AddDays(89);
            var secondIncentiveDate = apprenticeshipStartDate.AddDays(364);

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(ageAtStartOfLearning, apprenticeshipStartDate, apprenticeshipEndDate, periodsInLearning);

            // Assert
            result.Should().HaveCount(4);
            var expectedPayments = new[]
            {
                ExpectedIncentivePayment(firstIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(firstIncentiveDate, "EmployerIncentive"),
                ExpectedIncentivePayment(secondIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(secondIncentiveDate, "EmployerIncentive")
            };
            result.Should().BeEquivalentTo(expectedPayments);
        }

        [Test]
        public void Should_Return_90_Day_and_365_Day_Incentives_For_Each_Party_When_Apprenticeship_Exactly_One_Year()
        {
            // Arrange
            //Given
            var ageAtStartOfLearning = 17;
            var apprenticeshipStartDate = new DateTime(2024, 8, 1);
            var apprenticeshipEndDate = new DateTime(2025, 7, 31);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning> { new(Guid.NewGuid(), apprenticeshipStartDate, apprenticeshipEndDate, apprenticeshipEndDate) };

            //Then
            var firstIncentiveDate = new DateTime(2024, 10, 29);
            var secondIncentiveDate = new DateTime(2025, 7, 31);

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(ageAtStartOfLearning, apprenticeshipStartDate, apprenticeshipEndDate, periodsInLearning);

            // Assert
            result.Should().HaveCount(4);
            var expectedPayments = new[]
            {
                ExpectedIncentivePayment(firstIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(firstIncentiveDate, "EmployerIncentive"),
                ExpectedIncentivePayment(secondIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(secondIncentiveDate, "EmployerIncentive")
            };
            result.Should().BeEquivalentTo(expectedPayments);
        }

        [Test]
        public void Should_Return_No_Incentives_When_Less_Than_90_Day_Apprenticeship()
        {
            // Arrange
            var ageAtStartOfLearning = 17;
            var apprenticeshipStartDate = _fixture.Create<DateTime>();
            var apprenticeshipEndDate = apprenticeshipStartDate.AddMonths(2);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning> { new(Guid.NewGuid(), apprenticeshipStartDate, apprenticeshipEndDate, apprenticeshipEndDate) };

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(ageAtStartOfLearning, apprenticeshipStartDate, apprenticeshipEndDate, periodsInLearning);

            // Assert
            result.Should().BeEmpty();
        }

        [Test]
        public void Should_Adjust_Incentives_Dates_To_Account_For_Break_In_Learning_For_Under19s()
        {
            // Arrange
            var startDate = _fixture.Create<DateTime>();
            var endDate = startDate.AddYears(2);

            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate, startDate.AddDays(29), endDate),
                // Break from day 30 to day 70 of duration 41 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(71), endDate, endDate)
            };

            var breakDuration = (periodsInLearning[1].StartDate - periodsInLearning[0].EndDate!.Value).Days - 1;

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(17, startDate, endDate, periodsInLearning);

            // Assert
            var expected90DayIncentiveDate = startDate.AddDays(89 + breakDuration);
            var expected365DayIncentiveDate = startDate.AddDays(364 + breakDuration);

            var expectedPayments = new[]
            {
                ExpectedIncentivePayment(expected90DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected90DayIncentiveDate, "EmployerIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "EmployerIncentive")
            };

            result.Should().HaveCount(4);
            result.Should().BeEquivalentTo(expectedPayments);
        }

        [Test]
        public void Should_Adjust_Incentives_Dates_To_Account_For_Multiple_Breaks_In_Learning_For_Under19s()
        {
            // Arrange
            var startDate = _fixture.Create<DateTime>();
            var endDate = startDate.AddYears(2);

            TestContext.WriteLine($"Start Date: {startDate}");

            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate, startDate.AddDays(29), endDate),
                // Break from day 30 to day 70 of duration 41 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(71), startDate.AddDays(119), endDate),
                // Break from day 120 to day 150 of duration 31 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(151), endDate, endDate)
            };

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(
                17,
                startDate,
                endDate,
                periodsInLearning);

            // Assert

            // Expected: 90-day incentive pushed by break1 (41 days) - day 130,
            // but that lands 11 days into break2, so it should be pushed to day 161 (day 150 being end of break 2)
            var expected90DayIncentiveDate = startDate.AddDays(161);

            // Expected: 365-day incentive pushed by both breaks (41 + 31 = 72 days) - day 436,
            var expected365DayIncentiveDate = startDate.AddDays(436);

            var expectedPayments = new[]
            {
                ExpectedIncentivePayment(expected90DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected90DayIncentiveDate, "EmployerIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "EmployerIncentive")
            };

            result.Should().HaveCount(4);
            result.Should().BeEquivalentTo(expectedPayments);
        }

        [Test]
        public void Should_Not_Generate_Incentives_When_Breaks_Push_90Day_Incentive_Beyond_EndDate_For_Under19s()
        {
            // Arrange
            var ageAtStartOfLearning = 17;
            var startDate = _fixture.Create<DateTime>();
            var endDate = startDate.AddDays(100); // long enough for 90-day incentive normally

            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate, startDate.AddDays(39), endDate),
                // Break from day 40 to day 90 of duration 51 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(91), endDate, endDate)
            };

            // Act
            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(
                ageAtStartOfLearning, startDate, endDate, periodsInLearning);

            // Assert
            result.Should().BeEmpty(
                "because the break in learning pushes the 90-day incentive date beyond the apprenticeship end date");
        }

        [Test]
        public void Should_Adjust_Incentives_Dates_To_Account_For_Break_In_Learning_For_19To24()
        {
            // Arrange
            var startDate = _fixture.Create<DateTime>();
            var endDate = startDate.AddYears(2);

            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate, startDate.AddDays(29), endDate),
                // Break from day 30 to day 70 of duration 41 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(71), endDate, endDate)
            };

            var breakDuration = (periodsInLearning[1].StartDate - periodsInLearning[0].EndDate!.Value).Days - 1;

            // Act
            var result = IncentivePaymentsCalculator.Generate19To24IncentivePayments(
                20,
                startDate,
                endDate,
                hasEHCP: true,
                isCareLeaver: false,
                careLeaverEmployerConsentGiven: false,
                periodsInLearning);

            // Assert
            var expected90DayIncentiveDate = startDate.AddDays(89 + breakDuration);
            var expected365DayIncentiveDate = startDate.AddDays(364 + breakDuration);

            var expectedPayments = new[]
            {
                ExpectedIncentivePayment(expected90DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected90DayIncentiveDate, "EmployerIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "EmployerIncentive")
            };

            result.Should().HaveCount(4);
            result.Should().BeEquivalentTo(expectedPayments, opts => opts.Excluding(p => p.Amount));
        }


        [Test]
        public void Should_Adjust_Incentives_Dates_To_Account_For_Multiple_Breaks_In_Learning_For_19To24()
        {
            // Arrange
            var startDate = _fixture.Create<DateTime>();
            var endDate = startDate.AddYears(2);

            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate, startDate.AddDays(29), endDate),
                // Break from day 30 to day 70 of duration 41 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(71), startDate.AddDays(119), endDate),
                // Break from day 120 to day 150 of duration 31 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(151), endDate, endDate)
            };

            var break1Duration = (periodsInLearning[1].StartDate - periodsInLearning[0].EndDate!.Value).Days - 1; // 41
            var break2Duration = (periodsInLearning[2].StartDate - periodsInLearning[1].EndDate!.Value).Days - 1; // 31
            var totalBreakDuration = break1Duration + break2Duration;

            // Act
            var result = IncentivePaymentsCalculator.Generate19To24IncentivePayments(
                20,
                startDate,
                endDate,
                hasEHCP: true,
                isCareLeaver: false,
                careLeaverEmployerConsentGiven: false,
                periodsInLearning);

            // Assert
            var expected90DayIncentiveDate = startDate.AddDays(161); // pushed into break2, then carried forward
            var expected365DayIncentiveDate = startDate.AddDays(364 + totalBreakDuration); // 364 + 41 + 31

            var expectedPayments = new[]
            {
                ExpectedIncentivePayment(expected90DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected90DayIncentiveDate, "EmployerIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "ProviderIncentive"),
                ExpectedIncentivePayment(expected365DayIncentiveDate, "EmployerIncentive")
            };

            result.Should().HaveCount(4);
            result.Should().BeEquivalentTo(expectedPayments, opts => opts.Excluding(p => p.Amount));
        }

        [Test]
        public void Should_Not_Generate_Incentives_When_Breaks_Push_90Day_Incentive_Beyond_EndDate_For_19To24()
        {
            // Arrange
            var startDate = _fixture.Create<DateTime>();
            var endDate = startDate.AddDays(100);

            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate, startDate.AddDays(39), endDate),
                // Break from day 40 to day 90 of duration 51 days
                new ApprenticeshipPeriodInLearning(Guid.Empty, startDate.AddDays(91), endDate, endDate)
            };

            // Act
            var result = IncentivePaymentsCalculator.Generate19To24IncentivePayments(
                20,
                startDate,
                endDate,
                hasEHCP: true,
                isCareLeaver: false,
                careLeaverEmployerConsentGiven: false,
                periodsInLearning);

            // Assert
            result.Should().BeEmpty("because the break pushes the 90-day incentive beyond the apprenticeship end date");
        }

        [TestCase(88, 0)]
        [TestCase(89, 1)]
        [TestCase(363, 1)]
        [TestCase(364, 2)]
        public void Should_Generate_An_Incentive_Only_When_The_Milestone_Is_On_Or_Before_The_End_Date(int daysFromStartToEnd, int expectedMilestones)
        {
            var startDate = new DateTime(2026, 10, 1);
            var endDate = startDate.AddDays(daysFromStartToEnd);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning> { new(Guid.Empty, startDate, endDate, endDate) };

            IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(17, startDate, endDate, periodsInLearning)
                .Select(x => x.DueDate).Distinct().Should().HaveCount(expectedMilestones);

            IncentivePaymentsCalculator.Generate19To24IncentivePayments(20, startDate, endDate, true, false, false, periodsInLearning)
                .Select(x => x.DueDate).Distinct().Should().HaveCount(expectedMilestones);
        }

        [TestCase(88, 99)]
        [TestCase(89, 89)]
        public void Should_Only_Move_The_Incentive_Date_When_The_Break_Starts_Before_It_Is_Reached(int daysFromStartToLastDayBeforeBreak, int expectedDaysFromStartToFirstIncentive)
        {
            var startDate = new DateTime(2026, 10, 1);
            var endDate = startDate.AddYears(2);
            var lastDayBeforeBreak = startDate.AddDays(daysFromStartToLastDayBeforeBreak);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new(Guid.Empty, startDate, lastDayBeforeBreak, endDate),
                // 10 day break
                new(Guid.Empty, lastDayBeforeBreak.AddDays(11), null, endDate)
            };

            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(17, startDate, endDate, periodsInLearning);

            result.Min(x => x.DueDate).Should().Be(startDate.AddDays(expectedDaysFromStartToFirstIncentive));
            result.Max(x => x.DueDate).Should().Be(startDate.AddDays(374));
        }

        [Test]
        public void Should_Adjust_Incentive_Dates_For_Breaks_Whatever_Order_The_Periods_Are_In()
        {
            var startDate = new DateTime(2026, 10, 1);
            var endDate = startDate.AddYears(2);
            var periodsInLearning = new List<ApprenticeshipPeriodInLearning>
            {
                new(Guid.Empty, startDate.AddDays(40), null, endDate),
                new(Guid.Empty, startDate, startDate.AddDays(29), endDate)
            };

            var result = IncentivePaymentsCalculator.GenerateUnder19sIncentivePayments(17, startDate, endDate, periodsInLearning);

            result.Select(x => x.DueDate).Distinct().Should().BeEquivalentTo([startDate.AddDays(99), startDate.AddDays(374)]);
        }

        private static IncentivePayment ExpectedIncentivePayment(DateTime dueDate, string incentiveType)
        {
            return new IncentivePayment
            {
                AcademicYear = dueDate.ToAcademicYear(),
                DueDate = dueDate,
                DeliveryPeriod = dueDate.ToDeliveryPeriod(),
                IncentiveType = incentiveType,
                Amount = 500
            };
        }
    }
}
