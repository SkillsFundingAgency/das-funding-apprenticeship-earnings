using Microsoft.Extensions.Logging;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Repositories;
using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Services;
using SFA.DAS.Funding.ApprenticeshipEarnings.Infrastructure.Configuration;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Command.OptOutProviderCommand;

/// <summary>
/// FLP-2287 (option 2): records that a provider has opted out and fixes the date from which its earnings are removed.
/// From the configured day of the month the current month's earnings are treated as present and kept; before it they are treated as future and removed.
/// The cut-off is fixed by the first call, so repeating an opt-out (e.g. after a partial failure) never moves it.
/// </summary>
public class OptOutProviderCommandHandler(
    IProviderOptOutRepository providerOptOutRepository,
    ISystemClockService systemClock,
    ApprenticeshipOptInConfiguration optInConfiguration,
    ILogger<OptOutProviderCommandHandler> logger)
    : ICommandHandler<OptOutProviderCommand, OptOutProviderResult>
{
    public async Task<OptOutProviderResult> Handle(OptOutProviderCommand command, CancellationToken cancellationToken = default)
    {
        var now = systemClock.UtcNow.UtcDateTime;
        var cutOffDate = EarningsCutOff.Calculate(now, optInConfiguration.OptOutCutOffDay);

        var optOut = await providerOptOutRepository.GetOrAdd(command.Ukprn, cutOffDate, now);

        logger.LogInformation("Provider {Ukprn} opted out, earnings from {CutOffDate:yyyy-MM-dd} are removed", command.Ukprn, optOut.EarningsCutOffDate);

        return new OptOutProviderResult { EarningsCutOffDate = optOut.EarningsCutOffDate };
    }
}
