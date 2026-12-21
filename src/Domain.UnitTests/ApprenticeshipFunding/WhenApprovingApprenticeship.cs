using System;
using System.Linq;
using AutoFixture;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.TestHelpers;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.UnitTests.ApprenticeshipFunding;

[TestFixture]
public class WhenApprovingApprenticeship
{
    private Fixture _fixture;
    private Mock<ISystemClockService> _mockSystemClock;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _mockSystemClock = new Mock<ISystemClockService>();
        _mockSystemClock.Setup(x => x.UtcNow).Returns(new DateTime(2021, 8, 30));
    }

    [Test]
    public void ThenTheEpisodeEarningsProfileIsApproved()
    {
        var apprenticeship = _fixture.CreateLearning();
        apprenticeship.Calculate(_mockSystemClock.Object, string.Empty);
        var episode = apprenticeship.Episodes.Single();

        apprenticeship.Approve(
            episode.EpisodeKey,
            _fixture.Create<long>(),
            _fixture.Create<long>(),
            _fixture.Create<Guid>(),
            _fixture.Create<string>());

        episode.EarningsProfile!.IsApproved.Should().BeTrue();
    }

    [Test]
    public void ThenTheEmployerAccountIdAndFundingEmployerAccountIdAreSet()
    {
        var apprenticeship = _fixture.CreateLearning();
        apprenticeship.Calculate(_mockSystemClock.Object, string.Empty);
        var episode = apprenticeship.Episodes.Single();

        var employerAccountId = _fixture.Create<long>();
        var fundingAccountId = _fixture.Create<long>();

        apprenticeship.Approve(
            episode.EpisodeKey,
            employerAccountId,
            fundingAccountId,
            _fixture.Create<Guid>(),
            _fixture.Create<string>());

        episode.EmployerAccountId.Should().Be(employerAccountId);
        episode.FundingEmployerAccountId.Should().Be(fundingAccountId);
    }

    [Test]
    public void ThenApprenticeshipPayableEarningsUpdatedEventIsQueuedWhenLearnerRefIsPresent()
    {
        var apprenticeship = _fixture.CreateLearning(fundingPlatform: FundingPlatform.DAS);
        apprenticeship.Calculate(_mockSystemClock.Object, string.Empty);
        var episode = apprenticeship.Episodes.Single();
        apprenticeship.FlushEvents();

        var employerAccountId = _fixture.Create<long>();
        var fundingAccountId = _fixture.Create<long>();
        var learnerKey = _fixture.Create<Guid>();
        var learnerRef = _fixture.Create<string>();

        apprenticeship.Approve(
            episode.EpisodeKey,
            employerAccountId,
            fundingAccountId,
            learnerKey,
            learnerRef);

        var @event = apprenticeship.FlushEvents().OfType<ApprenticeshipPayableEarningsUpdatedEvent>().Single();

        @event.LearningKey.Should().Be(apprenticeship.LearningKey);
        @event.LearnerKey.Should().Be(learnerKey);
        @event.LearnerRef.Should().Be(learnerRef);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void ThenApprenticeshipPayableEarningsUpdatedEventIsNotQueuedWhenLearnerRefIsAbsent(string? learnerRef)
    {
        var apprenticeship = _fixture.CreateLearning();
        apprenticeship.Calculate(_mockSystemClock.Object, string.Empty);
        var episode = apprenticeship.Episodes.Single();
        apprenticeship.FlushEvents();

        apprenticeship.Approve(
            episode.EpisodeKey,
            _fixture.Create<long>(),
            _fixture.Create<long>(),
            _fixture.Create<Guid>(),
            learnerRef!);

        var events = apprenticeship.FlushEvents();
        events.OfType<ApprenticeshipPayableEarningsUpdatedEvent>().Should().BeEmpty();
    }

    [Test]
    public void ThenApprenticeshipPayableEarningsUpdatedEventIsNotQueuedWhenNotOptedInToPaymentsAndThereIsNoHiringGrant()
    {
        var apprenticeship = _fixture.CreateLearning(fundingPlatform: FundingPlatform.SLD);
        apprenticeship.Calculate(_mockSystemClock.Object, string.Empty, initialGenerationIsApproved: false);
        var episode = apprenticeship.Episodes.Single();
        episode.EarningsProfile!.AdditionalPayments.Should().NotContain(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant);
        apprenticeship.FlushEvents();

        apprenticeship.Approve(
            episode.EpisodeKey,
            _fixture.Create<long>(),
            _fixture.Create<long>(),
            _fixture.Create<Guid>(),
            _fixture.Create<string>());

        apprenticeship.FlushEvents().OfType<ApprenticeshipPayableEarningsUpdatedEvent>().Should().BeEmpty();
        episode.EarningsProfile!.IsApproved.Should().BeTrue();
    }

    [Test]
    public void ThenApprenticeshipPayableEarningsUpdatedEventIsQueuedWhenNotOptedInToPaymentsAndThereIsAHiringGrant()
    {
        var startDate = new DateTime(2026, 10, 1);
        var episodeKey = Guid.NewGuid();
        var apprenticeship = ApprenticeshipLearning.Get(new ApprenticeshipLearningEntity
        {
            LearningKey = Guid.NewGuid(),
            DateOfBirth = new DateTime(2008, 1, 1),
            Episodes =
            [
                new ApprenticeshipEpisodeEntity
                {
                    Key = episodeKey,
                    EmployerType = EmployerType.NonLevy,
                    FundingPlatform = FundingPlatform.SLD,
                    FundingBandMaximum = 15000,
                    Prices = [new ApprenticeshipEpisodePriceEntity { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = startDate, EndDate = new DateTime(2028, 9, 30), AgreedPrice = 12000 }],
                    PeriodsInLearning = [new ApprenticeshipPeriodInLearningEntity { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = startDate, OriginalExpectedEndDate = new DateTime(2028, 9, 30) }]
                }
            ]
        });
        apprenticeship.CalculateHiringGrantOnly(episodeKey, startDate, _mockSystemClock.Object);
        var episode = apprenticeship.Episodes.Single();
        episode.EarningsProfile!.AdditionalPayments.Should().Contain(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant);
        apprenticeship.FlushEvents();

        apprenticeship.Approve(
            episode.EpisodeKey,
            _fixture.Create<long>(),
            _fixture.Create<long>(),
            _fixture.Create<Guid>(),
            _fixture.Create<string>());

        apprenticeship.FlushEvents().OfType<ApprenticeshipPayableEarningsUpdatedEvent>().Should().ContainSingle();
    }

    [Test]
    public void ThenApprovingWithoutReleasingApprovesTheEarningsProfileAndSetsTheAccounts()
    {
        var apprenticeship = _fixture.CreateLearning();
        apprenticeship.Calculate(_mockSystemClock.Object, string.Empty, initialGenerationIsApproved: false);
        var episode = apprenticeship.Episodes.Single();
        episode.EarningsProfile!.IsApproved.Should().BeFalse();

        var employerAccountId = _fixture.Create<long>();
        var fundingAccountId = _fixture.Create<long>();

        apprenticeship.ApproveWithoutReleasing(episode.EpisodeKey, employerAccountId, fundingAccountId);

        episode.EarningsProfile!.IsApproved.Should().BeTrue();
        episode.EmployerAccountId.Should().Be(employerAccountId);
        episode.FundingEmployerAccountId.Should().Be(fundingAccountId);
    }

    [Test]
    public void ThenApprovingWithoutReleasingQueuesNoApprenticeshipPayableEarningsUpdatedEvent()
    {
        var apprenticeship = _fixture.CreateLearning();
        apprenticeship.Calculate(_mockSystemClock.Object, string.Empty);
        var episode = apprenticeship.Episodes.Single();
        apprenticeship.FlushEvents();

        apprenticeship.ApproveWithoutReleasing(episode.EpisodeKey, _fixture.Create<long>(), _fixture.Create<long>());

        apprenticeship.FlushEvents().OfType<ApprenticeshipPayableEarningsUpdatedEvent>().Should().BeEmpty();
    }
}
