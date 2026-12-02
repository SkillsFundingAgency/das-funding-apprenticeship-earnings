using FluentAssertions;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.UpdateOnProgrammeCommandHandler;

[TestFixture(true)]
[TestFixture(false)]
public class WhenHiringGrantIsRecalculated(bool usingEarnAndPayCalc) : BaseUpdateCommandHandlerTests
{
    private static readonly DateTime StartDate = new(2026, 10, 1);
    private static readonly DateTime PlannedEndDate = new(2028, 9, 30);

    private ApprenticeshipLearning _learning = null!;
    private ApprenticeshipLearningEntity _entity = null!;
    private ApprenticeshipEpisodeEntity _episode = null!;

    [SetUp]
    public void SetUp()
    {
        _entity = Fixture.BuildLearningModel();
        _entity.DateOfBirth = new DateTime(2006, 5, 6);
        _entity.HasEHCP = false;
        _entity.IsCareLeaver = false;
        _entity.CareLeaverEmployerConsentGiven = false;

        _episode = _entity.Episodes.Single();
        _episode.UsingEarnAndPayCalc = usingEarnAndPayCalc;
        _episode.FundingPlatform = usingEarnAndPayCalc ? FundingPlatform.DAS : FundingPlatform.SLD;
        _episode.EmployerType = EmployerType.NonLevy;
        _episode.FundingBandMaximum = 15000;
        _episode.WithdrawalDate = null;
        _episode.CompletionDate = null;
        _episode.AchievementDate = null;
        _episode.PauseDate = null;
        _episode.IsRemoved = false;
        _episode.EarningsProfile.IsApproved = true;

        var price = _episode.Prices.Single();
        price.StartDate = StartDate;
        price.EndDate = PlannedEndDate;
        price.AgreedPrice = 12000;

        var period = _episode.PeriodsInLearning.Single();
        period.StartDate = StartDate;
        period.EndDate = null;
        period.OriginalExpectedEndDate = PlannedEndDate;

        _learning = ApprenticeshipLearning.Get(_entity);
    }

    [Test]
    public async Task ThenAnEligibleLearnerWithoutTheGrantEarnsIt()
    {
        await Handle(BuildCommand(_learning));

        GrantDueDates().Should().Equal(new DateTime(2026, 12, 29), new DateTime(2027, 9, 30));
    }

    [Test]
    public async Task ThenAnUnrelatedChangeLeavesTheGrantUnchanged()
    {
        GenerateGrant();
        var command = BuildCommand(_learning, fundingBand: 15000);
        command.Request.Prices.Single().TotalPrice = 9000;

        await Handle(command);

        GrantDueDates().Should().Equal(new DateTime(2026, 12, 29), new DateTime(2027, 9, 30));
        GrantAmounts().Should().Equal(1000, 1000);
    }

    [Test]
    public async Task ThenRecalculatingTheSameGrantDoesNotGenerateANewVersion()
    {
        await HandleAndReload();
        var version = _episode.EarningsProfile.Version;

        var result = await Handle(BuildCommand(_learning));

        GrantDueDates().Should().HaveCount(2);
        result.HasNewEarningsProfileVersionBeenGenerated.Should().BeFalse();
        _episode.EarningsProfile.Version.Should().Be(version);
    }

    [Test]
    public async Task ThenALostGrantGeneratesANewVersion()
    {
        GenerateGrant();
        await HandleAndReload();
        var command = BuildCommand(_learning);
        command.Request.DateOfBirth = new DateTime(2000, 1, 1);
        var version = _episode.EarningsProfile.Version;

        var result = await Handle(command);

        result.HasNewEarningsProfileVersionBeenGenerated.Should().BeTrue();
        _episode.EarningsProfile.Version.Should().NotBe(version);
    }

    [TestCase(88, 0)]
    [TestCase(89, 1)]
    [TestCase(363, 1)]
    [TestCase(364, 2)]
    public async Task ThenGrantsDueAfterAWithdrawalAreRemoved(int daysFromStart, int expectedGrants)
    {
        GenerateGrant();
        var command = BuildCommand(_learning);
        command.Request.WithdrawalDate = StartDate.AddDays(daysFromStart);
        command.Request.PeriodsInLearning.Single().EndDate = StartDate.AddDays(daysFromStart);

        await Handle(command);

        GrantDueDates().Should().HaveCount(expectedGrants);
    }

    [Test]
    public async Task ThenReversingAWithdrawalRestoresTheGrant()
    {
        _episode.WithdrawalDate = StartDate.AddDays(30);
        GenerateGrant();
        GrantDueDates().Should().BeEmpty();
        var command = BuildCommand(_learning);
        command.Request.WithdrawalDate = null;

        await Handle(command);

        GrantDueDates().Should().HaveCount(2);
    }

