using FluentAssertions;
using Microsoft.Extensions.Logging;
using Moq;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Payments.EarningEvents.Messages.External;
using SFA.DAS.Payments.EarningEvents.Messages.External.Commands;
using UUIDNext;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.UnitTests.RecordPaymentsReconciliationCommandHandler;

[TestFixture]
public class WhenRecordingPaymentsReconciliation
{
    private static readonly DateTime SentDate = new(2026, 12, 14, 9, 30, 0, DateTimeKind.Utc);

    private PaymentsReconciliationMessageEntity _recorded = null!;
    private RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommandHandler _sut = null!;

    [SetUp]
    public void SetUp()
    {
        var repository = new Mock<IPaymentsReconciliationRepository>();
        repository
            .Setup(x => x.Add(It.IsAny<PaymentsReconciliationMessageEntity>()))
            .Callback<PaymentsReconciliationMessageEntity>(x => _recorded = x);

        _sut = new RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommandHandler(
            repository.Object,
            Mock.Of<ILogger<RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommandHandler>>());
    }

    [Test]
    public async Task ThenTheMessageDetailsAreRecorded()
    {
        // Arrange
        var paymentsCommand = BuildPaymentsCommand();

        // Act
        await Record(paymentsCommand);

        // Assert
        _recorded.Key.Should().NotBeEmpty();
        _recorded.Ukprn.Should().Be(paymentsCommand.UKPRN);
        _recorded.Uln.Should().Be(paymentsCommand.Learner.ULN);
        _recorded.CourseCode.Should().Be(paymentsCommand.Training.CourseCode);
        _recorded.LearningKey.Should().Be(paymentsCommand.Training.LearningKey);
        _recorded.EarningsId.Should().Be(paymentsCommand.EarningsId);
        _recorded.CourseType.Should().Be("ShortCourse");
    }

    [Test]
    public async Task ThenTheSentDateIsRecorded()
    {
        await Record(BuildPaymentsCommand());

        _recorded.SentDate.Should().Be(SentDate);
    }

    [Test]
    public async Task ThenTheEarningsGeneratedDateIsDecodedFromTheEarningsId()
    {
        await Record(BuildPaymentsCommand());

        _recorded.EarningsGeneratedDate.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task ThenAmountsAreSummedPerYearPeriodEmployerAndEarningType()
    {
        // Arrange - the first two share a period and type, but are in different price periods
        var paymentsCommand = BuildPaymentsCommand(
            BuildEarnings(2526,
                [BuildPeriod(1, EarningType.Learning, 100, 1)],
                [BuildPeriod(1, EarningType.Learning, 50, 1), BuildPeriod(1, EarningType.LearningSupport, 150, 1), BuildPeriod(1, EarningType.Learning, 30, 2), BuildPeriod(2, EarningType.Learning, 70, 1)]),
            BuildEarnings(2627,
                [BuildPeriod(1, EarningType.Learning, 200, 1)]));

        // Act
        await Record(paymentsCommand);

        // Assert
        _recorded.TotalAmount.Should().Be(600);
        _recorded.Periods.Select(x => (x.AcademicYear, x.DeliveryPeriod, x.EmployerAccountId, x.EarningType, x.Amount)).Should().BeEquivalentTo(new[]
        {
            ((short)2526, (byte)1, 1L, "Learning", 150m),
            ((short)2526, (byte)1, 1L, "LearningSupport", 150m),
            ((short)2526, (byte)1, 2L, "Learning", 30m),
            ((short)2526, (byte)2, 1L, "Learning", 70m),
            ((short)2627, (byte)1, 1L, "Learning", 200m)
        });
    }

    [Test]
    public async Task WhenThereAreNoEarnings_ThenTheMessageIsStillRecordedWithAZeroTotal()
    {
        await Record(BuildPaymentsCommand());

        _recorded.Should().NotBeNull();
        _recorded.TotalAmount.Should().Be(0);
        _recorded.Periods.Should().BeEmpty();
    }

    private Task Record(CalculateGrowthAndSkillsPayments paymentsCommand) =>
        _sut.Handle(new RecordPaymentsReconciliationCommand.RecordPaymentsReconciliationCommand(paymentsCommand, SentDate));

    private static CalculateGrowthAndSkillsPayments BuildPaymentsCommand(params Earnings[] earnings) => new()
    {
        EarningsId = Uuid.NewDatabaseFriendly(Database.SqlServer),
        UKPRN = 10005077,
        Learner = new Learner { ULN = 1234567890 },
        Training = new Training { LearningKey = Guid.NewGuid(), CourseCode = "ZSC00001", CourseType = CourseType.ShortCourse },
        Earnings = earnings.ToList()
    };

    private static Earnings BuildEarnings(short academicYear, params EarningPeriod[][] pricePeriods) => new()
    {
        AcademicYear = academicYear,
        PricePeriods = pricePeriods.Select(periods => new PricePeriod { Periods = periods.ToList() }).ToList()
    };

    private static EarningPeriod BuildPeriod(byte deliveryPeriod, EarningType earningType, decimal amount, long employerAccountId) => new()
    {
        DeliveryPeriod = deliveryPeriod,
        EarningType = earningType,
        Amount = amount,
        Employer = new Employer { AccountId = employerAccountId }
    };
}
