using Microsoft.EntityFrameworkCore;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateEnglishAndMathsCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;
using SFA.DAS.Payments.EarningEvents.Messages.External.Commands;
using TechTalk.SpecFlow.Assist;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.StepDefinitions;

[Binding]
public class LegacyApprenticeshipsStepDefinitions
{
    private readonly TestContext _testContext;
    private ApprovedLearningCreatedEvent _event = null!;

    public LegacyApprenticeshipsStepDefinitions(TestContext testContext)
    {
        _testContext = testContext;
    }

    [Given("Learning has created an approved legacy apprenticeship")]
    public void GivenLearningHasCreatedAnApprovedLegacyApprenticeship()
    {
        _event = BuildEvent(Guid.NewGuid(), Guid.NewGuid());
    }

    [Given("the legacy apprenticeship has a care leaver with employer consent")]
    public void GivenACareLeaverWithEmployerConsent()
    {
        _event.IsCareLeaver = true;
        _event.CareLeaverEmployerConsentGiven = true;
    }

    [Given("the legacy apprenticeship has learner ref \"(.*)\"")]
    public void GivenALearnerRef(string learnerRef) => _event.LearnerRef = learnerRef;

    [Given("the legacy apprenticeship's employer is non-levy")]
    public void GivenANonLevyEmployer() => _event.EmployerType = SFA.DAS.Learning.Enums.EmployerType.NonLevy;

    [Given("the legacy apprenticeship is funded by account (.*)")]
    public void GivenAFundingAccount(long fundingAccountId) => _event.FundingAccountId = fundingAccountId;

    [Given("the legacy apprenticeship was withdrawn on (.*)")]
    public void GivenAWithdrawal(DateTime withdrawalDate) => _event.WithdrawalDate = withdrawalDate;

    [Given("the legacy apprenticeship had a break from (.*) to (.*) when expected to end on (.*)")]
    public void GivenABreak(DateTime startDate, DateTime endDate, DateTime expectedEndDate)
    {
        _event.BreaksInLearning.Add(new LearningEpisodeBreakInLearning
        {
            StartDate = startDate,
            EndDate = endDate,
            PriorPeriodExpectedEndDate = expectedEndDate
        });
    }

    [Given("the ApprovedLearningCreated event is received")]
    [When("the ApprovedLearningCreated event is received")]
    public async Task WhenTheEventIsReceived() => await _testContext.TestFunction!.PublishEvent(_event);

    [When("the ApprovedLearningCreated event is received again with different details")]
    public async Task WhenTheEventIsReceivedAgain()
    {
        var repeated = BuildEvent(_event.LearningKey, _event.EpisodeKey);
        repeated.Uln = "9999999999";
        repeated.LegalEntityName = "Changed";
        repeated.WithdrawalDate = new DateTime(2027, 1, 1);

        await _testContext.TestFunction!.PublishEvent(repeated);
    }

    [When("an on-programme update with learning support changes the legacy apprenticeship's price to (.*)")]
    public async Task WhenAnOnProgrammeUpdateChangesThePrice(decimal price)
    {
        _event.Prices.Single().TotalPrice = price;

        await _testContext.TestInnerApi!.Put($"/learning/{_event.LearningKey}/on-programme", new UpdateOnProgrammeRequest
        {
            ApprenticeshipEpisodeKey = _event.EpisodeKey,
            DateOfBirth = _event.DateOfBirth,
            IncludesFundingBandMaximumUpdate = true,
            FundingBandMaximum = 50000,
            Prices = _event.Prices,
            PeriodsInLearning =
            [
                new PeriodInLearningItem { StartDate = _event.Prices.Single().StartDate, OriginalExpectedEndDate = _event.Prices.Single().EndDate }
            ],
            LearningSupport = [new LearningSupportItem { StartDate = _event.Prices.Single().StartDate, EndDate = _event.Prices.Single().EndDate }],
            Care = new Care()
        });
    }

    [When("an English and maths update adds a course with learning support to the legacy apprenticeship")]
    public async Task WhenAnEnglishAndMathsUpdateAddsACourse()
    {
        var price = _event.Prices.Single();

        await _testContext.TestInnerApi!.Put($"/learning/{_event.LearningKey}/english-and-maths", new UpdateEnglishAndMathsRequest
        {
            EnglishAndMaths =
            [
                new EnglishAndMathsItem
                {
                    StartDate = price.StartDate,
                    EndDate = price.EndDate,
                    Course = "Maths",
                    LearnAimRef = "60269533",
                    Amount = 724,
                    PeriodsInLearning = [new PeriodInLearningItem { StartDate = price.StartDate, OriginalExpectedEndDate = price.EndDate }],
                    LearningSupport = [new LearningSupportItem { StartDate = price.StartDate, EndDate = price.EndDate }]
                }
            ]
        });
    }

    [Then("the legacy apprenticeship's English and maths course is stored without earnings")]
    public async Task ThenTheEnglishAndMathsCourseIsStoredWithoutEarnings()
    {
        var learning = await _testContext.SqlDatabase!.GetApprenticeshipLearning(_event.LearningKey);

        var episode = learning!.Episodes.Should().ContainSingle().Subject;
        episode.UsingEarnAndPayCalc.Should().BeFalse();

        var course = episode.EarningsProfile.EnglishAndMathsCourses.Should().ContainSingle().Subject;
        course.LearnAimRef.Trim().Should().Be("60269533");
        course.Amount.Should().Be(724);
        course.Instalments.Should().BeEmpty();
        course.AdditionalPayments.Should().BeEmpty();
    }

