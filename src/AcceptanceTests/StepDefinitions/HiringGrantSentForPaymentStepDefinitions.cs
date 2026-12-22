using SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.Model;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Payments.EarningEvents.Messages.External;
using SFA.DAS.Payments.EarningEvents.Messages.External.Commands;
using EarningType = SFA.DAS.Payments.EarningEvents.Messages.External.EarningType;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.StepDefinitions;

[Binding]
public class HiringGrantSentForPaymentStepDefinitions
{
    private readonly ScenarioContext _scenarioContext;
    private readonly TestContext _testContext;

    public HiringGrantSentForPaymentStepDefinitions(ScenarioContext scenarioContext, TestContext testContext)
    {
        _scenarioContext = scenarioContext;
        _testContext = testContext;
    }

    [Given("provider (.*) is opted in to earnings but not payments")]
    public void GivenProviderIsOptedInToEarningsButNotPayments(long ukprn)
    {
        _testContext.TestInnerApi!.OptInConfiguration.EarningsOptedInProviders = [ukprn];
        _testContext.TestInnerApi!.OptInConfiguration.PaymentsOptedInProviders = [];
    }

    [Given("the apprenticeship is funded by a levy transfer from another employer")]
    public void GivenTheApprenticeshipIsFundedByALevyTransferFromAnotherEmployer()
    {
        var receivingEmployerAccountId = _scenarioContext.GetEmployerAccountId();
        _scenarioContext.Set<long>(receivingEmployerAccountId + 1, "FundingAccountId");
    }

    [Then("the payments event sent to pv2 has both hiring grant instalments")]
    public void ThenThePaymentsEventSentToPv2HasBothHiringGrantInstalments()
    {
        var periods = GetPeriods(GetApprenticeshipPaymentsEvent());

        var first = periods.Where(p => p.EarningType == EarningType.FirstEmployerHiringPayment).ToList();
        var second = periods.Where(p => p.EarningType == EarningType.SecondEmployerHiringPayment).ToList();

        first.Should().ContainSingle();
        first.Single().AcademicYear.Should().Be(2627);
        first.Single().DeliveryPeriod.Should().Be(5);
        first.Single().Amount.Should().Be(1000);

        second.Should().ContainSingle();
        second.Single().AcademicYear.Should().Be(2728);
        second.Single().DeliveryPeriod.Should().Be(2);
        second.Single().Amount.Should().Be(1000);
    }

    [Then("the payments event sent to pv2 has both foundation apprenticeship hiring grant instalments")]
    public void ThenThePaymentsEventSentToPv2HasBothFoundationApprenticeshipHiringGrantInstalments()
    {
        var periods = GetPeriods(GetApprenticeshipPaymentsEvent());

        var first = periods.Where(p => p.EarningType == EarningType.FirstEmployerHiringPayment).ToList();
        var second = periods.Where(p => p.EarningType == EarningType.SecondEmployerHiringPayment).ToList();

        // Day 90 (2026-12-29) and day 242 (2027-05-30)
        first.Should().ContainSingle();
        first.Single().AcademicYear.Should().Be(2627);
        first.Single().DeliveryPeriod.Should().Be(5);
        first.Single().Amount.Should().Be(1000);

        second.Should().ContainSingle();
        second.Single().AcademicYear.Should().Be(2627);
        second.Single().DeliveryPeriod.Should().Be(10);
        second.Single().Amount.Should().Be(1000);
    }

    [Then("the payments event sent to pv2 has a learning type of (.*)")]
    public void ThenThePaymentsEventSentToPv2HasALearningTypeOf(SFA.DAS.Payments.EarningEvents.Messages.External.LearningType learningType)
    {
        GetApprenticeshipPaymentsEvent().Training.LearningType.Should().Be(learningType);
    }

    [Then("the payments event sent to pv2 also has on-programme and incentive earnings")]
    public void ThenThePaymentsEventSentToPv2AlsoHasOnProgrammeAndIncentiveEarnings()
    {
        var earningTypes = GetPeriods(GetApprenticeshipPaymentsEvent()).Select(p => p.EarningType).ToList();

        earningTypes.Should().Contain(EarningType.Learning);
        earningTypes.Should().Contain(EarningType.First16To18EmployerIncentive);
        earningTypes.Should().Contain(EarningType.First16To18ProviderIncentive);
    }

    [Then("the payments event sent to pv2 has no earnings other than the hiring grant")]
    public void ThenThePaymentsEventSentToPv2HasNoEarningsOtherThanTheHiringGrant()
    {
        GetPeriods(GetApprenticeshipPaymentsEvent()).Select(p => p.EarningType).Should()
            .OnlyContain(t => t == EarningType.FirstEmployerHiringPayment || t == EarningType.SecondEmployerHiringPayment);
    }