    [Test]
    public async Task ThenGrantsDueAfterCompletionAreRemoved()
    {
        GenerateGrant();
        var command = BuildCommand(_learning);
        command.Request.CompletionDate = StartDate.AddDays(363);

        await Handle(command);

        GrantDueDates().Should().Equal(new DateTime(2026, 12, 29));
    }

    [Test]
    public async Task ThenGrantsDueAfterABreakWithNoReturnAreRemoved()
    {
        GenerateGrant();
        var command = BuildCommand(_learning);
        command.Request.PauseDate = StartDate.AddDays(88);

        await Handle(command);

        GrantDueDates().Should().BeEmpty();
    }

    [Test]
    public async Task ThenTheDueDatesMoveOnAReturnFromABreak()
    {
        GenerateGrant();
        var command = BuildCommand(_learning);
        // 41 day break
        command.Request.PeriodsInLearning.Single().EndDate = StartDate.AddDays(29);
        command.Request.PeriodsInLearning.Add(new() { StartDate = StartDate.AddDays(71), OriginalExpectedEndDate = PlannedEndDate });

        await Handle(command);

        GrantDueDates().Should().Equal(StartDate.AddDays(130), StartDate.AddDays(405));
    }

    [Test]
    public async Task ThenTheDueDatesFollowAChangeOfStartDate()
    {
        GenerateGrant();

        await Handle(BuildStartDateChange(new DateTime(2027, 1, 5)));

        GrantDueDates().Should().Equal(new DateTime(2027, 4, 4), new DateTime(2028, 1, 4));
    }

    [Test]
    public async Task ThenTheGrantIsRemovedWhenTheStartDateMovesBeforeTheGrantBegan()
    {
        GenerateGrant();

        await Handle(BuildStartDateChange(new DateTime(2026, 9, 30)));

        GrantDueDates().Should().BeEmpty();
    }

    [TestCase("2001-10-01", 0)]
    [TestCase("2001-10-02", 2)]
    [TestCase("2010-10-01", 2)]
    [TestCase("2010-10-02", 0)]
    public async Task ThenEligibilityFollowsAChangeOfDateOfBirth(string dateOfBirth, int expectedGrants)
    {
        GenerateGrant();
        var command = BuildCommand(_learning);
        command.Request.DateOfBirth = DateTime.Parse(dateOfBirth);

        await Handle(command);

        GrantDueDates().Should().HaveCount(expectedGrants);
    }

    [Test]
    public async Task ThenAReinstatedLearnerEarnsTheGrant()
    {
        _episode.IsRemoved = true;

        await Handle(BuildCommand(_learning));

        GrantDueDates().Should().HaveCount(2);
    }

    [Test]
    public async Task ThenALevyEmployerDoesNotEarnTheGrant()
    {
        _episode.EmployerType = EmployerType.Levy;

        await Handle(BuildCommand(_learning));

        GrantDueDates().Should().BeEmpty();
    }

    [Test]
    public async Task ThenAnUnapprovedLearnerDoesNotEarnTheGrant()
    {
        _episode.EarningsProfile.IsApproved = false;

        await Handle(BuildCommand(_learning));

        GrantDueDates().Should().BeEmpty();
    }

    private UpdateOnProgrammeCommand.UpdateOnProgrammeCommand BuildStartDateChange(DateTime startDate)
    {
        var command = BuildCommand(_learning, fundingBand: 15000);
        command.Request.Prices.Single().StartDate = startDate;
        command.Request.PeriodsInLearning.Single().StartDate = startDate;
        return command;
    }

    private async Task HandleAndReload()
    {
        await Handle(BuildCommand(_learning));
        _learning = ApprenticeshipLearning.Get(_entity);
    }

    private void GenerateGrant() =>
        _learning.GenerateHiringGrant(_episode.Key, new DateTime(2026, 10, 1), SystemClockServiceMock?.Object!);

    private IEnumerable<ApprenticeshipAdditionalPaymentEntity> Grants() => _episode.EarningsProfile.ApprenticeshipAdditionalPayments
        .Where(x => x.AdditionalPaymentType == InstalmentTypes.EmployerHiringGrant)
        .OrderBy(x => x.DueDate);

    private IEnumerable<DateTime> GrantDueDates() => Grants().Select(x => x.DueDate);

    private IEnumerable<decimal> GrantAmounts() => Grants().Select(x => x.Amount);

    private async Task<UpdateOnProgrammeCommand.UpdateOnProgrammeResult> Handle(UpdateOnProgrammeCommand.UpdateOnProgrammeCommand command)
    {
        var handler = GetUpdateOnProgrammeCommandHandler();
        LearningRepositoryMock.Setup(x => x.GetApprenticeshipLearning(_learning.LearningKey)).ReturnsAsync(_learning);
        return await handler.Handle(command);
    }
}
