using Microsoft.Extensions.Logging;
using NServiceBus;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;
using SFA.DAS.Learning.Types;
using System.Threading.Tasks;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.MessageHandlers.Handlers;

public class ApprovedLearningCreatedEventHandler(
    ICommandHandler<CreateApprovedLegacyLearningCommand> createApprovedLegacyLearningCommandHandler,
    ILogger<ApprovedLearningCreatedEventHandler> logger)
    : IHandleMessages<ApprovedLearningCreatedEvent>
{
    public async Task Handle(ApprovedLearningCreatedEvent message, IMessageHandlerContext context)
    {
        logger.LogInformation("{HandlerName} processing LearningKey: {LearningKey}",
            nameof(ApprovedLearningCreatedEventHandler),
            message.LearningKey);

        await createApprovedLegacyLearningCommandHandler.Handle(
            new CreateApprovedLegacyLearningCommand
            {
                LearnerKey = message.LearnerKey,
                LearningKey = message.LearningKey,
                EpisodeKey = message.EpisodeKey,
                ApprovalsApprenticeshipId = message.ApprovalsApprenticeshipId,
                Uln = message.Uln,
                DateOfBirth = message.DateOfBirth,
                LearnerRef = message.LearnerRef,
                Ukprn = message.Ukprn,
                TrainingCode = message.TrainingCode,
                EmployerAccountId = message.EmployerAccountId,
                FundingAccountId = message.FundingAccountId,
                LegalEntityName = message.LegalEntityName,
                EmployerType = message.EmployerType.ToEmployerType(),
                Prices = message.Prices,
                WithdrawalDate = message.WithdrawalDate,
                CompletionDate = message.CompletionDate,
                AchievementDate = message.AchievementDate,
                PauseDate = message.PauseDate,
                HasEHCP = message.HasEHCP,
                IsCareLeaver = message.IsCareLeaver,
                CareLeaverEmployerConsentGiven = message.CareLeaverEmployerConsentGiven,
                BreaksInLearning = message.BreaksInLearning
            },
            context.CancellationToken);
    }
}
