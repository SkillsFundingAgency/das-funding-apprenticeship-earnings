using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateEnglishAndMathsCommand;

public record UpdateEnglishAndMathsResult(
    bool HasNewEarningsProfileVersionBeenGenerated,
    List<Guid> CreatedCourseKeys,
    List<Guid> ChangedCourseKeys,
    List<Guid> RemovedCourseKeys,
    List<Guid> ReinstatedCourseKeys)
{
    public UpdateEnglishAndMathsResult(bool hasNewEarningsProfileVersionBeenGenerated) : this(hasNewEarningsProfileVersionBeenGenerated, [], [], [], []) { }
}

public class UpdateEnglishAndMathsCommandHandler : ICommandHandler<UpdateEnglishAndMathsCommand, UpdateEnglishAndMathsResult>
{
    private readonly ILogger<UpdateEnglishAndMathsCommandHandler> _logger;
    private readonly ILearningRepository _learningRepository;
    private readonly ISystemClockService _systemClock;

    public UpdateEnglishAndMathsCommandHandler(
        ILogger<UpdateEnglishAndMathsCommandHandler> logger,
        ILearningRepository learningRepository,
        ISystemClockService systemClock)
    {
        _logger = logger;
        _learningRepository = learningRepository;
        _systemClock = systemClock;
    }

    public async Task<UpdateEnglishAndMathsResult> Handle(UpdateEnglishAndMathsCommand command, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Handling UpdateEnglishAndMathsCommand for learning {LearningKey}", command.LearningKey);

        var learningDomainModel = await _learningRepository.GetApprenticeshipLearning(command.LearningKey);

        if (learningDomainModel == null)
        {
            _logger.LogInformation(
                "No draft Earnings found for LearningKey {LearningKey} on update - expected when earnings generation is disabled",
                command.LearningKey);
            return new UpdateEnglishAndMathsResult(false);
        }

        var currentEpisode = learningDomainModel.GetCurrentEpisode(_systemClock);
        var englishAndMathsCourses = BuildEnglishAndMathsCourses(command, currentEpisode.UsingEarnAndPayCalc);

        learningDomainModel.UpdateEnglishAndMathsCourses(englishAndMathsCourses, _systemClock);

        await _learningRepository.Update(learningDomainModel);

        _logger.LogInformation("Successfully handled UpdateEnglishAndMathsCommand for apprenticeship {LearningKey}", command.LearningKey);
        var courseChanges = currentEpisode.EarningsProfile!.EnglishAndMathsCourseChanges;

        _logger.LogInformation("English and Maths course changes for apprenticeship {LearningKey} - Created: {Created}, Changed: {Changed}, Removed: {Removed}, Reinstated: {Reinstated}",
            command.LearningKey, courseChanges.Created.Count, courseChanges.Changed.Count, courseChanges.Removed.Count, courseChanges.Reinstated.Count);

        return new UpdateEnglishAndMathsResult(
            currentEpisode.HasEarningsProfileVersionUpdate,
            courseChanges.Created,
            courseChanges.Changed,
            courseChanges.Removed,
            courseChanges.Reinstated);
    }

    private List<EnglishAndMaths> BuildEnglishAndMathsCourses(UpdateEnglishAndMathsCommand command, bool calculate)
    {
        _logger.LogInformation("Building English and Maths details to domain models for apprenticeship {LearningKey}", command.LearningKey);
        
        var courses = new List<EnglishAndMaths>();
        foreach (var detail in command.EnglishAndMathsDetails)
        {
            var learningSupportPayments = detail.LearningSupport
                .SelectMany(x => calculate
                    ? LearningSupportPayments.GenerateLearningSupportPayments(x.StartDate, x.EndDate)
                    : LearningSupportPayments.GenerateLearningSupportPaymentsWithoutEarnings(x.StartDate, x.EndDate))
                .DistinctBy(x => new { x.AcademicYear, x.DeliveryPeriod, x.DueDate })
                .Select(p => new EnglishAndMathsAdditionalPayment(p.AcademicYear, p.DeliveryPeriod, p.Amount, p.DueDate, p.AdditionalPaymentType))
                .ToList();

            var course = calculate
                ? new EnglishAndMaths(detail.StartDate, detail.EndDate, detail.Course, detail.LearnAimRef, detail.Amount, detail.WithdrawalDate, detail.CompletionDate, detail.PauseDate, detail.CombinedFundingAdjustmentPercentage, detail.PeriodsInLearning, learningSupportPayments)
                : EnglishAndMaths.CreateWithoutEarnings(detail.StartDate, detail.EndDate, detail.Course, detail.LearnAimRef, detail.Amount, detail.WithdrawalDate, detail.CompletionDate, detail.PauseDate, detail.CombinedFundingAdjustmentPercentage, detail.PeriodsInLearning, learningSupportPayments);
            courses.Add(course);
        }

        _logger.LogInformation("{CourseCount} English and Maths courses built for apprenticeship {LearningKey}", courses.Count, command.LearningKey);
        return courses;
    }
}