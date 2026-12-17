using System;
using NUnit.Framework;
using FluentAssertions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.Models;

[TestFixture]
public class WhenCalculatingEarningsCutOff
{
    [TestCase("2026-12-01", "2026-12-01")]
    [TestCase("2026-12-19", "2026-12-01")]
    [TestCase("2026-12-20", "2027-01-01")]
    [TestCase("2026-12-31", "2027-01-01")]
    [TestCase("2026-07-21", "2026-08-01")]
    public void ThenCurrentMonthIsFutureBeforeTheCutOffDayAndPresentFromIt(string today, string expectedCutOff)
    {
        var cutOff = EarningsCutOff.Calculate(DateTime.Parse(today), 20);

        cutOff.Should().Be(DateTime.Parse(expectedCutOff));
    }

    [Test]
    public void ThenTimeOfDayDoesNotMatter()
    {
        EarningsCutOff.Calculate(new DateTime(2026, 12, 20, 0, 0, 1), 20).Should().Be(new DateTime(2027, 1, 1));
        EarningsCutOff.Calculate(new DateTime(2026, 12, 19, 23, 59, 59), 20).Should().Be(new DateTime(2026, 12, 1));
    }

    [TestCase(2627, 5, true)]   // December 2026
    [TestCase(2627, 6, false)]  // January 2027
    [TestCase(2627, 12, false)]
    [TestCase(2526, 12, true)]
    public void ThenPeriodsBeforeTheCutOffMonthAreRetained(short academicYear, byte deliveryPeriod, bool expected)
    {
        EarningsCutOff.IsRetained(academicYear, deliveryPeriod, new DateTime(2027, 1, 1)).Should().Be(expected);
    }
}
