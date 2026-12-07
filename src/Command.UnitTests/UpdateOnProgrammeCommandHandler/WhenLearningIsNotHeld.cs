using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;
using Handler = SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand.UpdateOnProgrammeCommandHandler;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.UpdateOnProgrammeCommandHandler;

[TestFixture]
public class WhenLearningIsNotHeld
{
    private static readonly DateTime Start = new(2026, 10, 1);
    private static readonly DateTime PlannedEnd = new(2028, 9, 30);

    private Mock<ILearningRepository> _repository = null!;
    private Mock<ILogger<Handler>> _logger = null!;
    private Mock<ISystemClockService> _systemClock = null!;
    private ApprenticeshipLearning? _added;
    private ApprenticeshipLearningEntity StoredLearning => (ApprenticeshipLearningEntity)_added!.GetModel();
    private ApprenticeshipEpisodeEntity StoredEpisode => StoredLearning.Episodes.Single();

    [SetUp]
    public void SetUp()
    {
        _added = null;
        _repository = new Mock<ILearningRepository>();
        _repository
            .Setup(x => x.Add(It.IsAny<ApprenticeshipLearning>()))
            .Callback<Domain.Models.BaseLearning<ApprenticeshipLearningEntity, ApprenticeshipEpisode>>(x => _added = (ApprenticeshipLearning)x)
            .Returns(Task.CompletedTask);
        _logger = new Mock<ILogger<Handler>>();
        _systemClock = new Mock<ISystemClockService>();
        _systemClock.Setup(x => x.UtcNow).Returns(new DateTime(2026, 12, 1));
    }

    [Test]
    public async Task ThenTheLearningIsCreatedFromTheApprovedLearningDetailsAndThePut()
    {
        var command = BuildCommand();
        command.Request.WithdrawalDate = new DateTime(2027, 1, 1);
        command.Request.CompletionDate = new DateTime(2027, 2, 2);
        command.Request.AchievementDate = new DateTime(2027, 3, 3);
        command.Request.PauseDate = new DateTime(2027, 4, 4);
        var details = command.Request.ApprovedLearningDetails!;

        await Handle(command);

        StoredLearning.LearningKey.Should().Be(command.LearningKey);
        StoredLearning.ApprovalsApprenticeshipId.Should().Be(details.ApprovalsApprenticeshipId);
        StoredLearning.Uln.Should().Be(details.Uln);
        StoredLearning.DateOfBirth.Should().Be(command.Request.DateOfBirth);
        StoredLearning.HasEHCP.Should().BeTrue();
        StoredLearning.IsCareLeaver.Should().BeTrue();
        StoredLearning.CareLeaverEmployerConsentGiven.Should().BeTrue();

        StoredEpisode.Key.Should().Be(command.Request.ApprenticeshipEpisodeKey);
        StoredEpisode.Ukprn.Should().Be(details.Ukprn);
        StoredEpisode.TrainingCode.Should().Be(details.TrainingCode);
        StoredEpisode.EmployerAccountId.Should().Be(details.EmployerAccountId);
        StoredEpisode.FundingEmployerAccountId.Should().Be(details.FundingAccountId);
        StoredEpisode.EmployerType.Should().Be(details.EmployerType);
        StoredEpisode.LegalEntityName.Should().BeEmpty();
        StoredEpisode.FundingBandMaximum.Should().Be(15000);
        StoredEpisode.FundingPlatform.Should().Be(FundingPlatform.SLD);
        StoredEpisode.UsingEarnAndPayCalc.Should().BeFalse();

        StoredEpisode.Prices
            .Select(x => (x.Key, x.StartDate, x.EndDate, x.AgreedPrice))
            .Should().BeEquivalentTo(command.Request.Prices.Select(x => (x.Key, x.StartDate, x.EndDate, x.TotalPrice)));
        StoredEpisode.PeriodsInLearning
            .Select(x => (x.StartDate, x.EndDate, x.OriginalExpectedEndDate))
            .Should().BeEquivalentTo(command.Request.PeriodsInLearning.Select(x => (x.StartDate, x.EndDate, x.OriginalExpectedEndDate)));

        StoredEpisode.WithdrawalDate.Should().Be(command.Request.WithdrawalDate);
        StoredEpisode.CompletionDate.Should().Be(command.Request.CompletionDate);
        StoredEpisode.AchievementDate.Should().Be(command.Request.AchievementDate);
        StoredEpisode.PauseDate.Should().Be(command.Request.PauseDate);
    }

    [Test]
    public async Task ThenAnEligibleLearnerIsApprovedWithTheHiringGrantWithoutAReleaseAndANewVersionIsReported()
    {
        var command = BuildCommand();

        var result = await Handle(command);

        var profile = StoredEpisode.EarningsProfile;
        profile.IsApproved.Should().BeTrue();
        profile.Instalments.Should().BeEmpty();
        profile.ApprenticeshipAdditionalPayments
            .Where(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant)
            .Select(x => x.DueDate)
            .Should().BeEquivalentTo([new DateTime(2026, 12, 29), new DateTime(2027, 9, 30)]);
        _added!.FlushEvents().Should().NotContain(x => x is ApprenticeshipPayableEarningsUpdatedEvent);
        result.HasNewEarningsProfileVersionBeenGenerated.Should().BeTrue();
    }

