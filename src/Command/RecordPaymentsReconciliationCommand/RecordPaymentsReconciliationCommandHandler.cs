using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.DataAccess.Entities;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;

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
                .Select(period => new { earning.AcademicYear, period.DeliveryPeriod, period.Amount, EmployerAccountId = period.Employer.AccountId }))
            .GroupBy(x => new { x.AcademicYear, x.DeliveryPeriod, x.EmployerAccountId })
            .Select(group => new PaymentsReconciliationPeriodEntity
            {
                Key = Guid.NewGuid(),
                EmployerAccountId = group.Key.EmployerAccountId,
                AcademicYear = group.Key.AcademicYear,
                DeliveryPeriod = group.Key.DeliveryPeriod,
                Amount = group.Sum(x => x.Amount)
            })
            .ToList();

        // Written even when Earnings is empty (e.g. a removal) so that this message becomes the
        // latest record for the learning, superseding any prior positive total for it.
        var message = new PaymentsReconciliationMessageEntity
        {
            Key = Guid.NewGuid(),
            Ukprn = command.PaymentsCommand.UKPRN,
            LearningKey = command.PaymentsCommand.Training.LearningKey,
            EarningsId = command.PaymentsCommand.EarningsId,
            TotalAmount = periods.Sum(x => x.Amount),
            SentToPaymentsDate = systemClockService.UtcNow.UtcDateTime,
            Periods = periods
        };

        await repository.Add(message);

        logger.LogInformation("{Handler} - Recorded reconciliation message with {Count} period(s) for LearningKey: {LearningKey}", nameof(RecordPaymentsReconciliationCommandHandler), periods.Count, command.PaymentsCommand.Training.LearningKey);
    }
}
