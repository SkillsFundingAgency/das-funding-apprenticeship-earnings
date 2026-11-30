using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using NServiceBus;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.MessageHandlers.Handlers;

public class ApprovedLearningCreatedEventHandler(
    ICommandHandler<CreateApprovedLegacyLearningCommand> createApprovedLegacyLearningCommandHandler,
    ILogger<ApprovedLearningCreatedEventHandler> logger)
    : IHandleMessages<ApprovedLearningCreatedEvent>
{
    //TODO: this event doesn't exist yet, need to create it in learning so legacy route learners make it to earnings- is this the right approach or do we want to make a new api endpoint?
    public async Task Handle(ApprovedLearningCreatedEvent message, IMessageHandlerContext context)
    {
        logger.LogInformation("{HandlerName} processing LearningKey: {LearningKey}",
            nameof(ApprovedLearningCreatedEventHandler),
            message.LearningKey);

        await createApprovedLegacyLearningCommandHandler.Handle(
            new CreateApprovedLegacyLearningCommand(
                message.LearningKey,
                message.EpisodeKey,
                message.ApprovalsApprenticeshipId,
                message.LearnerKey,
                message.LearnerRef,
                message.Uln,
                message.DateOfBirth,
                message.Ukprn,
                message.TrainingCode,
                message.EmployerAccountId,
                message.FundingAccountId,
                message.LegalEntityName,
                message.EmployerType.ToEmployerType(),
                message.Prices),
            context.CancellationToken);
    }
}