    [TestCase(EmployerType.Levy, null)]
    [TestCase(EmployerType.NonLevy, "2026-12-01")]
    public async Task ThenALearnerWithNoHiringGrantIsNotCreatedAndNoNewVersionIsReported(EmployerType employerType, DateTime? withdrawalDate)
    {
        var command = BuildCommand();
        command.Request.ApprovedLearningDetails!.EmployerType = employerType;
        command.Request.WithdrawalDate = withdrawalDate;
        if (withdrawalDate.HasValue)
        {
            command.Request.PeriodsInLearning.Single().EndDate = withdrawalDate;
        }

        var result = await Handle(command);

        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
        result.HasNewEarningsProfileVersionBeenGenerated.Should().BeFalse();
        _logger.Verify(x => x.Log(
            LogLevel.Warning,
            It.IsAny<EventId>(),
            It.IsAny<It.IsAnyType>(),
            It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Never);
    }

    [Test]
    public async Task ThenLearningSupportIsStoredWithoutEarnings()
    {
        var command = BuildCommand();
        command.Request.LearningSupport = [new LearningSupportItem { StartDate = Start, EndDate = new DateTime(2027, 3, 31) }];

        await Handle(command);

        StoredEpisode.EarningsProfile.ApprenticeshipAdditionalPayments
            .Where(x => x.AdditionalPaymentType == InstalmentTypes.LearningSupport)
            .Should().NotBeEmpty()
            .And.OnlyContain(x => x.Amount == 0m);
    }

    [Test]
    public async Task ThenAWarningIsLoggedForTheCreation()
    {
        var command = BuildCommand();

        await Handle(command);

        VerifyWarningLogged(command.LearningKey);
    }

    [Test]
    public async Task ThenWithoutApprovedLearningDetailsNothingIsCreatedAndAWarningIsLogged()
    {
        var command = BuildCommand();
        command.Request.ApprovedLearningDetails = null;

        var result = await Handle(command);

        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Never);
        result.HasNewEarningsProfileVersionBeenGenerated.Should().BeFalse();
        VerifyWarningLogged(command.LearningKey);
    }

    [Test]
    public async Task ThenApprovedLearningDetailsAreIgnoredForALearningAlreadyHeld()
    {
        var command = BuildCommand();
        var held = HeldLearning(command);
        _repository.Setup(x => x.GetApprenticeshipLearning(command.LearningKey)).ReturnsAsync(held);
        command.Request.ApprovedLearningDetails!.EmployerType = EmployerType.Levy;
        command.Request.ApprovedLearningDetails.EmployerAccountId = 999;

        await Handle(command);

        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
        _repository.Verify(x => x.Update(held), Times.Once);
        var episode = held.Episodes.Single();
        episode.EmployerType.Should().Be(EmployerType.NonLevy);
        episode.EmployerAccountId.Should().Be(1001);
    }

    private Task<UpdateOnProgrammeResult> Handle(UpdateOnProgrammeCommand.UpdateOnProgrammeCommand command) =>
        new Handler(_logger.Object, _repository.Object, new LearningFactory(), _systemClock.Object, new EmployerHiringGrantConfiguration { StartDate = Start })
            .Handle(command);

    private void VerifyWarningLogged(Guid learningKey) =>
        _logger.Verify(x => x.Log(
            LogLevel.Warning,
            It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains(learningKey.ToString())),
            It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);

    private ApprenticeshipLearning HeldLearning(UpdateOnProgrammeCommand.UpdateOnProgrammeCommand command)
    {
        var request = command.Request;
        var learning = new LearningFactory().CreateNewUnapprovedApprenticeship(new CreateUnapprovedApprenticeshipLearningRequest
        {
            LearningKey = command.LearningKey,
            EpisodeKey = request.ApprenticeshipEpisodeKey,
            ApprovalsApprenticeshipId = 800001,
            Learner = new DraftApprenticeshipLearner { Uln = "1000000001", DateOfBirth = request.DateOfBirth, Care = new DraftCare() },
            OnProgramme = new DraftApprenticeshipOnProgramme
            {
                Ukprn = 10005077,
                TrainingCode = "91",
                EmployerAccountId = 1001,
                FundingEmployerAccountId = 2002,
                LegalEntityName = string.Empty,
                EmployerType = EmployerType.NonLevy
            },
            Prices = request.Prices,
            PeriodsInLearning = []
        }, 15000, FundingPlatform.SLD);
        learning.CalculateHiringGrantOnly(request.ApprenticeshipEpisodeKey, Start, _systemClock.Object);
        learning.ApproveWithoutReleasing(request.ApprenticeshipEpisodeKey, 1001, 2002);
        return learning;
    }

    private static UpdateOnProgrammeCommand.UpdateOnProgrammeCommand BuildCommand()
    {
        var request = new UpdateOnProgrammeRequest
        {
            ApprenticeshipEpisodeKey = Guid.NewGuid(),
            DateOfBirth = new DateTime(2008, 5, 6),
            FundingBandMaximum = 15000,
            IncludesFundingBandMaximumUpdate = true,
            Prices = [new LearningEpisodePrice { Key = Guid.NewGuid(), StartDate = Start, EndDate = PlannedEnd, TrainingPrice = 9600, EndPointAssessmentPrice = 2400, TotalPrice = 12000 }],
            PeriodsInLearning = [new PeriodInLearningItem { StartDate = Start, OriginalExpectedEndDate = PlannedEnd }],
            Care = new Care { HasEHCP = true, IsCareLeaver = true, CareLeaverEmployerConsentGiven = true },
            ApprovedLearningDetails = new ApprovedLearningDetails
            {
                ApprovalsApprenticeshipId = 800001,
                Uln = "1000000001",
                Ukprn = 10005077,
                TrainingCode = "91",
                EmployerAccountId = 1001,
                FundingAccountId = 2002,
                EmployerType = EmployerType.NonLevy
            }
        };

        return new UpdateOnProgrammeCommand.UpdateOnProgrammeCommand(Guid.NewGuid(), request);
    }
}
