using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutProviderCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.OptOutProviderCommandHandler;

[TestFixture]
public class WhenOptingOutProvider
{
    private const long Ukprn = 10005090;
    private Mock<IProviderOptOutRepository> _repository = null!;
    private Mock<ISystemClockService> _systemClock = null!;
    private ApprenticeshipOptInConfiguration _config = null!;
    private OptOutProviderCommand.OptOutProviderCommandHandler _handler = null!;

    [SetUp]
    public void SetUp()
    {
        _repository = new Mock<IProviderOptOutRepository>();
        _systemClock = new Mock<ISystemClockService>();
        _config = new ApprenticeshipOptInConfiguration { OptOutCutOffDay = 20 };
        _handler = new OptOutProviderCommand.OptOutProviderCommandHandler(
            _repository.Object, _systemClock.Object, _config, Mock.Of<ILogger<OptOutProviderCommand.OptOutProviderCommandHandler>>());

        _repository
            .Setup(x => x.GetOrAdd(It.IsAny<long>(), It.IsAny<DateTime>(), It.IsAny<DateTime>()))
            .ReturnsAsync((long ukprn, DateTime cutOff, DateTime now) => new ProviderOptOutEntity { Ukprn = ukprn, EarningsCutOffDate = cutOff, OptedOutOn = now });
    }

    [TestCase("2026-12-19", "2026-12-01")]
    [TestCase("2026-12-20", "2027-01-01")]
    public async Task ThenTheCutOffDependsOnTheDayOfTheMonth(string today, string expectedCutOff)
    {
        _systemClock.Setup(x => x.UtcNow).Returns(new DateTimeOffset(DateTime.Parse(today), TimeSpan.Zero));

        var result = await _handler.Handle(new OptOutProviderCommand.OptOutProviderCommand(Ukprn));

        result.EarningsCutOffDate.Should().Be(DateTime.Parse(expectedCutOff));
        _repository.Verify(x => x.GetOrAdd(Ukprn, DateTime.Parse(expectedCutOff), It.IsAny<DateTime>()), Times.Once);
    }

    [Test]
    public async Task ThenTheCutOffDayComesFromConfiguration()
    {
        _config.OptOutCutOffDay = 10;
        _systemClock.Setup(x => x.UtcNow).Returns(new DateTimeOffset(new DateTime(2026, 12, 10), TimeSpan.Zero));

        var result = await _handler.Handle(new OptOutProviderCommand.OptOutProviderCommand(Ukprn));

        result.EarningsCutOffDate.Should().Be(new DateTime(2027, 1, 1));
    }

    [Test]
    public async Task ThenARepeatedOptOutKeepsTheOriginalCutOff()
    {
        _systemClock.Setup(x => x.UtcNow).Returns(new DateTimeOffset(new DateTime(2027, 3, 25), TimeSpan.Zero));
        var original = new ProviderOptOutEntity { Ukprn = Ukprn, EarningsCutOffDate = new DateTime(2027, 1, 1), OptedOutOn = new DateTime(2026, 12, 21) };
        _repository.Setup(x => x.GetOrAdd(Ukprn, It.IsAny<DateTime>(), It.IsAny<DateTime>())).ReturnsAsync(original);

        var result = await _handler.Handle(new OptOutProviderCommand.OptOutProviderCommand(Ukprn));

        result.EarningsCutOffDate.Should().Be(new DateTime(2027, 1, 1));
    }
}
