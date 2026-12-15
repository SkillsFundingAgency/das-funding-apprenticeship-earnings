using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.CreateUnapprovedApprenticeshipLearningCommandHandler;

[TestFixture]
public class WhenCreatingUnapprovedApprenticeshipLearning
{
    private readonly Fixture _fixture = new();
    private Mock<ILogger<SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommandHandler>> _logger = null!;
    private Mock<ILearningRepository> _repository = null!;
    private Mock<ISystemClockService> _systemClock = null!;
    private ILearningFactory _learningFactory = null!;
    private ApprenticeshipOptInConfiguration _apprenticeshipOptInConfiguration = null!;

    [SetUp]
    public void Setup()
    {
        _logger = new Mock<ILogger<SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommandHandler>>();
        _repository = new Mock<ILearningRepository>();
        _systemClock = new Mock<ISystemClockService>();
        _learningFactory = new LearningFactory();
        _apprenticeshipOptInConfiguration = new ApprenticeshipOptInConfiguration
        {
            StartDate = new DateTime(2020, 1, 1),
            EarningsOptedInProviders = [12345678],
            PaymentsOptedInProviders = [12345678]
        };

        _systemClock.Setup(x => x.UtcNow).Returns(DateTime.UtcNow);
    }

    [Test]
    public async Task Then_New_Draft_Learning_Is_Added_When_Learning_Does_Not_Exist()
    {
        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync((ApprenticeshipLearning?)null);

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Add(It.Is<ApprenticeshipLearning>(l =>
            l.HasEpisode(request.EpisodeKey) &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile != null &&
            !l.GetEpisode(request.EpisodeKey).EarningsProfile!.IsApproved &&
            l.GetEpisode(request.EpisodeKey).FundingPlatform == Types.FundingPlatform.DAS)), Times.Once);
        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Once);
    }

    [TestCase(true, true, TestName = "Then_New_Draft_Learning_Is_Stored_Without_Earnings_When_Not_A_New_Apprenticeship_Learner(opted in)")]
    [TestCase(false, true, TestName = "Then_New_Draft_Learning_Is_Stored_Without_Earnings_When_Not_A_New_Apprenticeship_Learner(StartDate not opted in)")]
    [TestCase(true, false, TestName = "Then_New_Draft_Learning_Is_Stored_Without_Earnings_When_Not_A_New_Apprenticeship_Learner(Provider not opted in)")]
    public async Task Then_New_Draft_Learning_Is_Stored_Without_Earnings_When_Not_A_New_Apprenticeship_Learner(bool startDateOptedIn, bool providerOptedIn)
    {
        _apprenticeshipOptInConfiguration.StartDate = startDateOptedIn ? new DateTime(2020, 1, 1) : new DateTime(2030, 1, 1);
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = providerOptedIn ? [12345678] : [];

        var request = BuildRequest();
        request.IsNewApprenticeshipLearner = false;

        var learning = await HandleNewLearning(request);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeFalse();
        episode.FundingPlatform.Should().Be(Types.FundingPlatform.SLD);
        episode.IsApproved.Should().BeFalse();
        HasNoEarningsButStoredEnglishMathsAndLearningSupport(episode).Should().BeTrue();
        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [Test]
    public async Task Then_Draft_Of_A_Learner_Who_Is_Not_New_Stays_Without_Earnings_When_Submitted_Again()
    {
        var request = BuildRequest();
        request.IsNewApprenticeshipLearner = false;

        var learning = await HandleNewLearning(request);
        await Handle(request, learning);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeFalse();
        episode.FundingPlatform.Should().Be(Types.FundingPlatform.SLD);
        HasNoEarningsButStoredEnglishMathsAndLearningSupport(episode).Should().BeTrue();
        _repository.Verify(x => x.Update(learning), Times.Once);
    }

    [Test]
    public async Task Then_New_Draft_Learning_Has_SLD_FundingPlatform_When_Provider_Not_Opted_Into_Payments()
    {
        _apprenticeshipOptInConfiguration.PaymentsOptedInProviders = [];

        var request = BuildRequest();
        request.IsNewApprenticeshipLearner = true;
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync((ApprenticeshipLearning?)null);

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Add(It.Is<ApprenticeshipLearning>(l =>
            l.GetEpisode(request.EpisodeKey).FundingPlatform == Types.FundingPlatform.SLD)), Times.Once);
    }

    [Test]
    public async Task Then_Existing_Learning_Is_Updated_When_Episode_Exists()
    {
        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.SLD);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync(existingLearning);

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Update(It.Is<ApprenticeshipLearning>(l =>
            l.HasEpisode(request.EpisodeKey) &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile != null &&
            !l.GetEpisode(request.EpisodeKey).EarningsProfile!.IsApproved)), Times.Once);
        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [Test]
    public async Task Then_New_Episode_Is_Added_When_Learning_Exists_But_Episode_Is_New()
    {
        var existingRequest = BuildRequest();
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(existingRequest, 10000, Types.FundingPlatform.SLD);

        var request = BuildRequest();
        request.LearningKey = existingRequest.LearningKey;
        request.EpisodeKey = Guid.NewGuid();

        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync(existingLearning);

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Update(It.Is<ApprenticeshipLearning>(l =>
            l.HasEpisode(existingRequest.EpisodeKey) &&
            l.HasEpisode(request.EpisodeKey) &&
            l.GetEpisode(request.EpisodeKey).FundingPlatform == Types.FundingPlatform.SLD)), Times.Once);
        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [TestCase(Types.LearningType.Apprenticeship)]
    [TestCase(Types.LearningType.FoundationApprenticeship)]
    public async Task Then_The_Learning_Type_Is_Stored_On_A_New_Learning(Types.LearningType learningType)
    {
        var request = BuildRequest();
        request.OnProgramme.LearningType = learningType;

        var learning = await HandleNewLearning(request);

        learning.GetEpisode(request.EpisodeKey).LearningType.Should().Be(learningType);
    }

    [Test]
    public async Task Then_The_Learning_Type_Is_Stored_On_A_New_Episode_Of_An_Existing_Learning()
    {
        var existingRequest = BuildRequest();
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(existingRequest, 10000, Types.FundingPlatform.SLD);

        var request = BuildRequest();
        request.LearningKey = existingRequest.LearningKey;
        request.EpisodeKey = Guid.NewGuid();
        request.OnProgramme.LearningType = Types.LearningType.FoundationApprenticeship;

        await Handle(request, existingLearning);

        existingLearning.GetEpisode(existingRequest.EpisodeKey).LearningType.Should().Be(Types.LearningType.Apprenticeship);
        existingLearning.GetEpisode(request.EpisodeKey).LearningType.Should().Be(Types.LearningType.FoundationApprenticeship);
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task Then_The_Learning_Type_Is_Updated_On_An_Existing_Episode(bool optedIn)
    {
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = optedIn ? [12345678] : [];

        var request = BuildRequest();
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.SLD);
        request.OnProgramme.LearningType = Types.LearningType.FoundationApprenticeship;

        await Handle(request, existingLearning);

        existingLearning.GetEpisode(request.EpisodeKey).LearningType.Should().Be(Types.LearningType.FoundationApprenticeship);
    }

    [TestCase(false, true, TestName = "Then_New_Episode_Is_Stored_Without_Earnings_When_OptIn_Criteria_Not_Met(StartDate not opted in)")]
    [TestCase(true, false, TestName = "Then_New_Episode_Is_Stored_Without_Earnings_When_OptIn_Criteria_Not_Met(Provider not opted in)")]
    public async Task Then_New_Episode_Is_Stored_Without_Earnings_When_OptIn_Criteria_Not_Met(bool startDateOptedIn, bool providerOptedIn)
    {
        _apprenticeshipOptInConfiguration.StartDate = startDateOptedIn ? new DateTime(2020, 1, 1) : new DateTime(2030, 1, 1);
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = providerOptedIn ? [12345678] : [];

        var existingRequest = BuildRequest();
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(existingRequest, 10000, Types.FundingPlatform.SLD);

        var request = BuildRequest();
        request.LearningKey = existingRequest.LearningKey;
        request.EpisodeKey = Guid.NewGuid();

        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync(existingLearning);

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Update(It.Is<ApprenticeshipLearning>(l =>
            l.HasEpisode(existingRequest.EpisodeKey) &&
            l.GetEpisode(existingRequest.EpisodeKey).UsingEarnAndPayCalc &&
            l.HasEpisode(request.EpisodeKey) &&
            !l.GetEpisode(request.EpisodeKey).UsingEarnAndPayCalc &&
            l.GetEpisode(request.EpisodeKey).FundingPlatform == Types.FundingPlatform.SLD &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile != null &&
            !l.GetEpisode(request.EpisodeKey).EarningsProfile!.IsApproved &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile!.Instalments.Count == 0)), Times.Once);
        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [TestCase(false, true, TestName = "Then_New_Draft_Learning_Is_Stored_Without_Earnings_When_OptIn_Criteria_Not_Met(StartDate not opted in)")]
    [TestCase(true, false, TestName = "Then_New_Draft_Learning_Is_Stored_Without_Earnings_When_OptIn_Criteria_Not_Met(Provider not opted in)")]
    public async Task Then_New_Draft_Learning_Is_Stored_Without_Earnings_When_OptIn_Criteria_Not_Met(bool startDateOptedIn, bool providerOptedIn)
    {
        _apprenticeshipOptInConfiguration.StartDate = startDateOptedIn ? new DateTime(2020, 1, 1) : new DateTime(2030, 1, 1);
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = providerOptedIn ? [12345678] : [];

        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync((ApprenticeshipLearning?)null);

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Add(It.Is<ApprenticeshipLearning>(l =>
            l.HasEpisode(request.EpisodeKey) &&
            !l.GetEpisode(request.EpisodeKey).UsingEarnAndPayCalc &&
            l.GetEpisode(request.EpisodeKey).FundingPlatform == Types.FundingPlatform.SLD &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile != null &&
            !l.GetEpisode(request.EpisodeKey).EarningsProfile!.IsApproved)), Times.Once);
        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [Test]
    public async Task Then_Opted_Out_Draft_Learning_Has_A_Blank_Earnings_Profile_With_English_And_Maths_And_Learning_Support_Stored()
    {
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = [];

        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync((ApprenticeshipLearning?)null);

        await BuildHandler().Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Add(It.Is<ApprenticeshipLearning>(l => HasNoEarningsButStoredEnglishMathsAndLearningSupport(l.GetEpisode(request.EpisodeKey)))), Times.Once);
    }

    [Test]
    public async Task Then_Opted_In_Draft_Learning_Is_Using_The_Earn_And_Pay_Calculation()
    {
        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync((ApprenticeshipLearning?)null);

        await BuildHandler().Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Add(It.Is<ApprenticeshipLearning>(l =>
            l.GetEpisode(request.EpisodeKey).UsingEarnAndPayCalc &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile!.Instalments.Count > 0 &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile!.MathsAndEnglishCourses.Single().Instalments.Count > 0 &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile!.AdditionalPayments.All(p => p.Amount > 0))), Times.Once);
    }

    [TestCase(true, Types.FundingPlatform.DAS)]
    [TestCase(false, Types.FundingPlatform.SLD)]
    public async Task Then_Draft_Stored_Opted_Out_Is_Treated_As_New_Once_Opted_In(bool optedIntoPayments, Types.FundingPlatform expectedFundingPlatform)
    {
        var request = BuildRequest();
        var learning = BuildLearningStoredOptedOut(request);
        if (!optedIntoPayments) _apprenticeshipOptInConfiguration.PaymentsOptedInProviders = [];

        await Handle(request, learning);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeTrue();
        episode.FundingPlatform.Should().Be(expectedFundingPlatform);
        HasEarnings(episode).Should().BeTrue();
        _repository.Verify(x => x.Update(learning), Times.Once);
    }

    [Test]
    public async Task Then_Draft_Stored_Opted_Out_Stays_Without_Earnings_When_Opted_In_But_No_Longer_A_New_Learner()
    {
        var request = BuildRequest();
        var learning = BuildLearningStoredOptedOut(request);
        request.IsNewApprenticeshipLearner = false;

        await Handle(request, learning);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeFalse();
        episode.FundingPlatform.Should().Be(Types.FundingPlatform.SLD);
        HasNoEarningsButStoredEnglishMathsAndLearningSupport(episode).Should().BeTrue();
    }

    [Test]
    public async Task Then_New_Episode_Stored_Opted_Out_On_An_Existing_Learning_Is_Calculated_But_Not_Paid_Once_Opted_In()
    {
        var firstRequest = BuildRequest();
        var learning = _learningFactory.CreateNewUnapprovedApprenticeship(firstRequest, 10000, Types.FundingPlatform.DAS);
        learning.Calculate(_systemClock.Object, "{}", firstRequest.EpisodeKey, initialGenerationIsApproved: true);

        var request = BuildRequest();
        request.LearningKey = firstRequest.LearningKey;
        request.IsNewApprenticeshipLearner = false;
        learning.AddUnapprovedEpisode(request, 10000, []);
        learning.GetEpisode(request.EpisodeKey).CreateBlankEarningsProfile(isApproved: false);

        await Handle(request, learning);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeTrue();
        episode.FundingPlatform.Should().Be(Types.FundingPlatform.SLD);
        HasEarnings(episode).Should().BeTrue();
    }

    [Test]
    public async Task Then_Paid_Draft_Which_Was_Opted_Out_Keeps_Its_Funding_Platform_Once_Opted_In_Again()
    {
        var request = BuildRequest();
        var learning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.DAS);
        learning.GetEpisode(request.EpisodeKey).CreateBlankEarningsProfile(isApproved: false);
        request.IsNewApprenticeshipLearner = false;
        _apprenticeshipOptInConfiguration.PaymentsOptedInProviders = [];

        await Handle(request, learning);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeTrue();
        episode.FundingPlatform.Should().Be(Types.FundingPlatform.DAS);
        HasEarnings(episode).Should().BeTrue();
    }

    [Test]
    public async Task Then_Calculated_But_Unpaid_Draft_Stays_Unpaid_When_Its_Provider_Opts_Into_Payments()
    {
        var request = BuildRequest();
        var learning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.SLD);
        learning.Calculate(_systemClock.Object, "{}", request.EpisodeKey, initialGenerationIsApproved: false);

        await Handle(request, learning);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeTrue();
        episode.FundingPlatform.Should().Be(Types.FundingPlatform.SLD);
    }

    [Test]
    public async Task Then_Approved_Legacy_Learner_Is_Never_Moved_On_To_The_Calculation()
    {
        var request = BuildRequest();
        var learning = BuildLearningStoredOptedOut(request);
        learning.Approve(request.EpisodeKey, 100, 200, Guid.NewGuid(), string.Empty);

        await Handle(request, learning);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeFalse();
        episode.FundingPlatform.Should().Be(Types.FundingPlatform.SLD);
    }

    private ApprenticeshipLearning BuildLearningStoredOptedOut(CreateUnapprovedApprenticeshipLearningRequest request)
    {
        var learning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.SLD);
        learning.GetEpisode(request.EpisodeKey).CreateBlankEarningsProfile(isApproved: false);
        return learning;
    }

    private async Task Handle(CreateUnapprovedApprenticeshipLearningRequest request, ApprenticeshipLearning existingLearning)
    {
        _repository.Setup(x => x.GetApprenticeshipLearning(request.LearningKey)).ReturnsAsync(existingLearning);

        await BuildHandler().Handle(new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request), CancellationToken.None);
    }

    private async Task<ApprenticeshipLearning> HandleNewLearning(CreateUnapprovedApprenticeshipLearningRequest request)
    {
        _repository.Setup(x => x.GetApprenticeshipLearning(request.LearningKey)).ReturnsAsync((ApprenticeshipLearning?)null);

        await BuildHandler().Handle(new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request), CancellationToken.None);

        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Once);
        return _repository.Invocations.Select(x => x.Arguments[0]).OfType<ApprenticeshipLearning>().Single();
    }

    private static bool HasEarnings(ApprenticeshipEpisode episode)
    {
        var profile = episode.EarningsProfile!;

        return profile.Instalments.Count > 0 &&
               profile.OnProgramTotal > 0 &&
               profile.MathsAndEnglishCourses.Single().Instalments.Count > 0 &&
               profile.AdditionalPayments.Any() &&
               profile.AdditionalPayments.All(x => x.Amount > 0);
    }

    private static bool HasNoEarningsButStoredEnglishMathsAndLearningSupport(ApprenticeshipEpisode episode)
    {
        var profile = episode.EarningsProfile!;
        var course = profile.MathsAndEnglishCourses.Single();

        return profile.Instalments.Count == 0 &&
               profile.OnProgramTotal == 0 &&
               profile.CompletionPayment == 0 &&
               course.LearnAimRef == "ENG001" &&
               course.Instalments.Count == 0 &&
               profile.AdditionalPayments.Count > 0 &&
               profile.AdditionalPayments.All(p => p.Amount == 0);
    }

    [Test]
    public async Task Then_EnglishAndMaths_LearningSupport_Is_Added_To_The_Specific_EnglishAndMaths_Course()
    {
        var request = BuildRequest();
        request.EnglishAndMaths[0].LearningSupport =
        [
            new LearningSupportItem { StartDate = new DateTime(2025, 9, 1), EndDate = new DateTime(2025, 11, 30) }
        ];
        request.LearningSupport = [];

        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync((ApprenticeshipLearning?)null);

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Add(It.Is<ApprenticeshipLearning>(l =>
            l.GetEpisode(request.EpisodeKey).EarningsProfile!.MathsAndEnglishCourses
                .Single(c => c.LearnAimRef == "ENG001").AdditionalPayments.Count == 3 &&
            l.GetEpisode(request.EpisodeKey).EarningsProfile!.AdditionalPayments.Count == 0)), Times.Once);
    }

    [TestCase(false, true, TestName = "Then_Existing_Unapproved_Episode_Earnings_Are_Cleared_When_OptIn_Criteria_Not_Met(StartDate not opted in)")]
    [TestCase(true, false, TestName = "Then_Existing_Unapproved_Episode_Earnings_Are_Cleared_When_OptIn_Criteria_Not_Met(Provider not opted in)")]
    public async Task Then_Existing_Unapproved_Episode_Earnings_Are_Cleared_When_OptIn_Criteria_Not_Met(bool startDateOptedIn, bool providerOptedIn)
    {
        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.SLD);
        existingLearning.Calculate(_systemClock.Object, "{}", request.EpisodeKey, initialGenerationIsApproved: false);
        existingLearning.GetEpisode(request.EpisodeKey).EarningsProfile!.Instalments.Should().NotBeEmpty();
        existingLearning.FlushEvents();

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync(existingLearning);

        _apprenticeshipOptInConfiguration.StartDate = startDateOptedIn ? new DateTime(2020, 1, 1) : new DateTime(2030, 1, 1);
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = providerOptedIn ? [12345678] : [];

        var sut = BuildHandler();

        await sut.Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Update(It.Is<ApprenticeshipLearning>(l =>
            !l.GetEpisode(request.EpisodeKey).IsRemoved &&
            !l.GetEpisode(request.EpisodeKey).UsingEarnAndPayCalc &&
            !l.GetEpisode(request.EpisodeKey).EarningsProfile!.IsApproved &&
            HasNoEarningsButStoredEnglishMathsAndLearningSupport(l.GetEpisode(request.EpisodeKey)))), Times.Once);
        _repository.Verify(x => x.Add(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [Test]
    public async Task Then_Existing_Unapproved_Episode_Already_Stored_Without_Earnings_Is_Updated_Without_A_Recalculated_Event()
    {
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = [];

        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.SLD);
        existingLearning.GetEpisode(request.EpisodeKey).CreateBlankEarningsProfile(isApproved: false);
        existingLearning.FlushEvents();

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync(existingLearning);

        await BuildHandler().Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Update(It.Is<ApprenticeshipLearning>(l =>
            HasNoEarningsButStoredEnglishMathsAndLearningSupport(l.GetEpisode(request.EpisodeKey)))), Times.Once);
        existingLearning.FlushEvents().OfType<SFA.DAS.Funding.ApprenticeshipEarnings.Types.ApprenticeshipEarningsRecalculatedEvent>().Should().BeEmpty();
    }

    [Test]
    public async Task Then_Existing_Approved_Episode_Is_Left_Unchanged_When_OptIn_Criteria_Not_Met()
    {
        _apprenticeshipOptInConfiguration.EarningsOptedInProviders = [];

        var request = BuildRequest();
        var command = new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommand(request);
        var existingLearning = _learningFactory.CreateNewUnapprovedApprenticeship(request, 10000, Types.FundingPlatform.SLD);
        existingLearning.Calculate(_systemClock.Object, "{}", request.EpisodeKey, initialGenerationIsApproved: true);
        existingLearning.GetEpisode(request.EpisodeKey).IsApproved.Should().BeTrue();

        _repository
            .Setup(x => x.GetApprenticeshipLearning(request.LearningKey))
            .ReturnsAsync(existingLearning);

        await BuildHandler().Handle(command, CancellationToken.None);

        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Never);
        existingLearning.GetEpisode(request.EpisodeKey).EarningsProfile!.Instalments.Should().NotBeEmpty();
        existingLearning.GetEpisode(request.EpisodeKey).UsingEarnAndPayCalc.Should().BeTrue();
    }

    private SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommandHandler BuildHandler()
    {
        return new SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand.CreateUnapprovedApprenticeshipLearningCommandHandler(
            _logger.Object,
            _learningFactory,
            _repository.Object,
            _systemClock.Object,
            _apprenticeshipOptInConfiguration);
    }

    private CreateUnapprovedApprenticeshipLearningRequest BuildRequest()
    {
        var startDate = new DateTime(2025, 8, 1);
        var endDate = new DateTime(2027, 7, 31);

        return new CreateUnapprovedApprenticeshipLearningRequest
        {
            IsNewApprenticeshipLearner = true,
            LearningKey = Guid.NewGuid(),
            EpisodeKey = Guid.NewGuid(),
            ApprovalsApprenticeshipId = _fixture.Create<long>(),
            Learner = new DraftApprenticeshipLearner
            {
                DateOfBirth = new DateTime(2005, 1, 1),
                Uln = "1234567890",
                Care = new DraftCare
                {
                    HasEHCP = false,
                    IsCareLeaver = false,
                    CareLeaverEmployerConsentGiven = false
                }
            },
            OnProgramme = new DraftApprenticeshipOnProgramme
            {
                TrainingCode = "123",
                Ukprn = 12345678,
                EmployerAccountId = 100,
                FundingEmployerAccountId = 200,
                LegalEntityName = "Test Employer",
                EmployerType = EmployerType.Levy,
                FundingBandMaximum = 10000
            },
            Prices =
            [
                new LearningEpisodePrice
                {
                    Key = Guid.NewGuid(),
                    StartDate = startDate,
                    EndDate = endDate,
                    TotalPrice = 12000,
                    TrainingPrice = 9600,
                    EndPointAssessmentPrice = 2400
                }
            ],
            PeriodsInLearning =
            [
                new ApprenticeshipPeriodInLearningItem
                {
                    StartDate = startDate,
                    EndDate = null,
                    OriginalExpectedEndDate = endDate
                }
            ],
            EnglishAndMaths =
            [
                new DraftEnglishAndMathsItem
                {
                    Course = "English",
                    LearnAimRef = "ENG001",
                    StartDate = startDate,
                    EndDate = endDate,
                    Amount = 471,
                    PeriodsInLearning =
                    [
                        new ApprenticeshipPeriodInLearningItem
                        {
                            StartDate = startDate,
                            EndDate = null,
                            OriginalExpectedEndDate = endDate
                        }
                    ]
                }
            ],
            LearningSupport =
            [
                new LearningSupportItem
                {
                    StartDate = startDate,
                    EndDate = endDate
                }
            ]
        };
    }
}
