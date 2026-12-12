using System.Text.Json;
using AutoFixture;
using FluentAssertions;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Payments.EarningEvents.Messages.External.Commands;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.ReleaseEarningsCommandTests;

[TestFixture]
public class WhenReleasingEarnings
{
    private Fixture _fixture = null!;
    private Mock<ILearningRepository> _mockRepository = null!;
    private Mock<IApprenticeshipCalculateGrowthAndSkillsPaymentsEventBuilder> _mockBuilder = null!;
    private Mock<IMessageSession> _mockMessageSession = null!;
    private PaymentsConfiguration _paymentsConfiguration = null!;
    private Mock<Microsoft.Extensions.Logging.ILogger<ReleaseEarningsCommand.ReleaseEarningsCommandHandler>> _mockLogger = null!;
    private ReleaseEarningsCommand.ReleaseEarningsCommandHandler _sut = null!;
    private static JsonSerializerOptions _serializerOptions = new(JsonSerializerDefaults.Web);

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _mockRepository = new Mock<ILearningRepository>();
        _mockBuilder = new Mock<IApprenticeshipCalculateGrowthAndSkillsPaymentsEventBuilder>();
        _mockMessageSession = new Mock<IMessageSession>();
        _paymentsConfiguration = new PaymentsConfiguration { PaymentsEndpoint = "payments-queue-name" };
        _mockLogger = new Mock<Microsoft.Extensions.Logging.ILogger<ReleaseEarningsCommand.ReleaseEarningsCommandHandler>>();

