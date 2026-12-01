using AutoFixture;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateEnglishAndMathsCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.UpdateEnglishAndMathCommandHandler;

[TestFixture]
public class WhenNotUsingEarnAndPayCalc
{
    private static readonly DateTime StartDate = new(2026, 10, 1);
    private static readonly DateTime EndDate = new(2027, 9, 30);

    [Test]
    public async Task ThenTheCourseIsStoredWithoutInstalments()
    {
        var course = await UpdateWithOneCourse(usingEarnAndPayCalc: false);

        course.Instalments.Should().BeEmpty();
        course.StartDate.Should().Be(StartDate);
        course.EndDate.Should().Be(EndDate);
        course.Course.Should().Be("Maths");
        course.LearnAimRef.Should().Be("60269533");
        course.Amount.Should().Be(724);
        course.CombinedFundingAdjustmentPercentage.Should().Be(0.5m);
        course.WithdrawalDate.Should().Be(new DateTime(2027, 6, 1));
        course.CompletionDate.Should().Be(new DateTime(2027, 7, 1));
        course.PauseDate.Should().Be(new DateTime(2027, 5, 1));
        course.PeriodsInLearning.Should().ContainSingle(x => x.StartDate == StartDate && x.EndDate == null && x.OriginalExpectedEndDate == EndDate);
    }

    [Test]
    public async Task ThenLearningSupportIsStoredWithoutEarnings()
    {
        var course = await UpdateWithOneCourse(usingEarnAndPayCalc: false);

        course.AdditionalPayments.Should().NotBeEmpty().And.OnlyContain(x => x.Amount == 0);
    }

    [Test]
    public async Task ThenEarningsAreStillCalculatedWhenTheEpisodeIsUsingTheCalculation()
    {
        var course = await UpdateWithOneCourse(usingEarnAndPayCalc: true);

        course.Instalments.Should().NotBeEmpty();
        course.AdditionalPayments.Should().NotBeEmpty().And.OnlyContain(x => x.Amount > 0);
    }

    private static async Task<EnglishAndMathsEntity> UpdateWithOneCourse(bool usingEarnAndPayCalc)
    {
        var entity = new Fixture().BuildLearningModel();
        var episode = entity.Episodes.Single();
        episode.UsingEarnAndPayCalc = usingEarnAndPayCalc;
        var learning = ApprenticeshipLearning.Get(entity);

        var repository = new Mock<ILearningRepository>();
        repository.Setup(x => x.GetApprenticeshipLearning(learning.LearningKey)).ReturnsAsync(learning);
        var systemClock = new Mock<ISystemClockService>();
        systemClock.Setup(x => x.UtcNow).Returns(DateTime.UtcNow);

        var request = new UpdateEnglishAndMathsRequest
        {
            EnglishAndMaths =
            [
                new EnglishAndMathsItem
                {
                    StartDate = StartDate,
                    EndDate = EndDate,
                    Course = "Maths",
                    LearnAimRef = "60269533",
                    Amount = 724,
                    CombinedFundingAdjustmentPercentage = 0.5m,
                    WithdrawalDate = new DateTime(2027, 6, 1),
                    CompletionDate = new DateTime(2027, 7, 1),
                    PauseDate = new DateTime(2027, 5, 1),
                    PeriodsInLearning = [new PeriodInLearningItem { StartDate = StartDate, OriginalExpectedEndDate = EndDate }],
                    LearningSupport = [new LearningSupportItem { StartDate = StartDate, EndDate = EndDate }]
                }
            ]
        };

        var handler = new UpdateEnglishAndMathsCommandHandler(
            Mock.Of<ILogger<UpdateEnglishAndMathsCommandHandler>>(), repository.Object, systemClock.Object);

        await handler.Handle(new UpdateEnglishAndMathsCommand.UpdateEnglishAndMathsCommand(learning.LearningKey, request));

        return episode.EarningsProfile.EnglishAndMathsCourses.Single();
    }
}
