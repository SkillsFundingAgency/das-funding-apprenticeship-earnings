using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutLearningCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using ReleaseEarnings = SFA.DAS.Funding.ApprenticeshipEarnings.Command.ReleaseEarningsCommand.ReleaseEarningsCommand;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.OptOutLearningCommandHandler;

[TestFixture]
public class WhenOptingOutLearning
{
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
        _systemClock.Setup(x => x.UtcNow).Returns(new DateTime(2024, 12, 1));
        _handler = new OptOutLearningCommand.OptOutLearningCommandHandler(
            _repository.Object, _dispatcher.Object, _systemClock.Object, Mock.Of<ILogger<OptOutLearningCommand.OptOutLearningCommandHandler>>());
    }

    private static OptOutLearningCommand.OptOutLearningCommand CreateCommand(ApprenticeshipLearning learning, string learnerRef = "ref")
        => new(learning.LearningKey, new OptOutLearningRequest
        {
            Ukprn = learning.Episodes.First().UKPRN,
            LearnerKey = Guid.NewGuid(),
            LearnerRef = learnerRef
        });

    [Test]
    public async Task ThenEarningsAreRemovedReleasedToPaymentsAndTheLearningIsHardDeleted()
    {
        var learning = _fixture.BuildLearning();
        var command = CreateCommand(learning);
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        await _handler.Handle(command);

        _repository.Verify(x => x.Update(It.Is<ApprenticeshipLearning>(a => a.LearningKey == learning.LearningKey)), Times.Once);
        _dispatcher.Verify(x => x.Send(It.Is<ReleaseEarnings>(c =>
            c.LearningKey == learning.LearningKey &&
            c.Request.LearnerKey == command.Request.LearnerKey &&
            c.Request.LearnerRef == "ref" &&
            c.Request.ReleaseType == Command.ReleaseEarningsCommand.ReleaseType.All), It.IsAny<CancellationToken>()), Times.Once);
        _repository.Verify(x => x.HardDeleteApprenticeshipLearning(learning.LearningKey), Times.Once);
    }

    [Test]
    public async Task ThenReleaseIsSkippedWhenThereIsNoLearnerRef()
    {
        var learning = _fixture.BuildLearning();
        var command = CreateCommand(learning, learnerRef: "");
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        await _handler.Handle(command);

        _dispatcher.Verify(x => x.Send(It.IsAny<ReleaseEarnings>(), It.IsAny<CancellationToken>()), Times.Never);
        _repository.Verify(x => x.HardDeleteApprenticeshipLearning(learning.LearningKey), Times.Once);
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
        var learning = _fixture.BuildLearning();
        var command = CreateCommand(learning);
        command.Request.Ukprn += 1;
        _repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);

        var act = () => _handler.Handle(command);

        await act.Should().ThrowAsync<InvalidOperationException>();
        _repository.Verify(x => x.HardDeleteApprenticeshipLearning(It.IsAny<Guid>()), Times.Never);
    }
}
