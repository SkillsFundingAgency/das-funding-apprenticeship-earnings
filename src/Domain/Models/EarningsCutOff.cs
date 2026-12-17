using SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Extensions;

namespace SFA.DAS.Funding.ApprenticeshipEarnings.Domain.Models;

/// <summary>
/// FLP-2287 (option 2): when a provider opts out, earnings for delivery periods from a cut-off month onwards are removed
/// (they are assumed to be calculated and paid by the legacy system). Periods before the cut-off are kept.
/// </summary>
public static class EarningsCutOff
{
    /// <summary>
    /// The first day of the first month whose earnings are removed. From the cut-off day of the month onwards the current month's
    /// earnings are treated as present, so are kept; before it they are treated as future, so are removed.
    /// </summary>
    public static DateTime Calculate(DateTime today, int cutOffDay)
    {
        var firstOfThisMonth = new DateTime(today.Year, today.Month, 1);
        return today.Day >= cutOffDay ? firstOfThisMonth.AddMonths(1) : firstOfThisMonth;
    }

    public static bool IsRetained(short academicYear, byte deliveryPeriod, DateTime cutOffDate)
        => academicYear.ToDateTime(deliveryPeriod) < cutOffDate;

    // TODO (FLP-2287): the employer hiring grant must be paid for opted out providers, so it must be exempt from the cut-off.
    // The hiring grant code is not on this branch, so there is nothing to exempt yet.
}
