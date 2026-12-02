using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Calculations;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;
using System.Text.Json;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UpdateOnProgrammeCommand;

public record UpdateOnProgrammeResult(bool HasNewEarningsProfileVersionBeenGenerated);

public class UpdateOnProgrammeCommandHandler : ICommandHandler<UpdateOnProgrammeCommand, UpdateOnProgrammeResult>
{
    private readonly ILogger<UpdateOnProgrammeCommandHandler> _logger;
    private readonly ILearningRepository _learningRepository;
    private readonly ISystemClockService _systemClock;
    private readonly EmployerHiringGrantConfiguration _hiringGrantConfiguration;

    public UpdateOnProgrammeCommandHandler(
        ILogger<UpdateOnProgrammeCommandHandler> logger,
        ILearningRepository learningRepository,
        ISystemClockService systemClock,
        EmployerHiringGrantConfiguration hiringGrantConfiguration)
    {
        _logger = logger;
        _learningRepository = learningRepository;
        _systemClock = systemClock;
        _hiringGrantConfiguration = hiringGrantConfiguration;
    }

    public async Task<UpdateOnProgrammeResult> Handle(UpdateOnProgrammeCommand command, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Handling UpdateOnProgrammeCommand for LearningKey: {LearningKey}", command.LearningKey);
        
        var learningDomainModel = await _learningRepository.GetApprenticeshipLearning(command.LearningKey);

        if (learningDomainModel == null)
        {
            _logger.LogInformation(
                "No draft Earnings found for LearningKey {LearningKey} on update - expected when earnings generation is disabled",
                command.LearningKey);
            return new UpdateOnProgrammeResult(false);
        }

        var episode = learningDomainModel.GetEpisode(command.Request.ApprenticeshipEpisodeKey);
        var request = command.Request;
        var withdrawalDateChanged = episode.WithdrawalDate != request.WithdrawalDate;

        ExecuteAndLog(() => learningDomainModel.UpdateDateOfBirth(request.DateOfBirth), "update DateOfBirth");
        ExecuteAndLog(() => episode.UpdatePause(request.PauseDate), "update Pause");
        ExecuteAndLog(() => episode.UpdatePeriodsInLearning(request.ToEpisodePeriodsInLearning()), "update Periods in learning");
        ExecuteAndLog(() => episode.UpdateCompletion(request.CompletionDate), "update Completion");
        ExecuteAndLog(() => episode.UpdateAchievementDate(request.AchievementDate), "update Achievement");
        ExecuteAndLog(() => episode.UpdateWithdrawalDate(request.WithdrawalDate, _systemClock), "update Withdrawal");
        ExecuteAndLog(() => episode.UpdateFurtherApprovalNeeded(learningDomainModel, request.FurtherApprovalRequired), "update FurtherApprovalNeeded");

        if (request.IncludesFundingBandMaximumUpdate)
        {
            ExecuteAndLog(() => episode.UpdateFundingBandMaximum(request.FundingBandMaximum!.Value), "update FundingBandMaximum");
            ExecuteAndLog(() => episode.UpdatePrices(request.Prices), "update Prices");
            episode.UpdateAgeAtStart(learningDomainModel.DateOfBirth);
        }

        ExecuteAndLog(() => learningDomainModel.UpdateCareDetails(request.Care.HasEHCP, request.Care.IsCareLeaver, request.Care.CareLeaverEmployerConsentGiven, _systemClock), "update Care Details");

        if (episode.UsingEarnAndPayCalc)
        {
            ExecuteAndLog(() => learningDomainModel.Calculate(_systemClock, JsonSerializer.Serialize(command.Request)), "calculate on-programme earnings");
        }
        else
        {
            ExecuteAndLog(episode.Reinstate, "reinstate without calculating on-programme earnings - not UsingEarnAndPayCalc");
        }

        if (episode.IsApproved)
        {
            ExecuteAndLog(() => episode.GenerateHiringGrant(_hiringGrantConfiguration.StartDate, _systemClock), "generate hiring grant");
        }

        ExecuteAndLog(() =>
        {
            var learningSupportPayments = request.LearningSupport
                .SelectMany(x => episode.UsingEarnAndPayCalc
                    ? LearningSupportPayments.GenerateLearningSupportPayments(x.StartDate, x.EndDate)
                    : LearningSupportPayments.GenerateLearningSupportPaymentsWithoutEarnings(x.StartDate, x.EndDate))
                .DistinctBy(x => new { x.AcademicYear, x.DeliveryPeriod, x.DueDate })
                .ToList();

            episode.AddAdditionalEarnings(learningSupportPayments, InstalmentTypes.LearningSupport, _systemClock);
        }, "update Learning Support");

        if (withdrawalDateChanged)
        {
            ExecuteAndLog(() => episode.GenerateNewEarningsProfileVersion(_systemClock), "generate new earnings profile version for Withdrawal");
        }

        _logger.LogInformation("Updating LearningKey: {LearningKey} in repository", command.LearningKey);
        await _learningRepository.Update(learningDomainModel);

        _logger.LogInformation("Completed handling UpdateOnProgrammeCommand for LearningKey: {LearningKey}", command.LearningKey);

        return new UpdateOnProgrammeResult(episode.HasEarningsProfileVersionUpdate);
    }

    private void ExecuteAndLog(Action action, string actionDescription)
    {
        _logger.LogInformation("Starting {action}", actionDescription);

        try
        {
            action();
            _logger.LogInformation("Completed {action}", actionDescription);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during {action}", actionDescription);
            throw;
        }
    }
}