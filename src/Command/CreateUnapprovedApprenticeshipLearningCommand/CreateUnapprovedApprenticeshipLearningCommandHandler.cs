using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Factories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.Apprenticeship;
using EnglishAndMathsDomainModel = SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMaths;
using EnglishAndMathsAdditionalPayment = SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models.EnglishAndMaths.EnglishAndMathsAdditionalPayment;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using System.Text.Json;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateUnapprovedApprenticeshipLearningCommand;

public class CreateUnapprovedApprenticeshipLearningCommandHandler
    : ICommandHandler<CreateUnapprovedApprenticeshipLearningCommand>
{
    private readonly ILogger<CreateUnapprovedApprenticeshipLearningCommandHandler> _logger;
    private readonly ILearningFactory _learningFactory;
    private readonly ILearningRepository _learningRepository;
    private readonly ISystemClockService _systemClock;
    private readonly ApprenticeshipOptInConfiguration _apprenticeshipOptInConfiguration;

    public CreateUnapprovedApprenticeshipLearningCommandHandler(
        ILogger<CreateUnapprovedApprenticeshipLearningCommandHandler> logger,
        ILearningFactory learningFactory,
        ILearningRepository learningRepository,
        ISystemClockService systemClock,
        ApprenticeshipOptInConfiguration apprenticeshipOptInConfiguration)
    {
        _logger = logger;
        _learningFactory = learningFactory;
        _learningRepository = learningRepository;
        _systemClock = systemClock;
        _apprenticeshipOptInConfiguration = apprenticeshipOptInConfiguration;
    }

    public async Task Handle(
        CreateUnapprovedApprenticeshipLearningCommand command,
        CancellationToken cancellationToken = default)
    {
        var request = command.Request;

        _logger.LogInformation("Handling CreateUnapprovedApprenticeshipLearningCommand for learning {LearningKey}", request.LearningKey);

        var fundingBandMaximum = request.OnProgramme.FundingBandMaximum
                                 ?? throw new ArgumentException(
                                     $"FundingBandMaximum is required for draft apprenticeship learning. LearningKey: {request.LearningKey}");
        var learning = await _learningRepository.GetApprenticeshipLearning(request.LearningKey);

        //existing learning, existing episode
        if (learning != null && learning.HasEpisode(request.EpisodeKey))
        {
            var episode = learning.GetEpisode(request.EpisodeKey);

            UpdateFundingPlatformIfUnapproved(episode, request);

            if (!IsOptedIntoEarnings(request))
            {
                _logger.LogInformation("Apprenticeship did not meet opt-in criteria for learning {LearningKey}", request.LearningKey);

                //remove the existing unapproved episode in this scenario instead of updating it (FLP-2012 AC5)
                if (!episode.IsApproved)
                {
                    episode.Remove(learning, _systemClock);
                    await _learningRepository.Update(learning);
                }

                return;
            }

            UpdateAndCalculate(learning, request, fundingBandMaximum);
            await _learningRepository.Update(learning);
        }
        //existing learning, new episode
        else if (learning != null)
        {
            if (!IsOptedIntoEarnings(request))
            {
                _logger.LogInformation("Apprenticeship did not meet opt-in criteria for learning {LearningKey}", request.LearningKey);
                return;
            }

            learning.AddUnapprovedEpisode(
                request,
                fundingBandMaximum,
                request.ToEpisodePeriodsInLearning());

            UpdateAndCalculate(learning, request, fundingBandMaximum);
            await _learningRepository.Update(learning);
        }
        //new learning & episode
        else if (request.IsNewApprenticeshipLearner)
        {
            if (!IsOptedIntoEarnings(request))
            {
                _logger.LogInformation("Apprenticeship did not meet opt-in criteria for learning {LearningKey}", request.LearningKey);
                return;
            }

            var newLearning = _learningFactory.CreateNewUnapprovedApprenticeship(request, fundingBandMaximum, GetFundingPlatform(request));

            UpdateAndCalculate(newLearning, request, fundingBandMaximum);
            await _learningRepository.Add(newLearning);
        }

        _logger.LogInformation(
            "Successfully handled CreateUnapprovedApprenticeshipLearningCommand for learning {LearningKey}",
            request.LearningKey);
    }

    private void UpdateFundingPlatformIfUnapproved(ApprenticeshipEpisode episode, CreateUnapprovedApprenticeshipLearningRequest request)
    {
        if (episode.IsApproved) return;

        episode.SetFundingPlatform(GetFundingPlatform(request));
    }

    private FundingPlatform GetFundingPlatform(CreateUnapprovedApprenticeshipLearningRequest request)
    {
        var isPaidByDas = request.IsNewApprenticeshipLearner
            && IsOptedIntoEarnings(request)
            && IsOptedIntoPayments(request);

        return isPaidByDas ? FundingPlatform.DAS : FundingPlatform.SLD;
    }

    private bool IsOptedIntoEarnings(CreateUnapprovedApprenticeshipLearningRequest request)
    {
        return _apprenticeshipOptInConfiguration.StartDate <= request.PeriodsInLearning.Min(x => x.StartDate)
            && _apprenticeshipOptInConfiguration.EarningsOptedInProviders.Contains(request.OnProgramme.Ukprn);
    }

    private bool IsOptedIntoPayments(CreateUnapprovedApprenticeshipLearningRequest request)
    {
        return _apprenticeshipOptInConfiguration.PaymentsOptedInProviders.Contains(request.OnProgramme.Ukprn);
    }

    private void UpdateAndCalculate(
        ApprenticeshipLearning learning,
        CreateUnapprovedApprenticeshipLearningRequest request,
        int fundingBandMaximum)
    {
        learning.UpdateUnapprovedApprenticeshipInformation(
            request,
            fundingBandMaximum,
            request.ToEpisodePeriodsInLearning(),
            _systemClock);

        learning.Calculate(
            _systemClock,
            JsonSerializer.Serialize(request),
            request.EpisodeKey,
            initialGenerationIsApproved: false);

        var episode = learning.GetEpisode(request.EpisodeKey);
        episode.UpdateEnglishAndMaths(BuildEnglishAndMathsCourses(request), _systemClock);

        var learningSupportPayments = request.LearningSupport
            .SelectMany(x => LearningSupportPayments.GenerateLearningSupportPayments(x.StartDate, x.EndDate))
            .DistinctBy(x => new { x.AcademicYear, x.DeliveryPeriod, x.DueDate })
            .ToList();

        episode.AddAdditionalEarnings(learningSupportPayments, InstalmentTypes.LearningSupport, _systemClock);
    }

    private static List<EnglishAndMathsDomainModel> BuildEnglishAndMathsCourses(CreateUnapprovedApprenticeshipLearningRequest request)
    {
        var courses = new List<EnglishAndMathsDomainModel>();

        foreach (var detail in request.EnglishAndMaths)
        {
            var learningSupportPayments = detail.LearningSupport
                .SelectMany(x => LearningSupportPayments.GenerateLearningSupportPayments(x.StartDate, x.EndDate))
                .DistinctBy(x => new { x.AcademicYear, x.DeliveryPeriod, x.DueDate })
                .Select(p => new EnglishAndMathsAdditionalPayment(p.AcademicYear, p.DeliveryPeriod, p.Amount, p.DueDate, p.AdditionalPaymentType))
                .ToList();

            courses.Add(new EnglishAndMathsDomainModel(
                detail.StartDate,
                detail.EndDate,
                detail.Course,
                detail.LearnAimRef,
                detail.Amount,
                detail.WithdrawalDate,
                detail.CompletionDate,
                detail.PauseDate,
                detail.CombinedFundingAdjustmentPercentage,
                detail.PeriodsInLearning.Select(x => new PeriodInLearningItem
                {
                    StartDate = x.StartDate,
                    EndDate = x.EndDate,
                    OriginalExpectedEndDate = x.OriginalExpectedEndDate
                }),
                learningSupportPayments));
        }

        return courses;
    }
}

internal static class CreateUnapprovedApprenticeshipLearningRequestExtensions
{
    public static List<ApprenticeshipPeriodInLearning> ToEpisodePeriodsInLearning(
        this CreateUnapprovedApprenticeshipLearningRequest request)
    {
        return request.PeriodsInLearning
            .Select(x => new ApprenticeshipPeriodInLearning(
                request.EpisodeKey,
                x.StartDate,
                x.EndDate,
                x.OriginalExpectedEndDate))
            .ToList();
    }
}
