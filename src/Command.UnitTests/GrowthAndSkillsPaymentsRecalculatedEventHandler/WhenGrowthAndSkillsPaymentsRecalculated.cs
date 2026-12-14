using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.Types;
using SFA.DAS.Payments.EarningEvents.Messages.External;
using SFA.DAS.Payments.EarningEvents.Messages.External.Commands;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.GrowthAndSkillsPaymentsRecalculatedEventHandler;

[TestFixture]
public class WhenGrowthAndSkillsPaymentsRecalculated
{
    [Test]
    public async Task ThenThePaymentsCommandIsRecordedWithTheTimeItWasSent()
    {
        // Arrange
        var sentDate = new DateTime(2026, 12, 14, 9, 30, 15, DateTimeKind.Utc);
        var message = new GrowthAndSkillsPaymentsRecalculatedEvent
        {
            Command = new CalculateGrowthAndSkillsPayments { Training = new Training { LearningKey = Guid.NewGuid() } }
        };

        var context = new Mock<IMessageHandlerContext>();
        context.Setup(x => x.MessageHeaders).Returns(new Dictionary<string, string>
        {
            { Headers.TimeSent, DateTimeOffsetHelper.ToWireFormattedString(sentDate) }
        });

        RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommand recorded = null!;
        var commandHandler = new Mock<ICommandHandler<RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommand>>();
        commandHandler
            .Setup(x => x.Handle(It.IsAny<RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommand>(), It.IsAny<CancellationToken>()))
            .Callback<RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommand, CancellationToken>((command, _) => recorded = command);

        var sut = new MessageHandlers.Handlers.GrowthAndSkillsPaymentsRecalculatedEventHandler(
            commandHandler.Object,
            Mock.Of<ILogger<MessageHandlers.Handlers.GrowthAndSkillsPaymentsRecalculatedEventHandler>>());

        // Act
        await sut.Handle(message, context.Object);

        // Assert
        recorded.PaymentsCommand.Should().BeSameAs(message.Command);
        recorded.SentDate.Should().Be(sentDate);
    }
}
