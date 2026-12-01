using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;
using LegacyCommand = SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand.CreateApprovedLegacyLearningCommand;
using LegacyHandler = SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand.CreateApprovedLegacyLearningCommandHandler;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.CreateApprovedLegacyLearningCommandHandler;

[TestFixture]
public class WhenCreatingApprovedLegacyLearning
{
    private static readonly DateTime Start = new(2026, 10, 1);
    private static readonly DateTime PlannedEnd = new(2028, 9, 30);

    private Mock<ILearningRepository> _repository = null!;
    private ApprenticeshipLearning? _added;
    private ApprenticeshipLearningEntity StoredLearning => (ApprenticeshipLearningEntity)_added!.GetModel();
    private ApprenticeshipEpisodeEntity StoredEpisode => StoredLearning.Episodes.Single();

    [SetUp]
    public void Setup()
    {
        _added = null;
        _repository = new Mock<ILearningRepository>();
        _repository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearning>()))
            .Callback<Domain.Models.BaseLearning<ApprenticeshipLearningEntity, ApprenticeshipEpisode>>(x => _added = (ApprenticeshipLearning)x)
            .Returns(Task.CompletedTask);
    }

    [Test]
    public async Task Then_The_Learning_Is_Stored()
    {
        var command = BuildCommand();

        await Handle(command);

        StoredLearning.LearningKey.Should().Be(command.LearningKey);
        StoredLearning.ApprovalsApprenticeshipId.Should().Be(command.ApprovalsApprenticeshipId);
        StoredLearning.Uln.Should().Be(command.Uln);
        StoredLearning.DateOfBirth.Should().Be(command.DateOfBirth);
    }

    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    public async Task Then_The_Care_Details_Are_Stored(bool hasEhcp, bool isCareLeaver, bool consentGiven)
    {
        await Handle(BuildCommand(hasEhcp: hasEhcp, isCareLeaver: isCareLeaver, consentGiven: consentGiven));

        StoredLearning.HasEHCP.Should().Be(hasEhcp);
        StoredLearning.IsCareLeaver.Should().Be(isCareLeaver);
        StoredLearning.CareLeaverEmployerConsentGiven.Should().Be(consentGiven);
    }

    [TestCase(EmployerType.Levy)]
    [TestCase(EmployerType.NonLevy)]
    public async Task Then_The_Episode_Is_Stored(EmployerType employerType)
    {
        var command = BuildCommand(employerType: employerType);

        await Handle(command);

        StoredEpisode.Key.Should().Be(command.EpisodeKey);
        StoredEpisode.LearningKey.Should().Be(command.LearningKey);
        StoredEpisode.Ukprn.Should().Be(command.Ukprn);
        StoredEpisode.TrainingCode.Should().Be(command.TrainingCode);
        StoredEpisode.EmployerAccountId.Should().Be(command.EmployerAccountId);
        StoredEpisode.FundingEmployerAccountId.Should().Be(command.FundingAccountId);
        StoredEpisode.LegalEntityName.Should().Be(command.LegalEntityName);
        StoredEpisode.EmployerType.Should().Be(employerType);
        StoredEpisode.FundingBandMaximum.Should().Be(0);
        StoredEpisode.FundingPlatform.Should().Be(Types.FundingPlatform.SLD);
        StoredEpisode.UsingEarnAndPayCalc.Should().BeFalse();
    }

    [Test]
    public async Task Then_The_Dates_Are_Stored()
    {
        var command = BuildCommand(
            withdrawalDate: new DateTime(2027, 1, 1),
            completionDate: new DateTime(2027, 2, 2),
            achievementDate: new DateTime(2027, 3, 3),
            pauseDate: new DateTime(2027, 4, 4));

        await Handle(command);

        StoredEpisode.WithdrawalDate.Should().Be(command.WithdrawalDate);
        StoredEpisode.CompletionDate.Should().Be(command.CompletionDate);
        StoredEpisode.AchievementDate.Should().Be(command.AchievementDate);
        StoredEpisode.PauseDate.Should().Be(command.PauseDate);
    }

    [Test]
    public async Task Then_The_Prices_Are_Stored()
    {
        var command = BuildCommand(prices: TwoPrices());

        await Handle(command);

        StoredEpisode.Prices
            .Select(x => (x.Key, x.StartDate, x.EndDate, x.AgreedPrice))
            .Should().BeEquivalentTo(command.Prices.Select(x => (x.Key, x.StartDate, x.EndDate, x.TotalPrice)));
    }

    [Test]
    public async Task Then_An_Approved_Earnings_Profile_With_No_Earnings_Is_Stored()
    {
        await Handle(BuildCommand());

        var profile = StoredEpisode.EarningsProfile;
        profile.IsApproved.Should().BeTrue();
        profile.OnProgramTotal.Should().Be(0);
        profile.CompletionPayment.Should().Be(0);
        profile.Instalments.Should().BeEmpty();
        profile.ApprenticeshipAdditionalPayments.Should().BeEmpty();
        profile.EnglishAndMathsCourses.Should().BeEmpty();
    }

    [Test]
    public async Task Then_No_Release_To_Payments_Is_Requested_When_There_Is_No_Learner_Ref()
    {
        await Handle(BuildCommand(learnerRef: string.Empty));

        _added!.FlushEvents().Should().NotContain(x => x is ApprenticeshipPayableEarningsUpdatedEvent);
    }

    [Test]
    public async Task Then_There_Is_One_Open_Period_In_Learning_When_There_Are_No_Breaks()
    {
        await Handle(BuildCommand(prices: TwoPrices()));

        StoredPeriods().Should().Equal((Start, null, PlannedEnd));
    }

    [TestCase("2027-06-01", null, null, "2027-06-01")]
    [TestCase(null, "2027-07-01", null, "2027-07-01")]
    [TestCase(null, null, "2027-08-01", "2027-08-01")]
    [TestCase("2027-08-01", "2027-07-01", "2027-06-01", "2027-08-01")]
    [TestCase(null, "2027-07-01", "2027-06-01", "2027-07-01")]
    public async Task Then_The_Last_Period_In_Learning_Ends_At_The_Pause_Then_Withdrawal_Then_Completion(
        DateTime? pauseDate, DateTime? withdrawalDate, DateTime? completionDate, DateTime expectedEnd)
    {
        await Handle(BuildCommand(pauseDate: pauseDate, withdrawalDate: withdrawalDate, completionDate: completionDate));

        StoredPeriods().Should().Equal((Start, expectedEnd, PlannedEnd));
    }

    [Test]
    public async Task Then_Each_Break_Splits_The_Periods_In_Learning_Whatever_Order_They_Arrive_In()
    {
        var withdrawalDate = new DateTime(2028, 3, 15);
        var firstBreak = new LearningEpisodeBreakInLearning
        {
            StartDate = new DateTime(2027, 2, 1), EndDate = new DateTime(2027, 2, 28), PriorPeriodExpectedEndDate = new DateTime(2028, 7, 31)
        };
        var secondBreak = new LearningEpisodeBreakInLearning
        {
            StartDate = new DateTime(2027, 8, 1), EndDate = new DateTime(2027, 9, 30), PriorPeriodExpectedEndDate = new DateTime(2028, 8, 31)
        };

        await Handle(BuildCommand(withdrawalDate: withdrawalDate, breaks: [secondBreak, firstBreak]));

        StoredPeriods().Should().Equal(
            (Start, new DateTime(2027, 1, 31), firstBreak.PriorPeriodExpectedEndDate),
            (new DateTime(2027, 3, 1), new DateTime(2027, 7, 31), secondBreak.PriorPeriodExpectedEndDate),
            (new DateTime(2027, 10, 1), withdrawalDate, PlannedEnd));
    }

    [Test]
    public async Task Then_Nothing_Is_Changed_When_Earnings_Already_Has_The_Learning()
    {
        var command = BuildCommand();
        await Handle(command);
        _repository.Setup(x => x.GetApprenticeshipLearning(command.LearningKey)).ReturnsAsync(_added);
        _repository.Invocations.Clear();

        await Handle(command);

        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [Test]
    public async Task Then_An_Event_Without_Prices_Is_Rejected_Naming_The_Episode()
    {
        var command = BuildCommand(prices: []);

        var act = () => Handle(command);

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage($"No prices were supplied*{command.EpisodeKey}*");
    }

    private Task Handle(LegacyCommand command) =>
        new LegacyHandler(new LearningFactory(), _repository.Object, Mock.Of<ILogger<LegacyHandler>>()).Handle(command);

    private IEnumerable<(DateTime, DateTime?, DateTime)> StoredPeriods()
    {
        StoredEpisode.PeriodsInLearning.Should().OnlyContain(x => x.EpisodeKey == StoredEpisode.Key);

        return StoredEpisode.PeriodsInLearning
            .OrderBy(x => x.StartDate)
            .Select(x => (x.StartDate, x.EndDate, x.OriginalExpectedEndDate));
    }

    private static List<LearningEpisodePrice> TwoPrices() =>
    [
        new() { Key = Guid.NewGuid(), StartDate = new DateTime(2027, 5, 1), EndDate = PlannedEnd, TotalPrice = 12000 },
        new() { Key = Guid.NewGuid(), StartDate = Start, EndDate = new DateTime(2027, 4, 30), TotalPrice = 10000 }
    ];

    private static LegacyCommand BuildCommand(
        string learnerRef = "",
        EmployerType employerType = EmployerType.Levy,
        List<LearningEpisodePrice>? prices = null,
        DateTime? withdrawalDate = null,
        DateTime? completionDate = null,
        DateTime? achievementDate = null,
        DateTime? pauseDate = null,
        bool hasEhcp = false,
        bool isCareLeaver = false,
        bool consentGiven = false,
        List<LearningEpisodeBreakInLearning>? breaks = null) => new()
    {
        LearnerKey = Guid.NewGuid(),
        LearningKey = Guid.NewGuid(),
        EpisodeKey = Guid.NewGuid(),
        ApprovalsApprenticeshipId = 123456,
        Uln = "1000000001",
        DateOfBirth = new DateTime(2008, 5, 6),
        LearnerRef = learnerRef,
        Ukprn = 10005080,
        TrainingCode = "91",
        EmployerAccountId = 111,
        FundingAccountId = 222,
        LegalEntityName = "Legal Entity",
        EmployerType = employerType,
        Prices = prices ?? [new LearningEpisodePrice { Key = Guid.NewGuid(), StartDate = Start, EndDate = PlannedEnd, TotalPrice = 10000 }],
        WithdrawalDate = withdrawalDate,
        CompletionDate = completionDate,
        AchievementDate = achievementDate,
        PauseDate = pauseDate,
        HasEHCP = hasEhcp,
        IsCareLeaver = isCareLeaver,
        CareLeaverEmployerConsentGiven = consentGiven,
        BreaksInLearning = breaks ?? []
    };
}