        _sut = new ReleaseEarningsCommand.ReleaseEarningsCommandHandler(
            _mockRepository.Object,
            _mockBuilder.Object,
            _mockMessageSession.Object,
            _paymentsConfiguration,
            _mockLogger.Object);
    }

    private ApprenticeshipEpisodeEntity BuildEpisodeEntity(
        Guid episodeKey,
        Guid learningKey,
        bool isApproved = true,
        bool isRemoved = false,
        FundingPlatform fundingPlatform = FundingPlatform.DAS,
        long? fundingEmployerAccountId = null,
        List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity>? englishAndMathsCourses = null,
        bool furtherApprovalNeeded = false)
    {
        return _fixture.Build<ApprenticeshipEpisodeEntity>()
            .With(x => x.Key, episodeKey)
            .With(x => x.LearningKey, learningKey)
            .With(x => x.IsRemoved, isRemoved)
            .With(x => x.FundingPlatform, fundingPlatform)
            .With(x => x.FurtherApprovalNeeded, furtherApprovalNeeded)
            .With(x => x.FundingEmployerAccountId, fundingEmployerAccountId)
            .With(x => x.EarningsProfile, _fixture.Build<ApprenticeshipEarningsProfileEntity>()
                .With(x => x.IsApproved, isApproved)
                .With(x => x.Instalments, new List<ApprenticeshipInstalmentEntity>())
                .With(x => x.EnglishAndMathsCourses, englishAndMathsCourses ?? new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity>())
                .Create())
            .Create();
    }

    private DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity BuildEnglishAndMathsEntity(bool withInstalments = true, bool isRemoved = false)
    {
        return _fixture.Build<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity>()
            .With(x => x.IsRemoved, isRemoved)
            .With(x => x.WithdrawalDate, (DateTime?)null)
            .With(x => x.CompletionDate, (DateTime?)null)
            .With(x => x.PauseDate, (DateTime?)null)
            .With(x => x.Instalments, withInstalments
                ? new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsInstalmentEntity>
                {
                    new() { Key = Guid.NewGuid(), AcademicYear = 2324, DeliveryPeriod = 1, Amount = 40m, Type = "Regular" }
                }
                : new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsInstalmentEntity>())
            .With(x => x.PeriodsInLearning, new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsPeriodInLearningEntity>())
            .Create();
    }

    private ApprenticeshipLearning BuildLearning(Guid learningKey, params ApprenticeshipEpisodeEntity[] episodeEntities)
    {
        var learningEntity = _fixture.Build<ApprenticeshipLearningEntity>()
            .With(x => x.LearningKey, learningKey)
            .With(x => x.Uln, "1234567890")
            .With(x => x.Episodes, new List<ApprenticeshipEpisodeEntity>(episodeEntities))
            .Create();

        return ApprenticeshipLearning.Get(learningEntity);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public async Task WhenLearnerRefIsNotSet_ThenNoLookupIsMadeAndNoPaymentEventIsSent(string? learnerRef)
    {
        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            _fixture.Create<Guid>(),
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = learnerRef! });

        await _sut.Handle(command, CancellationToken.None);

        _mockRepository.Verify(x => x.GetApprenticeshipLearning(It.IsAny<Guid>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Never);
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Never);
    }

    [Test]
    public async Task WhenLearningNotFound_ThenItIsLoggedAsInformationAndNoPaymentEventIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync((ApprenticeshipLearning?)null);

        Func<Task> act = async () => await _sut.Handle(command, CancellationToken.None);

        await act.Should().NotThrowAsync();
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Never);
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Never);
        _mockLogger.Verify(x => x.Log(
            Microsoft.Extensions.Logging.LogLevel.Information,
            It.IsAny<Microsoft.Extensions.Logging.EventId>(),
            It.Is<It.IsAnyType>((state, _) => state.ToString()!.Contains(learningKey.ToString()) && state.ToString()!.Contains("not held in Earnings")),
            It.IsAny<Exception?>(),
            It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
    }

    [Test]
    public async Task ThenThePaymentEventIsBuiltAndSentAndRecalculatedEventPublished()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, fundingEmployerAccountId: _fixture.Create<long>());
        var learning = BuildLearning(learningKey, episodeEntity);
        var episode = learning.GetEpisode(episodeEntity.Key);

        var request = new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() };
        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, request);

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        var paymentEvent = new CalculateGrowthAndSkillsPayments();
        _mockBuilder.Setup(x => x.Build(
                (ApprenticeshipEpisode)episode,
                learning,
                episodeEntity.EmployerAccountId,
                episodeEntity.FundingEmployerAccountId!.Value,
                request.LearnerKey,
                request.LearnerRef))
            .Returns(paymentEvent);

        await _sut.Handle(command, CancellationToken.None);

        _mockRepository.Verify(x => x.GetApprenticeshipLearning(learningKey), Times.Once);
        _mockBuilder.Verify(x => x.Build(
                (ApprenticeshipEpisode)episode,
                learning,
                episodeEntity.EmployerAccountId,
                episodeEntity.FundingEmployerAccountId!.Value,
                request.LearnerKey,
                request.LearnerRef), Times.Once);
        _mockMessageSession.Verify(x => x.Send(paymentEvent, It.IsAny<SendOptions>()), Times.Once);
        _mockMessageSession.Verify(x => x.Publish(It.Is<GrowthAndSkillsPaymentsRecalculatedEvent>(e => e.Command == paymentEvent), It.IsAny<PublishOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenFundingEmployerAccountIdIsNotSet_ThenEmployerAccountIdIsUsedAsFallback()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, fundingEmployerAccountId: null);
        var learning = BuildLearning(learningKey, episodeEntity);
        var episode = learning.GetEpisode(episodeEntity.Key);

        var request = new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() };
        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, request);

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        _mockBuilder.Setup(x => x.Build(
                (ApprenticeshipEpisode)episode,
                learning,
                episodeEntity.EmployerAccountId,
                episodeEntity.EmployerAccountId,
                request.LearnerKey,
                request.LearnerRef))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(
                (ApprenticeshipEpisode)episode,
                learning,
                episodeEntity.EmployerAccountId,
                episodeEntity.EmployerAccountId,
                request.LearnerKey,
                request.LearnerRef), Times.Once);
    }

    [Test]
    public async Task WhenFundingPlatformIsNotDasAndThereIsNoHiringGrant_ThenTheEmptyHiringGrantOnlyEventIsStillSentAndPublished()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, fundingPlatform: FundingPlatform.SLD);
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        var emptyHiringGrantEvent = new CalculateGrowthAndSkillsPayments { Earnings = new List<SFA.DAS.Payments.EarningEvents.Messages.External.Earnings>() };
        _mockBuilder.Setup(x => x.BuildHiringGrantOnly(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(emptyHiringGrantEvent);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(emptyHiringGrantEvent, It.IsAny<SendOptions>()), Times.Once);
        _mockMessageSession.Verify(x => x.Publish(It.Is<GrowthAndSkillsPaymentsRecalculatedEvent>(e => e.Command == emptyHiringGrantEvent), It.IsAny<PublishOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenFundingPlatformIsNotDasAndThereIsAHiringGrant_ThenOnlyTheHiringGrantIsSentAndPublished()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, fundingPlatform: FundingPlatform.SLD);
        var learning = BuildLearning(learningKey, episodeEntity);

        var request = new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() };
        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, request);

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        var hiringGrantEvent = new CalculateGrowthAndSkillsPayments();
        _mockBuilder.Setup(x => x.BuildHiringGrantOnly(It.IsAny<ApprenticeshipEpisode>(), learning, episodeEntity.EmployerAccountId, episodeEntity.EmployerAccountId, request.LearnerKey, request.LearnerRef))
            .Returns(hiringGrantEvent);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(hiringGrantEvent, It.IsAny<SendOptions>()), Times.Once);
        _mockMessageSession.Verify(x => x.Publish(It.Is<GrowthAndSkillsPaymentsRecalculatedEvent>(e => e.Command == hiringGrantEvent), It.IsAny<PublishOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenTheOnlyEpisodeIsRemoved_ThenThePaymentEventIsStillSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isRemoved: true);
        var learning = BuildLearning(learningKey, episodeEntity);
        var removedEpisode = learning.GetEpisode(episodeEntity.Key);
        var paymentEvent = new CalculateGrowthAndSkillsPayments();

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        _mockBuilder.Setup(x => x.Build(removedEpisode, learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(paymentEvent);

        await _sut.Handle(command, CancellationToken.None);

        _mockMessageSession.Verify(x => x.Send(paymentEvent, It.IsAny<SendOptions>()), Times.Once);
        _mockMessageSession.Verify(x => x.Publish(It.Is<GrowthAndSkillsPaymentsRecalculatedEvent>(e => e.Command == paymentEvent), It.IsAny<PublishOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenTheOnlyEpisodeIsRemoved_ThenEachEnglishAndMathsCourseIsStillSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var courseOne = BuildEnglishAndMathsEntity(withInstalments: false);
        var courseTwo = BuildEnglishAndMathsEntity(withInstalments: false);
        courseOne.IsRemoved = true;
        courseTwo.IsRemoved = true;
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isRemoved: true,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { courseOne, courseTwo });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());
        _mockBuilder.Setup(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == courseOne.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == courseTwo.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Exactly(3));
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Exactly(3));
    }

    [Test]
    public async Task WhenARemovedEpisodeSitsAlongsideAnActiveEpisode_ThenOnlyTheActiveEpisodeIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var activeEpisodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey);
        var removedEpisodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isRemoved: true);
        var learning = BuildLearning(learningKey, removedEpisodeEntity, activeEpisodeEntity);
        var activeEpisode = learning.GetEpisode(activeEpisodeEntity.Key);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(activeEpisode, learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenTheRemovedEpisodeWasNeverApproved_ThenNoPaymentEventIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isApproved: false, isRemoved: true);
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Never);
    }

    [Test]
    public async Task WhenTheRemovedEpisodeIsNotOnTheDasFundingPlatform_ThenTheHiringGrantOnlyEventIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isRemoved: true, fundingPlatform: FundingPlatform.SLD);
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        var emptyHiringGrantEvent = new CalculateGrowthAndSkillsPayments { Earnings = new List<SFA.DAS.Payments.EarningEvents.Messages.External.Earnings>() };
        _mockBuilder.Setup(x => x.BuildHiringGrantOnly(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(emptyHiringGrantEvent);

        await _sut.Handle(command, CancellationToken.None);

        _mockMessageSession.Verify(x => x.Send(emptyHiringGrantEvent, It.IsAny<SendOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenEpisodeIsNotApproved_ThenNoPaymentEventIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isApproved: false);
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Never);
    }

    [Test]
    public async Task WhenEpisodeHasEnglishAndMathsCourses_ThenOnProgrammeAndEachCourseAreSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var courseOne = BuildEnglishAndMathsEntity();
        var courseTwo = BuildEnglishAndMathsEntity();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { courseOne, courseTwo });
        var learning = BuildLearning(learningKey, episodeEntity);

        var request = new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() };
        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, request);

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());
        _mockBuilder.Setup(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Exactly(2));
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Exactly(3));
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Exactly(3));
    }

    [Test]
    public async Task WhenEpisodeHasNoEnglishAndMathsCourses_ThenOnlyOnProgrammeIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey);
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenEnglishAndMathsCourseHasNoInstalments_ThenItIsStillSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var courseWithNoInstalments = BuildEnglishAndMathsEntity(withInstalments: false);
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { courseWithNoInstalments });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());
        _mockBuilder.Setup(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Exactly(2));
    }

    [Test]
    public async Task WhenFundingPlatformIsNotDas_ThenNoEnglishAndMathsEventIsSentEither()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, fundingPlatform: FundingPlatform.SLD,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { BuildEnglishAndMathsEntity() });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        var hiringGrantEvent = new CalculateGrowthAndSkillsPayments();
        _mockBuilder.Setup(x => x.BuildHiringGrantOnly(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(hiringGrantEvent);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Once);
        _mockMessageSession.Verify(x => x.Send(hiringGrantEvent, It.IsAny<SendOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenLearningHasMultipleEpisodes_ThenOnlyApprovedNonRemovedDasEpisodesArePaidAndTheNonDasEpisodeGetsOnlyItsHiringGrant()
    {
        var learningKey = _fixture.Create<Guid>();

        var payableEpisode = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey);
        var removedEpisode = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isRemoved: true);
        var unapprovedEpisode = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, isApproved: false);
        var nonDasEpisode = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, fundingPlatform: FundingPlatform.SLD);

        var learning = BuildLearning(learningKey, payableEpisode, removedEpisode, unapprovedEpisode, nonDasEpisode);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        var onProgrammeEvent = new CalculateGrowthAndSkillsPayments();
        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(onProgrammeEvent);

        var hiringGrantEvent = new CalculateGrowthAndSkillsPayments();
        _mockBuilder.Setup(x => x.BuildHiringGrantOnly(It.Is<ApprenticeshipEpisode>(e => e.EpisodeKey == nonDasEpisode.Key), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(hiringGrantEvent);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.Is<ApprenticeshipEpisode>(e => e.EpisodeKey == payableEpisode.Key), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildHiringGrantOnly(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockMessageSession.Verify(x => x.Send(onProgrammeEvent, It.IsAny<SendOptions>()), Times.Once);
        _mockMessageSession.Verify(x => x.Send(hiringGrantEvent, It.IsAny<SendOptions>()), Times.Once);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Exactly(2));
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Exactly(2));
    }

    [Test]
    public async Task WhenEpisodeNeedsFurtherApproval_ThenNoOnProgrammePaymentEventIsSentOrPublished()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, furtherApprovalNeeded: true);
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Never);
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Never);
    }

    [Test]
    public async Task WhenEpisodeNeedsFurtherApproval_ThenEnglishAndMathsAreStillSent()
    {
        // English and maths are not subject to further approval, so only on-programme earnings are held back
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, furtherApprovalNeeded: true,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { BuildEnglishAndMathsEntity(), BuildEnglishAndMathsEntity() });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        _mockBuilder.Setup(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Exactly(2));
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Exactly(2));
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Exactly(2));
    }

    [Test]
    public async Task WhenLearningHasMultipleEpisodes_ThenOnProgrammeIsNotPaidForEpisodesNeedingFurtherApproval()
    {
        var learningKey = _fixture.Create<Guid>();

        var payableEpisode = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey);
        var flaggedEpisode = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey, furtherApprovalNeeded: true);

        var learning = BuildLearning(learningKey, payableEpisode, flaggedEpisode);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(
            learningKey,
            new ReleaseEarningsCommand.ReleaseEarningsRequest { LearnerKey = _fixture.Create<Guid>(), LearnerRef = _fixture.Create<string>() });

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);

        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.Is<ApprenticeshipEpisode>(e => e.EpisodeKey == payableEpisode.Key), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.Build(It.Is<ApprenticeshipEpisode>(e => e.EpisodeKey == flaggedEpisode.Key), It.IsAny<ApprenticeshipLearning>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenReleaseTypeIsOnProgramme_ThenOnlyOnProgrammeIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var course = BuildEnglishAndMathsEntity();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { course });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, BuildRequest(ReleaseEarningsCommand.ReleaseType.OnProgramme, course.Key));

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        SetupBuilder(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenReleaseTypeIsFunctionalSkill_ThenOnlyTheRequestedCoursesAreSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var requestedCourse = BuildEnglishAndMathsEntity();
        var otherCourse = BuildEnglishAndMathsEntity();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { requestedCourse, otherCourse });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, BuildRequest(ReleaseEarningsCommand.ReleaseType.FunctionalSkill, requestedCourse.Key));

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        SetupBuilder(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), It.IsAny<ApprenticeshipLearning>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == requestedCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == otherCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Once);
    }

    [Test]
    public async Task WhenReleaseTypeIsFunctionalSkillWithNoCourseKeys_ThenNothingIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { BuildEnglishAndMathsEntity() });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, BuildRequest(ReleaseEarningsCommand.ReleaseType.FunctionalSkill));

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        SetupBuilder(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Never);
        _mockMessageSession.Verify(x => x.Publish(It.IsAny<GrowthAndSkillsPaymentsRecalculatedEvent>(), It.IsAny<PublishOptions>()), Times.Never);
    }

    [Test]
    public async Task WhenReleaseTypeIsAllWithCourseKeys_ThenOnProgrammeAndOnlyTheRequestedCoursesAreSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var requestedCourse = BuildEnglishAndMathsEntity();
        var otherCourse = BuildEnglishAndMathsEntity();
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { requestedCourse, otherCourse });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, BuildRequest(ReleaseEarningsCommand.ReleaseType.All, requestedCourse.Key));

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        SetupBuilder(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == requestedCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == otherCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Exactly(2));
    }

    [Test]
    public async Task WhenReleaseTypeIsAllWithNoCourseKeys_ThenRemovedCoursesAreNotSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var activeCourse = BuildEnglishAndMathsEntity();
        var removedCourse = BuildEnglishAndMathsEntity(withInstalments: false, isRemoved: true);
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { activeCourse, removedCourse });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, BuildRequest(ReleaseEarningsCommand.ReleaseType.All));

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        SetupBuilder(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == activeCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == removedCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Exactly(2));
    }

    [Test]
    public async Task WhenRemovedCourseKeyIsSupplied_ThenTheRemovedCourseIsSent()
    {
        var learningKey = _fixture.Create<Guid>();
        var activeCourse = BuildEnglishAndMathsEntity();
        var removedCourse = BuildEnglishAndMathsEntity(withInstalments: false, isRemoved: true);
        var episodeEntity = BuildEpisodeEntity(_fixture.Create<Guid>(), learningKey,
            englishAndMathsCourses: new List<DataAccess.Entities.EnglishAndMaths.EnglishAndMathsEntity> { activeCourse, removedCourse });
        var learning = BuildLearning(learningKey, episodeEntity);

        var command = new ReleaseEarningsCommand.ReleaseEarningsCommand(learningKey, BuildRequest(ReleaseEarningsCommand.ReleaseType.FunctionalSkill, removedCourse.Key));

        _mockRepository.Setup(x => x.GetApprenticeshipLearning(learningKey)).ReturnsAsync(learning);
        SetupBuilder(learning);

        await _sut.Handle(command, CancellationToken.None);

        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == removedCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Once);
        _mockBuilder.Verify(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.Is<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(c => c.Key == activeCourse.Key), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()), Times.Never);
        _mockMessageSession.Verify(x => x.Send(It.IsAny<CalculateGrowthAndSkillsPayments>(), It.IsAny<SendOptions>()), Times.Once);
    }

    [TestCase("All", ReleaseEarningsCommand.ReleaseType.All)]
    [TestCase("OnProgramme", ReleaseEarningsCommand.ReleaseType.OnProgramme)]
    [TestCase("FunctionalSkill", ReleaseEarningsCommand.ReleaseType.FunctionalSkill)]
    public void WhenReleaseTypeIsSentAsString_ThenItIsDeserialized(string releaseType, ReleaseEarningsCommand.ReleaseType expected)
    {
        var courseKey = Guid.NewGuid();
        var json = $"{{\"learnerKey\":\"{Guid.NewGuid()}\",\"learnerRef\":\"ref\",\"releaseType\":\"{releaseType}\",\"englishAndMathsCourseKeys\":[\"{courseKey}\"]}}";

        var result = System.Text.Json.JsonSerializer.Deserialize<ReleaseEarningsCommand.ReleaseEarningsRequest>(json, _serializerOptions);

        result!.ReleaseType.Should().Be(expected);
        result.EnglishAndMathsCourseKeys.Should().BeEquivalentTo(new[] { courseKey });
    }

    [Test]
    public void WhenReleaseTypeIsNotSent_ThenItDefaultsToAll()
    {
        var json = $"{{\"learnerKey\":\"{Guid.NewGuid()}\",\"learnerRef\":\"ref\"}}";

        var result = System.Text.Json.JsonSerializer.Deserialize<ReleaseEarningsCommand.ReleaseEarningsRequest>(json, _serializerOptions);

        result!.ReleaseType.Should().Be(ReleaseEarningsCommand.ReleaseType.All);
        result.EnglishAndMathsCourseKeys.Should().BeEmpty();
    }

    private ReleaseEarningsCommand.ReleaseEarningsRequest BuildRequest(ReleaseEarningsCommand.ReleaseType releaseType, params Guid[] courseKeys)
    {
        return new ReleaseEarningsCommand.ReleaseEarningsRequest
        {
            LearnerKey = _fixture.Create<Guid>(),
            LearnerRef = _fixture.Create<string>(),
            ReleaseType = releaseType,
            EnglishAndMathsCourseKeys = courseKeys.ToList()
        };
    }

    private void SetupBuilder(ApprenticeshipLearning learning)
    {
        _mockBuilder.Setup(x => x.Build(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());
        _mockBuilder.Setup(x => x.BuildForEnglishAndMaths(It.IsAny<ApprenticeshipEpisode>(), learning, It.IsAny<SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths>(), It.IsAny<long>(), It.IsAny<long>(), It.IsAny<Guid>(), It.IsAny<string>()))
            .Returns(new CalculateGrowthAndSkillsPayments());
    }
}
