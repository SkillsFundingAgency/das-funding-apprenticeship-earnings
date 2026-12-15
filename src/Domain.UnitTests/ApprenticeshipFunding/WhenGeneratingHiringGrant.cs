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
public class WhenGeneratingHiringGrant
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
    public void Then_The_Grant_Rows_Are_Added_For_A_Non_Levy_Eligible_Episode()
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy);

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Select(x => x.DueDate).Should().Equal(new DateTime(2026, 12, 29), new DateTime(2027, 9, 30));
    }

    [Test]
    public void Then_The_Second_Grant_Is_Due_On_Day_242_For_A_Foundation_Apprenticeship()
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e => e.LearningType = LearningType.FoundationApprenticeship);

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Select(x => x.DueDate).Should().Equal(new DateTime(2026, 12, 29), new DateTime(2027, 5, 30));
        GrantsOf(episode).Should().OnlyContain(x => x.Amount == 1000m);
    }

    [TestCase(240, 1)]
    [TestCase(241, 2)]
    public void Then_Only_Grants_Due_By_A_Withdrawal_Are_Earned_For_A_Foundation_Apprenticeship(int daysFromStart, int expectedGrants)
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e =>
        {
            e.LearningType = LearningType.FoundationApprenticeship;
            e.WithdrawalDate = StartDate.AddDays(daysFromStart);
        });

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().HaveCount(expectedGrants);
    }

    [Test]
    public void Then_No_Grant_Rows_Are_Added_For_A_Levy_Episode()
    {
        var (learning, episode) = CreateLearning(EmployerType.Levy);

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().BeEmpty();
    }

    [Test]
    public void Then_Generating_Twice_Does_Not_Duplicate_The_Grant()
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy);

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);
        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().HaveCount(2);
    }

    [Test]
    public void Then_The_Grant_Survives_A_Recalculation_Of_The_Earnings()
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy);
        learning.Calculate(_systemClock.Object, "{}", episode.EpisodeKey, initialGenerationIsApproved: false);
        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        learning.Calculate(_systemClock.Object, "{}", episode.EpisodeKey, initialGenerationIsApproved: false);

        GrantsOf(episode).Should().HaveCount(2);
    }

    [TestCase(88, 0)]
    [TestCase(89, 1)]
    [TestCase(363, 1)]
    [TestCase(364, 2)]
    public void Then_Only_Grants_Due_By_A_Withdrawal_Are_Earned(int daysFromStart, int expectedGrants)
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e => e.WithdrawalDate = StartDate.AddDays(daysFromStart));

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().HaveCount(expectedGrants);
    }

    [TestCase(88, 0)]
    [TestCase(89, 1)]
    [TestCase(363, 1)]
    [TestCase(364, 2)]
    public void Then_Only_Grants_Due_By_A_Pause_Are_Earned(int daysFromStart, int expectedGrants)
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e => e.PauseDate = StartDate.AddDays(daysFromStart));

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().HaveCount(expectedGrants);
    }

    [TestCase(88, 0)]
    [TestCase(89, 1)]
    [TestCase(363, 1)]
    [TestCase(364, 2)]
    public void Then_Only_Grants_Due_By_Completion_Are_Earned(int daysFromStart, int expectedGrants)
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e => e.CompletionDate = StartDate.AddDays(daysFromStart));

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().HaveCount(expectedGrants);
    }

    [Test]
    public void Then_The_Due_Dates_Move_By_The_Length_Of_A_Break_In_Learning()
    {
        // 41 day break
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e =>
        {
            e.PeriodsInLearning[0].EndDate = StartDate.AddDays(29);
            e.PeriodsInLearning.Add(new ApprenticeshipPeriodInLearningEntity { Key = Guid.NewGuid(), EpisodeKey = e.Key, StartDate = StartDate.AddDays(71), OriginalExpectedEndDate = new DateTime(2028, 9, 30) });
        });

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Select(x => x.DueDate).Should().Equal(StartDate.AddDays(130), StartDate.AddDays(405));
    }

    [Test]
    public void Then_The_Planned_End_Date_Does_Not_Limit_The_Grant()
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e =>
        {
            e.Prices[0].EndDate = StartDate.AddDays(30);
            e.PeriodsInLearning[0].OriginalExpectedEndDate = StartDate.AddDays(30);
        });

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().HaveCount(2);
    }

    [Test]
    public void Then_No_Grant_Rows_Are_Added_For_A_Removed_Episode()
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy, e => e.IsRemoved = true);

        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Should().BeEmpty();
    }

    [Test]
    public void Then_Grants_No_Longer_Earned_Are_Removed_When_Generated_Again()
    {
        var (learning, episode) = CreateLearning(EmployerType.NonLevy);
        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        episode.UpdatePause(StartDate.AddDays(100));
        learning.GenerateHiringGrant(episode.EpisodeKey, EligibleFrom, _systemClock.Object);

        GrantsOf(episode).Select(x => x.DueDate).Should().Equal(StartDate.AddDays(89));
    }

    private static System.Collections.Generic.List<Domain.Models.Apprenticeship.AdditionalPayment> GrantsOf(ApprenticeshipEpisode episode) =>
        episode.EarningsProfile!.AdditionalPayments.Where(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant).OrderBy(x => x.DueDate).ToList();

    private static (ApprenticeshipLearning, ApprenticeshipEpisode) CreateLearning(EmployerType employerType, Action<ApprenticeshipEpisodeEntity>? configureEpisode = null)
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
                    Prices = [new ApprenticeshipEpisodePriceEntity { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2028, 9, 30), AgreedPrice = 12000 }],
                    PeriodsInLearning = [new ApprenticeshipPeriodInLearningEntity { Key = Guid.NewGuid(), EpisodeKey = episodeKey, StartDate = new DateTime(2026, 10, 1), OriginalExpectedEndDate = new DateTime(2028, 9, 30) }],
                    EarningsProfile = new ApprenticeshipEarningsProfileEntity
                    {
                        EarningsProfileId = Guid.NewGuid(),
                        EpisodeKey = episodeKey,
                        CalculationData = "{}",
                        Instalments = [],
                        ApprenticeshipAdditionalPayments = [],
                        EnglishAndMathsCourses = []
                    }
                }
            ]
        };

        configureEpisode?.Invoke(entity.Episodes.Single());

        var learning = ApprenticeshipLearning.Get(entity);
        return (learning, learning.Episodes.Single());
    }
}
