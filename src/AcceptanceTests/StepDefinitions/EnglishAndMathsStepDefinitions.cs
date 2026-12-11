using SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.Model;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateEnglishAndMathsCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.TestHelpers;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using TechTalk.SpecFlow.Assist;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.AcceptanceTests.StepDefinitions;

[Binding]
public class EnglishAndMathsStepDefinitions
{
    private readonly ScenarioContext _scenarioContext;
    private readonly TestContext _testContext;

    public EnglishAndMathsStepDefinitions(ScenarioContext scenarioContext, TestContext testContext)
    {
        _scenarioContext = scenarioContext;
        _testContext = testContext;
    }

    [Given(@"the following english and maths course information is provided")]
    [When(@"the following english and maths completion change request is sent")]
    [When(@"the following english and maths course information is provided")]
    [When(@"the following english and maths withdrawal change request is sent")]
    public async Task GivenTheFollowingMathsAndEnglishCourseInformationIsProvided(Table table)
    {
        var items = table.CreateSet<EnglishAndMathsItem>().ToList();
        foreach (var item in items)
        {
            item.PeriodsInLearning = [new PeriodInLearningItem { StartDate = item.StartDate, EndDate = item.EndDate, OriginalExpectedEndDate = item.EndDate }];
        }

        _scenarioContext.Set(items, "EnglishAndMathsItems");

        var request = new UpdateEnglishAndMathsRequest
        {
            EnglishAndMaths = items
        };
        await PutEnglishAndMaths(request);
    }

    [Given(@"the english and maths course has the following learning support")]
    [When(@"the english and maths course has the following learning support")]
    public async Task GivenTheEnglishAndMathsCourseHasTheFollowingLearningSupport(Table table)
    {
        var learningSupport = table.CreateSet<LearningSupportItem>().ToList();
        var items = _scenarioContext.Get<List<EnglishAndMathsItem>>("EnglishAndMathsItems");
        foreach (var item in items)
        {
            item.LearningSupport = learningSupport;
        }

        var request = new UpdateEnglishAndMathsRequest { EnglishAndMaths = items };
        await PutEnglishAndMaths(request);
    }

    [Given(@"the english and maths course is withdrawn on (.*)")]
    [When(@"the english and maths course is withdrawn on (.*)")]
    [When(@"the english and maths withdrawal date is updated to (.*)")]
    public async Task WhenTheEnglishAndMathsCourseIsWithdrawnOn(DateTime withdrawalDate)
    {
        await UpdateWithdrawalDate(withdrawalDate);
    }

    [When(@"the english and maths withdrawal is removed")]
    public async Task WhenTheEnglishAndMathsWithdrawalIsRemoved()
    {
        await UpdateWithdrawalDate(null);
    }

    private async Task UpdateWithdrawalDate(DateTime? withdrawalDate)
    {
        var items = _scenarioContext.Get<List<EnglishAndMathsItem>>("EnglishAndMathsItems");
        foreach (var item in items)
        {
            item.WithdrawalDate = withdrawalDate;
        }

        var request = new UpdateEnglishAndMathsRequest { EnglishAndMaths = items };
        await PutEnglishAndMaths(request);
    }

    [Given(@"the following English and maths request is sent")]
    [When(@"the following English and maths request is sent")]
    public async Task SendEnglishAndMathsRequest(Table table)
    {
        var data = GetEnglishAndMathsUpdateModel(table);

        var request = _scenarioContext
            .GetUpdateEnglishAndMathsRequestBuilder()
            .WithDataFromSetupModel(data)
            .Build();

        await PutEnglishAndMaths(request);
    }

    private async Task PutEnglishAndMaths(UpdateEnglishAndMathsRequest request)
    {
        var learningKey = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>().LearningKey;
        var response = await _testContext.TestInnerApi.Put<UpdateEnglishAndMathsRequest, UpdateEnglishAndMathsResponseModel>($"/learning/{learningKey}/english-and-maths", request);
        _scenarioContext.Set(response, nameof(UpdateEnglishAndMathsResponseModel));
    }

    [Then(@"english and maths instalments are persisted as follows")]
    public async Task ThenMathsAndEnglishInstalmentsArePersistedAsFollows(Table table)
    {
        var data = table.CreateSet<MathsAndEnglishInstalmentDbExpectationModel>().ToList();

        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();

        var updatedEntity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);

        var mathsAndEnglishCoursesInDb = updatedEntity.Episodes.First().EarningsProfile.EnglishAndMathsCourses;

        // Check number of instalments per course
        var expectedCourses = data.Select(d => d.Course).Distinct().ToList();
        foreach (var course in expectedCourses)
        {
            var expectedInstalmentCount = data.Count(d => d.Course == course);
            var courseInDb = mathsAndEnglishCoursesInDb.SingleOrDefault(x => x.Course.TrimEnd() == course);
            courseInDb.Should().NotBeNull();
            courseInDb.Instalments.Should().HaveCount(expectedInstalmentCount);
        }

