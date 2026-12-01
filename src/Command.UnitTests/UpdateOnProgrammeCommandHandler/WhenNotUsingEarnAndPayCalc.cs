using FluentAssertions;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.UpdateOnProgrammeCommandHandler;

[TestFixture]
public class WhenNotUsingEarnAndPayCalc : BaseUpdateCommandHandlerTests
{
    private ApprenticeshipLearning _learning = null!;
    private ApprenticeshipEpisodeEntity _episode = null!;

    [SetUp]
    public void SetUp()
    {
        var entity = Fixture.BuildLearningModel();
        _episode = entity.Episodes.Single();
        _episode.UsingEarnAndPayCalc = false;
        _episode.FundingPlatform = FundingPlatform.SLD;
        _episode.FundingBandMaximum = 0;
        _episode.WithdrawalDate = null;
        _episode.CompletionDate = null;
        _episode.AchievementDate = null;
        _episode.PauseDate = null;
        _episode.IsRemoved = false;
        _episode.EarningsProfile.IsApproved = true;
        _episode.EarningsProfile.OnProgramTotal = 0;
        _episode.EarningsProfile.CompletionPayment = 0;

        // Aged 17, so the calculation would also generate incentives
        entity.DateOfBirth = _episode.Prices.Single().StartDate.AddYears(-17).AddMonths(-1);
        _learning = ApprenticeshipLearning.Get(entity);
    }

    [Test]
    public async Task ThenNoEarningsAreCalculated()
    {
        await Handle(BuildCommand(_learning, fundingBand: 25000));

        _episode.EarningsProfile.Instalments.Should().BeEmpty();
        _episode.EarningsProfile.ApprenticeshipAdditionalPayments.Should().BeEmpty();
        _episode.EarningsProfile.OnProgramTotal.Should().Be(0);
        _episode.EarningsProfile.CompletionPayment.Should().Be(0);
        _episode.EarningsProfile.IsApproved.Should().BeTrue();
        _episode.UsingEarnAndPayCalc.Should().BeFalse();
    }

    [Test]
    public async Task ThenTheDetailsAreStillUpdated()
    {
        var command = BuildCommand(_learning, fundingBand: 25000);
        var start = _episode.Prices.Single().StartDate;
        command.Request.Prices.Single().TotalPrice = 9000;
        command.Request.DateOfBirth = start.AddYears(-20);
        command.Request.WithdrawalDate = start.AddMonths(5);
        command.Request.PauseDate = start.AddMonths(4);
        command.Request.CompletionDate = start.AddMonths(6);
        command.Request.AchievementDate = start.AddMonths(7);
        command.Request.PeriodsInLearning.Single().EndDate = start.AddMonths(5);
        command.Request.Care.HasEHCP = !_learning.HasEHCP;

        await Handle(command);

        _episode.FundingBandMaximum.Should().Be(25000);
        _episode.Prices.Single().AgreedPrice.Should().Be(9000);
        _episode.WithdrawalDate.Should().Be(command.Request.WithdrawalDate);
        _episode.PauseDate.Should().Be(command.Request.PauseDate);
        _episode.CompletionDate.Should().Be(command.Request.CompletionDate);
        _episode.AchievementDate.Should().Be(command.Request.AchievementDate);
        _episode.PeriodsInLearning.Single().EndDate.Should().Be(start.AddMonths(5));
        _learning.DateOfBirth.Should().Be(start.AddYears(-20));
        _learning.HasEHCP.Should().Be(command.Request.Care.HasEHCP);
        LearningRepositoryMock.Verify(x => x.Update(_learning), Times.Once);
    }

    [Test]
    public async Task ThenLearningSupportIsStoredWithoutEarnings()
    {
        var command = BuildCommand(_learning);
        var start = _episode.Prices.Single().StartDate;
        command.Request.LearningSupport = [new LearningSupportItem { StartDate = start, EndDate = start.AddMonths(3) }];

        await Handle(command);

        _episode.EarningsProfile.ApprenticeshipAdditionalPayments.Should().NotBeEmpty()
            .And.OnlyContain(x => x.AdditionalPaymentType == InstalmentTypes.LearningSupport && x.Amount == 0);
    }

    [Test]
    public async Task ThenARemovedEpisodeIsReinstated()
    {
        _episode.IsRemoved = true;

        await Handle(BuildCommand(_learning));

        _episode.IsRemoved.Should().BeFalse();
    }

    [Test]
    public async Task ThenADetailsChangeDoesNotGenerateANewEarningsProfileVersion()
    {
        var command = BuildCommand(_learning, fundingBand: 25000);
        command.Request.Prices.Single().TotalPrice = 9000;

        var result = await Handle(command);

        result.HasNewEarningsProfileVersionBeenGenerated.Should().BeFalse();
    }

    [Test]
    public async Task ThenAWithdrawalStillGeneratesANewEarningsProfileVersion()
    {
        var command = BuildCommand(_learning);
        command.Request.WithdrawalDate = _episode.Prices.Single().StartDate.AddMonths(5);

        var result = await Handle(command);

        result.HasNewEarningsProfileVersionBeenGenerated.Should().BeTrue();
    }

    [Test]
    public async Task ThenEarningsAreStillCalculatedWhenTheEpisodeIsUsingTheCalculation()
    {
        _episode.UsingEarnAndPayCalc = true;
        var start = _episode.Prices.Single().StartDate;
        var command = BuildCommand(_learning, fundingBand: 25000);
        command.Request.LearningSupport = [new LearningSupportItem { StartDate = start, EndDate = start.AddMonths(3) }];

        await Handle(command);

        _episode.EarningsProfile.Instalments.Should().NotBeEmpty();
        _episode.EarningsProfile.ApprenticeshipAdditionalPayments
            .Where(x => x.AdditionalPaymentType == InstalmentTypes.LearningSupport)
            .Should().NotBeEmpty().And.OnlyContain(x => x.Amount > 0);
    }

    private async Task<UpdateOnProgrammeCommand.UpdateOnProgrammeResult> Handle(UpdateOnProgrammeCommand.UpdateOnProgrammeCommand command)
    {
        var handler = GetUpdateOnProgrammeCommandHandler();
        LearningRepositoryMock.Setup(x => x.GetApprenticeshipLearning(_learning.LearningKey)).ReturnsAsync(_learning);
        return await handler.Handle(command);
    }
}
