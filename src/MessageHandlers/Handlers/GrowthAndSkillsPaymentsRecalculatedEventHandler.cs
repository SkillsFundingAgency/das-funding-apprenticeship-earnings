using Microsoft.Extensions.Logging;
using NServiceBus;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command;
using SFA.DAS.Funding.ApprenticeshipEarnings.Command.RecordPaymentsReconciliationCommand;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using System.Threading.Tasks;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.MessageHandlers.Handlers;

public class GrowthAndSkillsPaymentsRecalculatedEventHandler(
    ICommandHandler<RecordPaymentsReconciliationCommand> recordPaymentsReconciliationCommandHandler,
    ILogger<GrowthAndSkillsPaymentsRecalculatedEventHandler> logger)
    : IHandleMessages<GrowthAndSkillsPaymentsRecalculatedEvent>
{
    public async Task Handle(GrowthAndSkillsPaymentsRecalculatedEvent message, IMessageHandlerContext context)
    {
        logger.LogInformation("{FunctionName} processing LearningKey: {LearningKey}", nameof(GrowthAndSkillsPaymentsRecalculatedEventHandler), message.Command.Training.LearningKey);

        var sentDate = DateTimeOffsetHelper.ToDateTimeOffset(context.MessageHeaders[Headers.TimeSent]).UtcDateTime;

        await recordPaymentsReconciliationCommandHandler.Handle(new RecordPaymentsReconciliationCommand(message.Command, sentDate), context.CancellationToken);
    }
}