        // Check individual instalments
        foreach (var expectedInstalment in data)
        {
            var courseInDb = mathsAndEnglishCoursesInDb.SingleOrDefault(x => x.Course.TrimEnd() == expectedInstalment.Course);
            courseInDb.Should().NotBeNull();

            var hasInstalment = courseInDb.Instalments.Any(x => x.Amount == expectedInstalment.Amount
                                                      && x.AcademicYear == expectedInstalment.AcademicYear
                                                      && x.DeliveryPeriod == expectedInstalment.DeliveryPeriod
                                                      && x.Type == expectedInstalment.Type);

            hasInstalment.Should().BeTrue($"Expected to find instalment for course {expectedInstalment.Course} with Amount {expectedInstalment.Amount}, AcademicYear {expectedInstalment.AcademicYear}, DeliveryPeriod {expectedInstalment.DeliveryPeriod}, Type {expectedInstalment.Type}");
            courseInDb.Instalments.Should()
                .Contain(x => x.Amount == expectedInstalment.Amount
                              && x.AcademicYear == expectedInstalment.AcademicYear
                              && x.DeliveryPeriod == expectedInstalment.DeliveryPeriod
                              && x.Type == expectedInstalment.Type);
        }
    }

    [Then(@"the english and maths earnings history is maintained")]
    public async Task ThenTheEnglishAndMathsEarningsHistoryIsMaintained()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();

        await WaitHelper.WaitForItAsync(async () =>
        {
            var updatedEntity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);
            var courses = updatedEntity!.Episodes.First().EarningsProfile.EnglishAndMathsCourses;

            if (courses.Count == 0)
            {
                return false;
            }

            foreach (var course in courses)
            {
                var history = await _testContext.SqlDatabase.GetEnglishAndMathsHistory(course.Key);
                if (history.FirstOrDefault()?.Version != course.Version)
                {
                    return false;
                }
            }

            return true;
        }, "English and maths earnings history was not archived for the latest version of each course");
    }

    [Then(@"no english and maths earnings are persisted")]
    public async Task ThenNoMathsAndEnglishInstalmentsArePersisted()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();

        var updatedEntity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);

        var mathsAndEnglishInstalmentsInDb = updatedEntity.Episodes.First().EarningsProfile.EnglishAndMathsCourses.SelectMany(x => x.Instalments);

        mathsAndEnglishInstalmentsInDb.Should().BeEmpty();
    }

    [Then(@"english and maths learning support earnings are persisted as follows")]
    public async Task ThenEnglishAndMathsLearningSupportEarningsArePersistedAsFollows(Table table)
    {
        var data = table.CreateSet<AdditionalPaymentDbExpectationModel>().ToList();

        var learningSupportInDb = await GetEnglishAndMathsAdditionalPayments();

        learningSupportInDb.Should().HaveCount(data.Count);

        foreach (var expected in data)
        {
            learningSupportInDb.Should()
                .Contain(x => x.Amount == expected.Amount
                              && x.DueDate == expected.DueDate
                              && x.AdditionalPaymentType == expected.Type);
        }
    }

    [Then(@"no english and maths learning support earnings are persisted")]
    public async Task ThenNoEnglishAndMathsLearningSupportEarningsArePersisted()
    {
        var learningSupportInDb = await GetEnglishAndMathsAdditionalPayments();

        learningSupportInDb.Should().BeEmpty();
    }

    private async Task<List<EnglishAndMathsAdditionalPaymentEntity>> GetEnglishAndMathsAdditionalPayments()
    {
        var request = _scenarioContext.Get<CreateUnapprovedApprenticeshipLearningRequest>();

        var updatedEntity = await _testContext.SqlDatabase.GetApprenticeshipLearning(request.LearningKey);

        return updatedEntity!.Episodes.First().EarningsProfile.EnglishAndMathsCourses
            .SelectMany(x => x.AdditionalPayments)
            .ToList();
    }

    private UpdateEnglishAndMathsModel GetEnglishAndMathsUpdateModel(Table table)
    {
        var data = table.CreateSet<KeyValueModel>().ToList();
        var model = new UpdateEnglishAndMathsModel();

        var periodsInLearningData = data.Where(x => x.Key == nameof(UpdateEnglishAndMathsModel.PeriodsInLearning));

        if (periodsInLearningData.Any())
            model.PeriodsInLearning.SetValue(periodsInLearningData.Select(x => x.ToObject<PeriodInLearningItem>()).ToList());

        foreach (var item in data)
        {
            switch (item.Key)
            {
                case nameof(UpdateEnglishAndMathsModel.StartDate):
                    model.StartDate.SetValue(item.ToDateTime());
                    break;

                case nameof(UpdateEnglishAndMathsModel.EndDate):
                    model.EndDate.SetValue(item.ToDateTime());
                    break;

                case nameof(UpdateEnglishAndMathsModel.Course):
                    model.Course.SetValue(item.Value);
                    break;

                case nameof(UpdateEnglishAndMathsModel.LearnAimRef):
                    model.LearnAimRef.SetValue(item.Value);
                    break;

                case nameof(UpdateEnglishAndMathsModel.Amount):
                    model.Amount.SetValue(item.ToDecimalValue());
                    break;

                case nameof(UpdateEnglishAndMathsModel.WithdrawalDate):
                    model.WithdrawalDate.SetValue(item.ToNullableDateTime());
                    break;

                case nameof(UpdateEnglishAndMathsModel.CombinedFundingAdjustmentPercentage):
                    model.CombinedFundingAdjustmentPercentage.SetValue(item.ToNullableInt());
                    break;

                case nameof(UpdateEnglishAndMathsModel.CompletionDate):
                    model.CompletionDate.SetValue(item.ToNullableDateTime());
                    break;

                case nameof(UpdateEnglishAndMathsModel.PauseDate):
                    model.PauseDate.SetValue(item.ToNullableDateTime());
                    break;
            }
        }

        return model;
    }

}