    [Then("the payments event sent to pv2 has zero instalment and completion figures")]
    public void ThenThePaymentsEventSentToPv2HasZeroInstalmentAndCompletionFigures()
    {
        var pricePeriods = GetApprenticeshipPaymentsEvent().Earnings.SelectMany(e => e.PricePeriods).ToList();

        pricePeriods.Should().NotBeEmpty();
        pricePeriods.Should().OnlyContain(p => p.NumberOfInstalments == 0 && p.InstalmentAmount == 0 && p.CompletionAmount == 0);
    }

    [Then("the hiring grant in the payments event sent to pv2 is for the receiving employer, funded by the sending employer")]
    public void ThenTheHiringGrantIsForTheReceivingEmployerFundedByTheSendingEmployer()
    {
        var receivingEmployerAccountId = _scenarioContext.GetEmployerAccountId();
        var sendingEmployerAccountId = _scenarioContext.GetFundingAccountId();
        sendingEmployerAccountId.Should().NotBe(receivingEmployerAccountId);

        var grants = GetPeriods(GetApprenticeshipPaymentsEvent())
            .Where(p => p.EarningType is EarningType.FirstEmployerHiringPayment or EarningType.SecondEmployerHiringPayment)
            .ToList();

        grants.Should().HaveCount(2);
        grants.Should().OnlyContain(p => p.Employer.AccountId == receivingEmployerAccountId && p.Employer.FundingAccountId == sendingEmployerAccountId);
    }

    [Then("the payments event sent to pv2 for the current earnings has the following hiring grant instalments")]
    public async Task ThenThePaymentsEventSentToPv2ForTheCurrentEarningsHasTheFollowingHiringGrantInstalments(Table table)
    {
        var paymentsEvent = GetApprenticeshipPaymentsEvent();

        // The latest send must be for the earnings as they stand after the change, not those sent on approval
        paymentsEvent.EarningsId.Should().Be(await GetCurrentEarningsProfileVersion());

        var expected = table.Rows
            .Select(row => (
                EarningType: Enum.Parse<EarningType>(row["EarningType"]),
                AcademicYear: short.Parse(row["AcademicYear"]),
                DeliveryPeriod: byte.Parse(row["DeliveryPeriod"]),
                Amount: decimal.Parse(row["Amount"])))
            .ToList();

        var grants = GetPeriods(paymentsEvent)
            .Where(p => p.EarningType is EarningType.FirstEmployerHiringPayment or EarningType.SecondEmployerHiringPayment)
            .Select(p => (p.EarningType, p.AcademicYear, p.DeliveryPeriod, p.Amount))
            .ToList();

        grants.Should().BeEquivalentTo(expected);
    }

    [Then("the earnings sent to payments on approval are still current")]
    public async Task ThenTheEarningsSentToPaymentsOnApprovalAreStillCurrent()
    {
        var learningKey = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>().LearningKey;

        var paymentsEvents = _testContext.MessageSession.ReceivedEvents<CalculateGrowthAndSkillsPayments>()
            .Where(x => x.Training.CourseType == CourseType.Apprenticeship && x.Training.LearningKey == learningKey)
            .ToList();

        // No new earnings profile version means there is nothing new for payments to be told about
        paymentsEvents.Should().ContainSingle("payments should only have been sent earnings on approval");
        paymentsEvents.Single().EarningsId.Should().Be(await GetCurrentEarningsProfileVersion());
    }

    private async Task<Guid> GetCurrentEarningsProfileVersion()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();
        var dbEntity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);
        var episode = ApprenticeshipLearning.Get(dbEntity!).GetEpisode(request.EpisodeKey);

        return episode.EarningsProfile!.Version;
    }

    private CalculateGrowthAndSkillsPayments GetApprenticeshipPaymentsEvent()
    {
        var learningKey = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>().LearningKey;

        var paymentsEvent = _testContext.MessageSession.ReceivedEvents<CalculateGrowthAndSkillsPayments>()
            .LastOrDefault(x => x.Training.CourseType == CourseType.Apprenticeship && x.Training.LearningKey == learningKey);

        paymentsEvent.Should().NotBeNull("a payments event should be sent on approval");
        return paymentsEvent!;
    }

    private static List<(short AcademicYear, byte DeliveryPeriod, decimal Amount, EarningType EarningType, Employer Employer)> GetPeriods(CalculateGrowthAndSkillsPayments paymentsEvent)
    {
        return paymentsEvent.Earnings
            .SelectMany(e => e.PricePeriods.SelectMany(pp => pp.Periods.Select(p => (e.AcademicYear, p.DeliveryPeriod, p.Amount, p.EarningType, p.Employer))))
            .ToList();
    }
}
