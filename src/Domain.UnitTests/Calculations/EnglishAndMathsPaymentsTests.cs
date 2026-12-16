using FluentAssertions;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths;
using System;
using System.Linq;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.Calculations;

[TestFixture]
public class EnglishAndMathsPaymentsTests
{
    [Test]
    public void GenerateMathsAndEnglishPayments_ShouldReturnEmptyInstalments_WhenDatesInvalid()
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(
            new DateTime(2023, 12, 1),
            new DateTime(2023, 11, 30)
        );

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Should().NotBeNull();
        result.Should().BeEmpty();
    }

    [Test]
    public void GenerateMathsAndEnglishPayments_ShouldCreateEqualInstalmentsForEachMonthSpanned()
    {
        // Arrange
        var startDate = new DateTime(2023, 10, 1);
        var endDate = new DateTime(2023, 12, 31);
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E102", 300);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Count.Should().Be(3);
        result.First().Amount.Should().Be(100);
        result.ToList()[2].AcademicYear.Should().Be(endDate.ToAcademicYear());
    }

    [Test]
    public void GenerateMathsAndEnglishPayments_ShouldGenerateInstalments_WhenStartDateIsLastDayOfMonth()
    {
        // Arrange
        var startDate = new DateTime(2023, 11, 30);
        var endDate = new DateTime(2023, 12, 31);
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E103", 200);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Count.Should().Be(2);
        result.First().Amount.Should().Be(100);
        result.ToList()[1].Amount.Should().Be(100);
    }

    [Test]
    public void GenerateMathsAndEnglishPayments_ShouldCreateOneInstalmentForCoursesWhichSpanNoCensusDate()
    {
        // Arrange
        var startDate = new DateTime(2024, 02, 1);
        var endDate = new DateTime(2024, 02, 26);
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E102", 931);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Count.Should().Be(1);
        result.Single().Amount.Should().Be(931);
        result.Single().AcademicYear.Should().Be(2324);
        result.Single().DeliveryPeriod.Should().Be(7);
    }

    [TestCase(168, 42, true)]
    [TestCase(168, 41, false)]
    [TestCase(14, 14, true)]
    [TestCase(14, 13, false)]
    [TestCase(14, 14, true)]
    [TestCase(13, 1, true)]
    [TestCase(13, 0, false)]
    public void GenerateMathsAndEnglishPayments_ShouldNotReturnAnyInstalmentsIfWithdrawnBeforeQualifyingPeriod(int plannedDuration, int actualDuration, bool expectedToQualifyAfterWithdrawal)
    {
        // Arrange
        var startDate = new DateTime(2023, 1, 31);
        var endDate = startDate.AddDays(plannedDuration - 1);
        var withdrawalDate = startDate.AddDays(actualDuration - 1);
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E102", 300, withdrawalDate);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Any().Should().Be(expectedToQualifyAfterWithdrawal);
    }

    [TestCase("2027-01-17", "2027-01-31", Description = "Withdrawn on a census date, qualifying period met")]
    [TestCase("2027-01-18", "2027-02-01", Description = "Withdrawn after a census date, qualifying period met")]
    public void GenerateMathsAndEnglishPayments_ShouldReturnOneInstalment_WhenWithdrawnOnOrAfterACensusDateAndQualifyingPeriodMet(string startDate, string withdrawalDate)
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(DateTime.Parse(startDate), new DateTime(2027, 5, 5), "E102", 400, DateTime.Parse(withdrawalDate));

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Should().ContainSingle();
        result.Single().Amount.Should().Be(100);
        result.Single().AcademicYear.Should().Be(2627);
        result.Single().DeliveryPeriod.Should().Be(6);
        result.Single().Type.Should().Be(EnglishAndMathsInstalmentType.Regular.ToString());
    }

    [TestCase("2027-01-19", "2027-01-31", Description = "Withdrawn on a census date, qualifying period not met")]
    [TestCase("2027-01-20", "2027-02-01", Description = "Withdrawn after a census date, qualifying period not met")]
    [TestCase("2027-01-01", "2027-01-13", Description = "Withdrawn before a census date, qualifying period not met")]
    [TestCase("2027-01-01", "2027-01-15", Description = "Withdrawn before a census date, qualifying period met")]
    public void GenerateMathsAndEnglishPayments_ShouldNotReturnAnyInstalments_WhenWithdrawnBeforeQualifyingPeriodOrBeforeACensusDate(string startDate, string withdrawalDate)
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(DateTime.Parse(startDate), new DateTime(2027, 5, 5), "E102", 400, DateTime.Parse(withdrawalDate));

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Should().BeEmpty();
    }

    [TestCase("2027-01-17", "2027-01-31", Description = "Break in learning on a census date, qualifying period met")]
    [TestCase("2027-01-18", "2027-02-01", Description = "Break in learning after a census date, qualifying period met")]
    public void GenerateMathsAndEnglishPayments_ShouldReturnOneInstalment_WhenBreakInLearningOnOrAfterACensusDateAndQualifyingPeriodMet(string startDate, string pauseDate)
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(DateTime.Parse(startDate), new DateTime(2027, 5, 5), "E102", 400, pauseDate: DateTime.Parse(pauseDate));

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Should().ContainSingle();
        result.Single().Amount.Should().Be(100);
        result.Single().AcademicYear.Should().Be(2627);
        result.Single().DeliveryPeriod.Should().Be(6);
        result.Single().Type.Should().Be(EnglishAndMathsInstalmentType.Regular.ToString());
    }

    [TestCase("2027-01-19", "2027-01-31", Description = "Break in learning on a census date, qualifying period not met")]
    [TestCase("2027-01-20", "2027-02-01", Description = "Break in learning after a census date, qualifying period not met")]
    [TestCase("2027-01-01", "2027-01-13", Description = "Break in learning before a census date, qualifying period not met")]
    [TestCase("2027-01-01", "2027-01-15", Description = "Break in learning before a census date, qualifying period met")]
    public void GenerateMathsAndEnglishPayments_ShouldNotReturnAnyInstalments_WhenBreakInLearningBeforeQualifyingPeriodOrBeforeACensusDate(string startDate, string pauseDate)
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(DateTime.Parse(startDate), new DateTime(2027, 5, 5), "E102", 400, pauseDate: DateTime.Parse(pauseDate));

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Should().BeEmpty();
    }

    [TestCase(168, 42, true)]
    [TestCase(168, 41, false)]
    [TestCase(14, 14, true)]
    [TestCase(14, 13, false)]
    [TestCase(13, 1, true)]
    public void GenerateMathsAndEnglishPayments_ShouldOnlyReturnInstalmentsIfCompletedAfterQualifyingPeriod(int plannedDuration, int actualDuration, bool expectedToQualifyAfterCompletion)
    {
        // Arrange
        var startDate = new DateTime(2023, 1, 31);
        var endDate = startDate.AddDays(plannedDuration - 1);
        var completionDate = startDate.AddDays(actualDuration - 1);
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E102", 300, null, null, completionDate);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Any().Should().Be(expectedToQualifyAfterCompletion);
    }

    [TestCase("2027-01-19", "2027-01-31", Description = "Completes on a census date, 13 days in learning")]
    [TestCase("2027-01-20", "2027-02-01", Description = "Completes after a census date, 13 days in learning")]
    [TestCase("2027-01-01", "2027-01-13", Description = "Completes before a census date, 13 days in learning")]
    public void GenerateMathsAndEnglishPayments_ShouldNotReturnAnyInstalments_WhenCompletedBeforeQualifyingPeriod(string start, string completion)
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(DateTime.Parse(start), new DateTime(2027, 5, 5), "E102", 400, null, null, DateTime.Parse(completion));

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Should().BeEmpty();
    }

    [TestCase("2027-01-17", "2027-01-31", Description = "Completes on a census date, 15 days in learning")]
    [TestCase("2027-01-01", "2027-01-15", Description = "Completes before a census date, 15 days in learning")]
    public void GenerateMathsAndEnglishPayments_ShouldEarnAllInstalmentsInCompletionMonth_WhenCompletedAfterQualifyingPeriod(string start, string completion)
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(DateTime.Parse(start), new DateTime(2027, 5, 5), "E102", 400, null, null, DateTime.Parse(completion));

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Should().ContainSingle();
        var balancing = result.Single();
        balancing.Type.Should().Be(EnglishAndMathsInstalmentType.Balancing.ToString());
        balancing.Amount.Should().Be(400);
        balancing.AcademicYear.Should().Be(2627);
        balancing.DeliveryPeriod.Should().Be(6);
    }

    [Test]
    public void GenerateMathsAndEnglishPayments_ShouldEarnOneInstalmentThenBalance_WhenCompletedAfterCensusDateAndQualifyingPeriod()
    {
        // Arrange
        var course = CreateEnglishAndMathsCourse(new DateTime(2027, 1, 18), new DateTime(2027, 5, 5), "E102", 400, null, null, new DateTime(2027, 2, 1));

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Count.Should().Be(2);
        var regular = result.Single(x => x.Type == EnglishAndMathsInstalmentType.Regular.ToString());
        regular.AcademicYear.Should().Be(2627);
        regular.DeliveryPeriod.Should().Be(6);
        regular.Amount.Should().Be(100);
        var balancing = result.Single(x => x.Type == EnglishAndMathsInstalmentType.Balancing.ToString());
        balancing.AcademicYear.Should().Be(2627);
        balancing.DeliveryPeriod.Should().Be(7);
        balancing.Amount.Should().Be(300);
    }

    [TestCase(20)]
    [TestCase(93)]
    [TestCase(100)]
    [TestCase(130)]
    public void GenerateMathsAndEnglishPayments_ShouldAdjustAmountForCombinedFundingAdjustmentPercentage(int combinedFundingAdjustmentPercentageInt)
    {
        // Arrange
        var combinedFundingAdjustmentPercentage = (decimal)combinedFundingAdjustmentPercentageInt/100;
        var startDate = new DateTime(2023, 8, 1);
        var endDate = new DateTime(2023, 12, 31);
        var expectedAdjustedAmount = 211.6m * combinedFundingAdjustmentPercentage;
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E102", 1058, null, combinedFundingAdjustmentPercentage);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Count.Should().Be(5);
        result.Should().AllSatisfy(x => x.Amount.Should().Be(expectedAdjustedAmount));
    }

    [TestCase(0)]
    [TestCase(null)]
    public void GenerateMathsAndEnglishPayments_ShouldNotAdjustAmountForCombinedFundingAdjustmentPercentageWhenNullOrZero(int? combinedFundingAdjustmentPercentage)
    {
        // Arrange
        var startDate = new DateTime(2023, 8, 1);
        var endDate = new DateTime(2023, 12, 31);
        var expectedUnAdjustedAmount = 211.6m;
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E102", 1058, null, combinedFundingAdjustmentPercentage);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Count.Should().Be(5);
        result.Should().AllSatisfy(x => x.Amount.Should().Be(expectedUnAdjustedAmount));
    }

    [Test]
    public void GenerateMathsAndEnglishPayments_ShouldAdjustForCompletionWithABalancingPayment()
    {
        // Arrange
        var startDate = new DateTime(2023, 10, 1);
        var endDate = new DateTime(2024, 3, 31);
        var completionDate = new DateTime(2023, 12, 31);
        var course = CreateEnglishAndMathsCourse(startDate, endDate, "E102", 300, null, null, completionDate);

        // Act
        var result = EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        result.Count.Should().Be(4);
        result.Where(x => x.DeliveryPeriod < 5).Should().AllSatisfy(x => x.Amount.Should().Be(50));
        result.Where(x => x.DeliveryPeriod < 5).Should().AllSatisfy(x => x.Type.Should().Be(EnglishAndMathsInstalmentType.Regular.ToString()));
        result.Single(x => x.DeliveryPeriod == 5 && x.Type == EnglishAndMathsInstalmentType.Regular.ToString()).Amount.Should().Be(50);
        result.Single(x => x.DeliveryPeriod == 5 && x.Type == EnglishAndMathsInstalmentType.Balancing.ToString()).Amount.Should().Be(150);

    }

    [Test(Description = "Test for minimal fix of return from BiL ending on the same non-month-end day")]
    public void GenerateMathsAndEnglishPayments_ShouldNotThrow_WhenAPeriodInLearningStartsAndEndsOnTheSameNonMonthEndDay()
    {
        // Arrange
        var model = new EnglishAndMathsEntity
        {
            Key = Guid.NewGuid(),
            Course = "M101",
            LearnAimRef = "M101",
            StartDate = new DateTime(2027, 1, 6),
            EndDate = new DateTime(2027, 3, 20),
            Amount = 300,
            PeriodsInLearning =
            [
                new EnglishAndMathsPeriodInLearningEntity
                {
                    StartDate = new DateTime(2027, 1, 6),
                    EndDate = new DateTime(2027, 2, 7),
                    OriginalExpectedEndDate = new DateTime(2027, 2, 7)
                },
                new EnglishAndMathsPeriodInLearningEntity
                {
                    StartDate = new DateTime(2027, 3, 20),
                    EndDate = new DateTime(2027, 3, 20),
                    OriginalExpectedEndDate = new DateTime(2027, 3, 20)
                }
            ]
        };
        var course = EnglishAndMaths.Get(model);

        // Act
        var act = () => EnglishAndMathsPayments.GenerateInstalments(course);

        // Assert
        act.Should().NotThrow<DivideByZeroException>();
    }

    private EnglishAndMaths CreateEnglishAndMathsCourse(DateTime startDate, DateTime endDate, string courseCode = "M101", decimal amount = 300, DateTime? withdrawalDate = null, decimal? combinedFundingAdjustmentPercentage = null, DateTime? completionDate = null, DateTime? pauseDate = null)
    {
        var model = new EnglishAndMathsEntity
        {
            Key = Guid.NewGuid(),
            Course = courseCode,
            LearnAimRef = courseCode,
            StartDate = startDate,
            EndDate = endDate,
            Amount = amount,
            WithdrawalDate = withdrawalDate,
            CompletionDate = completionDate,
            PauseDate = pauseDate,
            CombinedFundingAdjustmentPercentage = combinedFundingAdjustmentPercentage,
            PeriodsInLearning = [ new EnglishAndMathsPeriodInLearningEntity
            {
                StartDate = startDate,
                EndDate = pauseDate ?? endDate,
                OriginalExpectedEndDate = endDate,
            } ]
        };

        return EnglishAndMaths.Get(model);
    }
}