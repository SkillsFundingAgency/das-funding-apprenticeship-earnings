using FluentAssertions;
using Moq;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using System;
using System.Linq;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.ApprenticeshipFunding;

[TestFixture]
public class WhenCalculatingHiringGrantOnly
{
    private Mock<ISystemClockService> _systemClock = null!;
    private static readonly DateTime EligibleFrom = new(2026, 10, 1);
    private static readonly DateTime StartDate = new(2026, 10, 1);

    [SetUp]
    public void SetUp()
    {
        _systemClock = new Mock<ISystemClockService>();
        _systemClock.Setup(x => x.UtcNow).Returns(new DateTime(2026, 11, 1));
    }

    [Test]
    public void Then_An_Unapproved_Profile_Is_Created_And_The_Episode_Is_Not_Using_The_Calculation()
    {
        var (learning, episode) = CreateLearningWithoutProfile(EmployerType.NonLevy);

        learning.CalculateHiringGrantOnly(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        episode.EarningsProfile.Should().NotBeNull();
        episode.EarningsProfile!.IsApproved.Should().BeFalse();
        episode.UsingEarnAndPayCalc.Should().BeFalse();
    }

    [Test]
    public void Then_An_Eligible_Episode_Has_The_Grant_And_No_Other_Earnings()
    {
        var (learning, episode) = CreateLearningWithoutProfile(EmployerType.NonLevy);

        learning.CalculateHiringGrantOnly(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        var profile = episode.EarningsProfile!;
        profile.AdditionalPayments.Should().OnlyContain(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant);
        profile.AdditionalPayments.Select(x => x.DueDate).Should().BeEquivalentTo([StartDate.AddDays(89), StartDate.AddDays(364)]);
        profile.Instalments.Should().BeEmpty();
        profile.MathsAndEnglishCourses.Should().BeEmpty();
        profile.OnProgramTotal.Should().Be(0);
        profile.CompletionPayment.Should().Be(0);
    }

    [Test]
    public void Then_An_Episode_That_Already_Has_A_Profile_Cannot_Be_Calculated_Again()
    {
        var (learning, episode) = CreateLearningWithoutProfile(EmployerType.NonLevy);
        learning.CalculateHiringGrantOnly(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        var act = () => learning.CalculateHiringGrantOnly(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        act.Should().Throw<InvalidOperationException>();
    }

    private static (ApprenticeshipLearning, ApprenticeshipEpisode) CreateLearningWithoutProfile(EmployerType employerType)
    {
        var episodeKey = Guid.NewGuid();
        var entity = new ApprenticeshipLearningEntity
        {
            LearningKey = Guid.NewGuid(),
            DateOfBirth = new DateTime(2008, 1, 1),
            Episodes =
            [
                new ApprenticeshipEpisodeEntity
                {
                    Key = episodeKey,
                    EmployerType = employerType,
                    FundingBandMaximum = 15000,
                    UsingEarnAndPayCalc = true,
                    Prices = [new ApprenticeshipEpisodePriceEntity { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = StartDate, EndDate = new DateTime(2028, 9, 30), AgreedPrice = 12000 }],
                    PeriodsInLearning = [new ApprenticeshipPeriodInLearningEntity { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = StartDate, OriginalExpectedEndDate = new DateTime(2028, 9, 30) }]
                }
            ]
        };

        var learning = ApprenticeshipLearning.Get(entity);
        return (learning, learning.Episodes.Single());
    }
}