    [Then("the legacy apprenticeship is stored as approved without earnings")]
    public async Task ThenItIsStoredAsApprovedWithoutEarnings()
    {
        var additionalPayments = await AssertStoredAsApprovedWithoutOnProgrammeEarnings();

        additionalPayments.Should().BeEmpty();
    }

    [Then("the legacy apprenticeship is stored as approved with only the following additional payments")]
    public async Task ThenItIsStoredAsApprovedWithOnlyTheFollowingAdditionalPayments(Table table)
    {
        var additionalPayments = await AssertStoredAsApprovedWithoutOnProgrammeEarnings();

        additionalPayments.Select(x => (x.AdditionalPaymentType, x.Amount, x.DueDate))
            .Should().BeEquivalentTo(table.CreateSet<AdditionalPaymentRow>().Select(x => (x.Type, x.Amount, x.DueDate)));
    }

    private async Task<List<ApprenticeshipAdditionalPaymentEntity>> AssertStoredAsApprovedWithoutOnProgrammeEarnings()
    {
        var learning = await _testContext.SqlDatabase!.GetApprenticeshipLearning(_event.LearningKey);

        learning.Should().NotBeNull();
        learning!.ApprovalsApprenticeshipId.Should().Be(_event.ApprovalsApprenticeshipId);
        learning.Uln.Should().Be(_event.Uln);
        learning.DateOfBirth.Should().Be(_event.DateOfBirth);
        learning.HasEHCP.Should().Be(_event.HasEHCP);
        learning.IsCareLeaver.Should().Be(_event.IsCareLeaver);
        learning.CareLeaverEmployerConsentGiven.Should().Be(_event.CareLeaverEmployerConsentGiven);

        var episode = learning.Episodes.Should().ContainSingle().Subject;
        episode.Key.Should().Be(_event.EpisodeKey);
        episode.Ukprn.Should().Be(_event.Ukprn);
        episode.TrainingCode.Trim().Should().Be(_event.TrainingCode);
        episode.EmployerAccountId.Should().Be(_event.EmployerAccountId);
        episode.FundingEmployerAccountId.Should().Be(_event.FundingAccountId);
        episode.EmployerType.Should().Be(_event.EmployerType.ToEmployerType());
        episode.LegalEntityName.Should().Be(_event.LegalEntityName);
        episode.WithdrawalDate.Should().Be(_event.WithdrawalDate);
        episode.FundingPlatform.Should().Be(FundingPlatform.SLD);
        episode.UsingEarnAndPayCalc.Should().BeFalse();
        episode.Prices.Select(x => (x.Key, x.StartDate, x.EndDate, x.AgreedPrice))
            .Should().BeEquivalentTo(_event.Prices.Select(x => (x.Key, x.StartDate, x.EndDate, x.TotalPrice)));

        episode.EarningsProfile.IsApproved.Should().BeTrue();
        episode.EarningsProfile.OnProgramTotal.Should().Be(0);
        episode.EarningsProfile.CompletionPayment.Should().Be(0);
        episode.EarningsProfile.Instalments.Should().BeEmpty();
        episode.EarningsProfile.EnglishAndMathsCourses.Should().BeEmpty();

        return episode.EarningsProfile.ApprenticeshipAdditionalPayments;
    }

    [Then("the legacy apprenticeship has the following periods in learning")]
    public async Task ThenItHasTheFollowingPeriodsInLearning(Table table)
    {
        var episode = await _testContext.SqlDatabase!.DbContext.ApprenticeshipLearnings
            .AsNoTracking()
            .Where(x => x.LearningKey == _event.LearningKey)
            .SelectMany(x => x.Episodes)
            .Include(x => x.PeriodsInLearning)
            .SingleAsync();

        episode.PeriodsInLearning
            .Select(x => (x.StartDate, x.EndDate, x.OriginalExpectedEndDate))
            .Should().BeEquivalentTo(table.CreateSet<PeriodInLearningRow>().Select(x => (x.StartDate, x.EndDate, x.OriginalExpectedEndDate)));
    }

    [Then("no payments event is sent for the legacy apprenticeship")]
    public void ThenNoPaymentsEventIsSent()
    {
        _testContext.MessageSession.ReceivedEvents<CalculateGrowthAndSkillsPayments>().Should().BeEmpty();
        _testContext.MessageSession.ReceivedEvents<GrowthAndSkillsPaymentsRecalculatedEvent>().Should().BeEmpty();
    }

    private static ApprovedLearningCreatedEvent BuildEvent(Guid learningKey, Guid episodeKey) => new()
    {
        LearnerKey = Guid.NewGuid(),
        LearningKey = learningKey,
        EpisodeKey = episodeKey,
        ApprovalsApprenticeshipId = 123456,
        Uln = "1000000001",
        DateOfBirth = new DateTime(2008, 5, 6),
        Ukprn = 10005080,
        TrainingCode = "91",
        EmployerAccountId = 111,
        FundingAccountId = 111,
        LegalEntityName = "Legal Entity",
        EmployerType = SFA.DAS.Learning.Enums.EmployerType.Levy,
        Prices =
        [
            new LearningEpisodePrice
            {
                Key = Guid.NewGuid(), StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2028, 9, 30), TotalPrice = 10000
            }
        ]
    };

    private class AdditionalPaymentRow
    {
        public string Type { get; set; } = null!;
        public decimal Amount { get; set; }
        public DateTime DueDate { get; set; }
    }

    private class PeriodInLearningRow
    {
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public DateTime OriginalExpectedEndDate { get; set; }
    }
}
