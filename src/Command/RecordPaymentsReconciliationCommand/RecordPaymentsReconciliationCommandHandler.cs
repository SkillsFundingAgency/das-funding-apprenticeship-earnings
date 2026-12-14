using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using UUIDNext.Tools;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.RecordPaymentsReconciliationCommand;

public class RecordPaymentsReconciliationCommandHandler(
    IPaymentsReconciliationRepository repository,
    ISystemClockService systemClockService,
    ILogger<RecordPaymentsReconciliationCommandHandler> logger)
    : ICommandHandler<RecordPaymentsReconciliationCommand>
{
    public async Task Handle(RecordPaymentsReconciliationCommand command, CancellationToken cancellationToken = default)
    {
        logger.LogInformation("{Handler} - Started for LearningKey: {LearningKey}", nameof(RecordPaymentsReconciliationCommandHandler), command.PaymentsCommand.Training.LearningKey);

        var periods = command.PaymentsCommand.Earnings
            .SelectMany(earning => earning.PricePeriods.SelectMany(pricePeriod => pricePeriod.Periods)
                .Select(period => new { earning.AcademicYear, period.DeliveryPeriod, period.EarningType, period.Amount, EmployerAccountId = period.Employer.AccountId }))
            .GroupBy(x => new { x.AcademicYear, x.DeliveryPeriod, x.EmployerAccountId, x.EarningType })
            .Select(group => new PaymentsReconciliationPeriodEntity
            {
                Key = Guid.NewGuid(),
                EmployerAccountId = group.Key.EmployerAccountId,
                AcademicYear = group.Key.AcademicYear,
                DeliveryPeriod = group.Key.DeliveryPeriod,
                EarningType = group.Key.EarningType.ToString(),
                Amount = group.Sum(x => x.Amount)
            })
            .ToList();

        // The same decoded value PV2 uses to decide which message is latest per (UKPRN, ULN, CourseCode).
        UuidDecoder.TryDecodeTimestamp(command.PaymentsCommand.EarningsId, out var earningsGeneratedDate);

        // Written even when there are no earnings (e.g. a removal), so it supersedes the previous total.
        var message = new PaymentsReconciliationMessageEntity
        {
            Key = Guid.NewGuid(),
            Ukprn = command.PaymentsCommand.UKPRN,
            Uln = command.PaymentsCommand.Learner.ULN,
            CourseCode = command.PaymentsCommand.Training.CourseCode,
            LearningKey = command.PaymentsCommand.Training.LearningKey,
            EarningsId = command.PaymentsCommand.EarningsId,
            CourseType = command.PaymentsCommand.Training.CourseType.ToString(),
            TotalAmount = periods.Sum(x => x.Amount),
            EarningsGeneratedDate = earningsGeneratedDate,
            RecordedDate = systemClockService.UtcNow.UtcDateTime,
            Periods = periods
        };

        await repository.Add(message);

        logger.LogInformation("{Handler} - Recorded reconciliation message with {Count} period(s) for LearningKey: {LearningKey}", nameof(RecordPaymentsReconciliationCommandHandler), periods.Count, command.PaymentsCommand.Training.LearningKey);
    }
}
