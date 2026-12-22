using SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.Model;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Learning.Types;
using TechTalk.SpecFlow.Assist;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.StepDefinitions;

[Binding]
public class ApproveLearningStepDefinitions
{
    private readonly ScenarioContext _scenarioContext;
    private readonly TestContext _testContext;

    public ApproveLearningStepDefinitions(ScenarioContext scenarioContext, TestContext testContext)
    {
        _scenarioContext = scenarioContext;
        _testContext = testContext;
    }

    [Given("an apprenticeship has been created as a draft with the following information")]
    public async Task GivenAnApprenticeshipHasBeenCreatedAsADraft(Table table)
    {
        var request = table.CreateInstance<UnapprovedApprenticeshipSetupModel>().ToApiRequest();

        _scenarioContext.Set(request);

        await _testContext.TestInnerApi.Post("/learning", request);
    }

    [Given("an apprenticeship learning request is prepared with the following information")]
    public void GivenAnApprenticeshipLearningRequestIsPreparedWithTheFollowingInformation(Table table)
    {
        var request = table.CreateInstance<UnapprovedApprenticeshipSetupModel>().ToApiRequest();
        _scenarioContext.Set(request);
    }

    [Given("the apprenticeship is marked as not a new apprenticeship learner")]
    public void GivenTheApprenticeshipIsMarkedAsNotANewApprenticeshipLearner()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        request.IsNewApprenticeshipLearner = false;
        _scenarioContext.Set(request);
    }

    [Given("the apprenticeship creation request is submitted")]
    [When("the apprenticeship creation request is submitted")]
    public async Task WhenTheApprenticeshipCreationRequestIsSubmitted()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        await _testContext.TestInnerApi.Post("/learning", request);
    }

    [Given("the apprenticeship earnings profile is not yet approved")]
    public async Task GivenTheApprenticeshipEarningsProfileIsNotYetApproved()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);
        entity!.Episodes.Single(x => x.Key == request.EpisodeKey).EarningsProfile.IsApproved.Should().BeFalse();
    }

    [Given("the opt in start date is (.*)")]
    public void GivenTheOptInStartDateIs(DateTime startDate)
    {
        _testContext.TestInnerApi!.OptInConfiguration.StartDate = startDate;
    }

    [Given("provider (.*) is the only provider opted in to earnings and payments")]
    public void GivenTheOnlyProviderOptedIn(long ukprn)
    {
        _testContext.TestInnerApi!.OptInConfiguration.EarningsOptedInProviders = [ukprn];
        _testContext.TestInnerApi!.OptInConfiguration.PaymentsOptedInProviders = [ukprn];
    }

    [When("the draft apprenticeship is submitted again with its start date corrected from (.*) to (.*)")]
    public async Task WhenTheDraftIsSubmittedAgainWithItsStartDateCorrected(DateTime originalStartDate, DateTime correctedStartDate)
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        request.Prices.Single().StartDate.Should().Be(originalStartDate);

        request.Prices.Single().StartDate = correctedStartDate;
        request.PeriodsInLearning.Single().StartDate = correctedStartDate;

        await _testContext.TestInnerApi.Post("/learning", request);
    }

    [Given("the draft apprenticeship is submitted again, withdrawn on (.*)")]
    public async Task GivenTheDraftIsSubmittedAgainWithdrawn(DateTime withdrawalDate)
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        request.WithdrawalDate = withdrawalDate;

        await _testContext.TestInnerApi.Post("/learning", request);
    }

    [Then("the apprenticeship has earnings, is flagged as using earn and pay calc and is paid by DAS")]
    public async Task ThenTheApprenticeshipHasEarningsAndIsPaidByDas()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);

        var episode = entity!.Episodes.Single(x => x.Key == request.EpisodeKey);
        episode.Prices.Single().StartDate.Should().Be(request.Prices.Single().StartDate);
        episode.UsingEarnAndPayCalc.Should().BeTrue();
        episode.FundingPlatform.Should().Be(FundingPlatform.DAS);
        episode.EarningsProfile.Instalments.Should().NotBeEmpty();
    }

    [Given("the apprenticeship is stored without earnings and flagged as not using earn and pay calc")]
    [Then("the apprenticeship is stored without earnings and flagged as not using earn and pay calc")]
    public async Task ThenTheApprenticeshipIsStoredWithoutEarnings()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);

        entity.Should().NotBeNull();
        var episode = entity!.Episodes.Single(x => x.Key == request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeFalse();
        episode.FundingPlatform.Should().Be(FundingPlatform.SLD);
        episode.EarningsProfile.Should().NotBeNull();
        episode.EarningsProfile.IsApproved.Should().BeFalse();
        episode.EarningsProfile.OnProgramTotal.Should().Be(0);
        episode.EarningsProfile.CompletionPayment.Should().Be(0);
        episode.EarningsProfile.Instalments.Should().BeEmpty();
        episode.EarningsProfile.ApprenticeshipAdditionalPayments.Should().OnlyContain(x => x.Amount == 0);
    }

    [Then("the approved apprenticeship has no on-programme earnings and a latest price of (.*)")]
    public async Task ThenTheApprovedApprenticeshipHasNoOnProgrammeEarnings(decimal latestPrice)
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);

        var episode = entity!.Episodes.Single(x => x.Key == request.EpisodeKey);
        episode.UsingEarnAndPayCalc.Should().BeFalse();
        episode.FundingPlatform.Should().Be(FundingPlatform.SLD);
        episode.Prices.MaxBy(x => x.StartDate)!.AgreedPrice.Should().Be(latestPrice);
        episode.EarningsProfile.IsApproved.Should().BeTrue();
        episode.EarningsProfile.OnProgramTotal.Should().Be(0);
        episode.EarningsProfile.CompletionPayment.Should().Be(0);
        episode.EarningsProfile.Instalments.Should().BeEmpty();
    }

    [Given("the employer is non-levy")]
    public void GivenTheEmployerIsNonLevy()
    {
        _scenarioContext.Set(SFA.DAS.Learning.Enums.EmployerType.NonLevy, "EmployerType");
    }

    [Given("a LearningApproved event is received for the apprenticeship")]
    [When("a LearningApproved event is received for the apprenticeship")]
    public async Task WhenLearningApprovedEventReceivedForApprenticeship()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var learningApprovedEvent = new LearningApprovedEvent
        {
            LearningKey = request.LearningKey,
            EpisodeKey = request.EpisodeKey,
            ApprovalsApprenticeshipId = _scenarioContext.GetApprovalsApprenticeshipId(),
            EmployerAccountId = _scenarioContext.GetEmployerAccountId(),
            FundingAccountId = _scenarioContext.GetFundingAccountId(),
            LearnerKey = _scenarioContext.GetLearnerKey(),
            LearnerRef = _scenarioContext.GetLearnerRef(),
            EmployerType = _scenarioContext.GetEmployerType()
        };
        _scenarioContext.Set(learningApprovedEvent);
        await _testContext.TestFunction.PublishEvent(learningApprovedEvent);
    }

    [Given("an EpisodeApproved event is received for the apprenticeship")]
    [When("an EpisodeApproved event is received for the apprenticeship")]
    public async Task WhenEpisodeApprovedEventReceivedForApprenticeship()
    {
        // Raised by Learning once Approvals approve a change (e.g. a change of start date) that needed further approval
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var episodeApprovedEvent = new EpisodeApprovedEvent
        {
            LearningKey = request.LearningKey,
            EpisodeKey = request.EpisodeKey,
            LearnerKey = _scenarioContext.GetLearnerKey(),
            LearnerRef = _scenarioContext.GetLearnerRef()
        };
        await _testContext.TestFunction.PublishEvent(episodeApprovedEvent);
    }

    [Then("the apprenticeship earnings profile is marked as approved")]
    public async Task ThenApprenticeshipEarningsProfileIsApproved()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);
        var episode = entity!.Episodes.Single(x => x.Key == request.EpisodeKey);

        episode.EarningsProfile.IsApproved.Should().BeTrue();
        episode.EmployerAccountId.Should().Be(_scenarioContext.GetEmployerAccountId());
        episode.FundingEmployerAccountId.Should().Be(_scenarioContext.GetFundingAccountId());
        episode.EmployerType.Should().Be(_scenarioContext.GetEmployerType().ToEmployerType());
        entity.ApprovalsApprenticeshipId.Should().Be(_scenarioContext.GetApprovalsApprenticeshipId());
    }

    [Given("a LearningApproved event is received for the short course")]
    [When("a LearningApproved event is received for the short course")]
    [Given("the Short Course is approved by the Employer")]
    [When("the Short Course is approved by the Employer")]
    public async Task WhenLearningApprovedEventReceived()
    {
        var request = _scenarioContext.Get<CreateUnapprovedShortCourseLearningRequest>();
        var learningApprovedEvent = new LearningApprovedEvent { 
            LearningKey = request.LearningKey, 
            EpisodeKey = request.EpisodeKey, 
            ApprovalsApprenticeshipId = _scenarioContext.GetApprovalsApprenticeshipId(),
            EmployerAccountId = _scenarioContext.GetEmployerAccountId(), 
            FundingAccountId = _scenarioContext.GetFundingAccountId(), 
            LearnerKey = _scenarioContext.GetLearnerKey(),
            LearnerRef = _scenarioContext.GetLearnerRef(),
            EmployerType = _scenarioContext.GetEmployerType()
        };
        _scenarioContext.Set(learningApprovedEvent);
        await _testContext.TestFunction.PublishEvent(learningApprovedEvent);
    }

    [Given(@"the short course earnings profile is not yet approved")]
    public async Task GivenTheShortCourseEarningsProfileIsNotYetApproved()
    {
        var request = _scenarioContext.Get<CreateUnapprovedShortCourseLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetShortCourseLearning(request.LearningKey);
        entity!.Episodes.First().EarningsProfile.IsApproved.Should().BeFalse();
    }


    [Then("the short course earnings profile is marked as approved")]
    public async Task ThenShortCourseEarningsProfileIsApproved()
    {
        var request = _scenarioContext.Get<CreateUnapprovedShortCourseLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetShortCourseLearning(request.LearningKey);
        entity!.Episodes.First().EarningsProfile.IsApproved.Should().BeTrue();
    }

    [Then("the short course earnings profile for the current episode is marked as approved")]
    public async Task ThenShortCourseEarningsProfileForCurrentEpisodeIsApproved()
    {
        var request = _scenarioContext.Get<CreateUnapprovedShortCourseLearningRequest>();
        var entity = await _testContext.SqlDatabase.GetShortCourseLearning(request.LearningKey);
        entity!.Episodes.Single(e => e.Key == request.EpisodeKey).EarningsProfile.IsApproved.Should().BeTrue();
    }
}
