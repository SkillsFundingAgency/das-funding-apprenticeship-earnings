using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Learning.Types;
using Handler = SFA.DAS.Funding.ApprenticeshipEarnings.MessageHandlers.Handlers.ApprovedLearningCreatedEventHandler;
using LegacyCommand = SFA.DAS.Funding.ApprenticeshipEarnings.Command.CreateApprovedLegacyLearningCommand.CreateApprovedLegacyLearningCommand;
using LearningEmployerType = SFA.DAS.Learning.Enums.EmployerType;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.ApprovedLearningCreatedEventHandler;

[TestFixture]
public class WhenApprovedLearningCreated
{
    private readonly Mock<IMessageHandlerContext> _context = new();

    [TestCase(LearningEmployerType.Levy, Types.EmployerType.Levy)]
    [TestCase(LearningEmployerType.NonLevy, Types.EmployerType.NonLevy)]
    public async Task Then_The_Employer_Type_Is_Mapped(LearningEmployerType sent, Types.EmployerType expected)
    {
        var message = BuildMessage();
        message.EmployerType = sent;

        (await Handle(message)).EmployerType.Should().Be(expected);
    }

    [Test]
    public async Task Then_Every_Other_Field_Is_Passed_To_The_Command()
    {
        var message = BuildMessage();

        var command = await Handle(message);

        command.Should().BeEquivalentTo(message, options => options.Excluding(x => x.EmployerType));
    }

    [TestCase(true, false, false)]
    [TestCase(false, true, false)]
    [TestCase(false, false, true)]
    public async Task Then_The_Care_Details_Are_Not_Swapped(bool hasEhcp, bool isCareLeaver, bool consentGiven)
    {
        var message = BuildMessage();
        message.HasEHCP = hasEhcp;
        message.IsCareLeaver = isCareLeaver;
        message.CareLeaverEmployerConsentGiven = consentGiven;

        var command = await Handle(message);

        (command.HasEHCP, command.IsCareLeaver, command.CareLeaverEmployerConsentGiven)
            .Should().Be((hasEhcp, isCareLeaver, consentGiven));
    }

    private async Task<LegacyCommand> Handle(ApprovedLearningCreatedEvent message)
    {
        var commands = new List<LegacyCommand>();
        var commandHandler = new Mock<ICommandHandler<LegacyCommand>>();
        commandHandler.Setup(x => x.Handle(Capture.In(commands), It.IsAny<CancellationToken>()));

        await new Handler(commandHandler.Object, Mock.Of<ILogger<Handler>>()).Handle(message, _context.Object);

        return commands.Should().ContainSingle().Subject;
    }

    private static ApprovedLearningCreatedEvent BuildMessage() => new()
    {
        LearnerKey = Guid.NewGuid(),
        LearningKey = Guid.NewGuid(),
        EpisodeKey = Guid.NewGuid(),
        ApprovalsApprenticeshipId = 1,
        Uln = "1000000001",
        DateOfBirth = new DateTime(2008, 5, 6),
        LearnerRef = "L-REF-001",
        Ukprn = 2,
        TrainingCode = "91",
        EmployerAccountId = 3,
        FundingAccountId = 4,
        LegalEntityName = "Legal Entity",
        EmployerType = LearningEmployerType.Levy,
        Prices =
        [
            new LearningEpisodePrice
            {
                Key = Guid.NewGuid(), StartDate = new DateTime(2026, 10, 1), EndDate = new DateTime(2028, 9, 30),
                TrainingPrice = 9000, EndPointAssessmentPrice = 1000, TotalPrice = 10000
            }
        ],
        WithdrawalDate = new DateTime(2027, 1, 1),
        CompletionDate = new DateTime(2027, 2, 2),
        AchievementDate = new DateTime(2027, 3, 3),
        PauseDate = new DateTime(2027, 4, 4),
        BreaksInLearning =
        [
            new LearningEpisodeBreakInLearning
            {
                StartDate = new DateTime(2026, 12, 1), EndDate = new DateTime(2026, 12, 31), PriorPeriodExpectedEndDate = new DateTime(2028, 8, 31)
            }
        ]
    };
}
