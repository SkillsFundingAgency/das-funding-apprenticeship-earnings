using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutLearningCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using ReleaseEarnings = SFA.DAS.Funding.ApprenticeshipEarnings.Command.ReleaseEarningsCommand.ReleaseEarningsCommand;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.OptOutLearningCommandHandler;

[TestFixture]
public class WhenOptingOutLearning
{
    private static readonly DateTime CutOff = new(2025, 1, 1);

    private Fixture _fixture = null!;
    private Mock<ILearningRepository> _repository = null!;
    private Mock<ICommandDispatcher> _dispatcher = null!;
    private Mock<ISystemClockService> _systemClock = null!;
    private OptOutLearningCommand.OptOutLearningCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _fixture = new Fixture();
        _repository = new Mock<ILearningRepository>();
        _dispatcher = new Mock<ICommandDispatcher>();
        _systemClock = new Mock<ISystemClockService>();
        _systemClock.Setup(x => x.UtcNow).Returns(new DateTime(2024, 12, 20));
        _handler = new OptOutLearningCommand.OptOutLearningCommandHandler(
            _repository.Object, _dispatcher.Object, _systemClock.Object, Mock.Of<ILogger<OptOutLearningCommand.OptOutLearningCommandHandler>>());
    }

    /// <summary>A learning with one instalment in each of the given delivery periods of academic year 2425 (period 1 = August 2024).</summary>
    private ApprenticeshipLearning BuildLearning(bool optedOut, params byte[] deliveryPeriods)
    {
        var model = _fixture.BuildLearningModel();
        var episode = model.Episodes.Single();
        episode.EarningsProfile.Instalments = deliveryPeriods.Select(period => new ApprenticeshipInstalmentEntity
        {
            Key = Guid.NewGuid(),
            EarningsProfileId = episode.EarningsProfile.EarningsProfileId,
            EpisodePriceKey = episode.Prices.First().Key,
            AcademicYear = 2425,
            DeliveryPeriod = period,
            Amount = 100,
            Type = "Regular"
        }).ToList();

        var learning = ApprenticeshipLearning.Get(model);
        if (optedOut) learning.SetEarningsCutOffs(new Dictionary<long, DateTime> { { episode.Ukprn, CutOff } });
        return learning;
    }

    private static OptOutLearningCommand.OptOutLearningCommand CreateCommand(ApprenticeshipLearning learning, string learnerRef = "ref")
        => new(learning.LearningKey, new OptOutLearningRequest
        {
            Ukprn = learning.Episodes.First().UKPRN,
            LearnerKey = Guid.NewGuid(),
            LearnerRef = learnerRef
        });

    [Test]
    public async Task ThenEarningsFromTheCutOffAreRemovedAndEarlierEarningsKept()
    {
        // periods 1-12 are August 2024 to July 2025, so periods 1-5 (to December) are before the 1 Jan 2025 cut-off
        var learning = BuildLearning(true, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12);
        var command = CreateCommand(learning);
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        await _handler.Handle(command);

        learning.Episodes.Single().EarningsProfile!.Instalments.Select(x => (int)x.DeliveryPeriod).Should().BeEquivalentTo(new[] { 1, 2, 3, 4, 5 });
        _repository.Verify(x => x.Update(It.Is<ApprenticeshipLearning>(a => a.LearningKey == learning.LearningKey)), Times.Once);
        _repository.Verify(x => x.HardDeleteApprenticeshipLearning(It.IsAny<Guid>()), Times.Never);
    }

    [Test]
    public async Task ThenPaymentsAreToldTheEarningsThatRemain()
    {
        var learning = BuildLearning(true, 1, 6);
        var command = CreateCommand(learning);
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        await _handler.Handle(command);

        _dispatcher.Verify(x => x.Send(It.Is<ReleaseEarnings>(c =>
            c.LearningKey == learning.LearningKey &&
            c.Request.LearnerKey == command.Request.LearnerKey &&
            c.Request.LearnerRef == "ref" &&
            c.Request.ReleaseType == Command.ReleaseEarningsCommand.ReleaseType.All), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task ThenALearningWithNothingLeftIsReleasedAndHardDeleted()
    {
        var learning = BuildLearning(true, 6, 7, 8);
        var command = CreateCommand(learning);
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        await _handler.Handle(command);

        _dispatcher.Verify(x => x.Send(It.IsAny<ReleaseEarnings>(), It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(x => x.HardDeleteApprenticeshipLearning(learning.LearningKey), Times.Once);
    }

    [Test]
    public async Task ThenReleaseIsSkippedWhenThereIsNoLearnerRef()
    {
        var learning = BuildLearning(true, 1, 6);
        var command = CreateCommand(learning, learnerRef: "");
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        await _handler.Handle(command);

        _dispatcher.Verify(x => x.Send(It.IsAny<ReleaseEarnings>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Once);
    }

    [Test]
    public async Task ThenRepeatingTheOptOutChangesNothingFurther()
    {
        var learning = BuildLearning(true, 1, 2, 6);
        var command = CreateCommand(learning);
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        await _handler.Handle(command);
        var versionAfterFirst = learning.Episodes.Single().EarningsProfile!.Version;
        await _handler.Handle(command);

        learning.Episodes.Single().EarningsProfile!.Instalments.Should().HaveCount(2);
        learning.Episodes.Single().EarningsProfile!.Version.Should().Be(versionAfterFirst);
    }

    [Test]
    public async Task ThenNothingHappensWhenTheLearningDoesNotExist()
    {
        var command = new OptOutLearningCommand.OptOutLearningCommand(Guid.NewGuid(), new OptOutLearningRequest { Ukprn = 1 });
        _repository.Setup(x => x.GetApprenticeshipLearning(command.LearningKey)).ReturnsAsync((ApprenticeshipLearning?)null);

        await _handler.Handle(command);

        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Never);
        _repository.Verify(x => x.HardDeleteApprenticeshipLearning(It.IsAny<Guid>()), Times.Never);
    }

    [Test]
    public async Task ThenItIsRefusedWhenTheLearningHasEpisodesForAnotherProvider()
    {
        var learning = BuildLearning(true, 1, 6);
        var command = CreateCommand(learning);
        command.Request.Ukprn += 1;
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        var act = () => _handler.Handle(command);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _repository.Verify(x => x.Update(It.IsAny<ApprenticeshipLearning>()), Times.Never);
    }

    [Test]
    public async Task ThenItIsRefusedWhenTheProviderHasNotBeenOptedOut()
    {
        var learning = BuildLearning(false, 1, 6);
        var command = CreateCommand(learning);
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        var act = () => _handler.Handle(command);

        await act.Should().ThrowAsync<InvalidOperationException>();
        learning.Episodes.Single().EarningsProfile!.Instalments.Should().HaveCount(2);
    }

    [Test]
    public void ThenARecalculationDoesNotBringTheRemovedEarningsBack()
    {
        var learning = BuildLearning(true, 1);
        var episode = learning.Episodes.Single();
        var priceKey = Guid.NewGuid();

        // a recalculation produces a full set of instalments, including ones from the cut-off date
        var recalculated = new[] { 1, 5, 6, 7 }
            .Select(p => new ApprenticeshipInstalment(2425, (byte)p, 100, priceKey))
            .ToList();
        episode.EarningsProfile!.Update(_systemClock.Object, instalments: recalculated);

        episode.EarningsProfile.Instalments.Select(x => (int)x.DeliveryPeriod).Should().BeEquivalentTo(new[] { 1, 5 });
    }
}
